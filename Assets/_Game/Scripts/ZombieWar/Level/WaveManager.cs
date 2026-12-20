using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ZombieWar.Pooling;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AI;
using ZombieWar.Enemy;
using ZombieWar.Player;
using Random = UnityEngine.Random;

namespace ZombieWar.Level
{
    /// <summary>
    /// Spawns waves from LevelWaveConfig. Level is cleared when all wave spawn quotas
    /// are finished (or duration ends for unlimited waves) and no zombies remain alive.
    /// </summary>
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private LevelWaveConfig levelConfig;
        [SerializeField] private ZombieSpawnPoint[] spawnPoints;

        [SerializeField] private Transform playerTarget;
        [SerializeField] private PlayerHealth playerHealth;

        [SerializeField] private float cleanupInterval = 0.25f;
        [SerializeField] private EnemyTickSystem enemyTickSystem;

        private readonly List<ZombieWar.Enemy.Enemy> aliveZombies = new List<ZombieWar.Enemy.Enemy>(128);
        private readonly Dictionary<ZombieWar.Enemy.Enemy, Action> zombieDiedHandlers =
            new Dictionary<ZombieWar.Enemy.Enemy, Action>(128);
        private readonly Dictionary<WaveData, float> nextSpawnTimes = new Dictionary<WaveData, float>(16);
        private readonly Dictionary<WaveData, int> spawnedCounts = new Dictionary<WaveData, int>(16);
        private readonly Dictionary<WaveData, ZombieEnemyConfigLoader> configLoaders = new Dictionary<WaveData, ZombieEnemyConfigLoader>(16);
        private readonly HashSet<WaveData> announcedWaves = new HashSet<WaveData>();
        private readonly Dictionary<WaveData, float> waveUnlockTimes = new Dictionary<WaveData, float>(16);
        private ZombieEnemyPool zombieEnemyPool;
        private ZombieEnemyPresentationAssets presentationAssets;
        private float elapsedTime;
        private float nextCleanupTime;
        private bool isRunning;
        private bool hasRaisedCleared;
        private int pendingSpawns;
        private int waveSession;
        private int failedSpawns;
        private const int MAX_SPAWN_RETRIES = 3;
        public event Action SpawnFailed;

        /// <summary>
        /// Raised once per wave when elapsed reaches announce time (StartTime - lead).
        /// UI listens via WaveAnnouncePresenter — WaveManager does not own UI.
        /// </summary>
        public event Action<WaveAnnounceInfo> WaveAnnounced;

        public event Action Cleared;
        public event Action EnemyHit;

        private void OnEnemyHit(ZombieWar.Core.DamageInfo _)
        {
            EnemyHit?.Invoke();
        }

        public int KillCount { get; private set; }
        public float ElapsedTime => elapsedTime;
        public float Duration => levelConfig != null ? levelConfig.DurationSeconds : 180f;
        public float NormalizedTime => Duration > 0f ? Mathf.Clamp01(elapsedTime / Duration) : 1f;
        public int AliveCount => CountLivingZombies();
        public bool AreSpawnsFinished => EvaluateSpawnsFinished();
        public bool IsCleared =>
            hasStarted && AreSpawnsFinished && pendingSpawns <= 0 && AliveCount == 0;

        private bool hasStarted;

        private void OnValidate()
        {
            cleanupInterval = Mathf.Max(0.05f, cleanupInterval);
        }

        private void Awake()
        {
            cleanupInterval = Mathf.Max(0.05f, cleanupInterval);
            zombieEnemyPool = new ZombieEnemyPool(this);
            presentationAssets = new ZombieEnemyPresentationAssets(this);
        }

        private void OnDestroy()
        {
            UnbindAllZombieDiedHandlers();
            waveSession++;
            foreach (ZombieEnemyConfigLoader loader in configLoaders.Values)
            {
                loader.Release();
            }
            configLoaders.Clear();
            zombieEnemyPool?.ReleaseAll();
            presentationAssets?.Release();
        }

        public void StartWaves()
        {
            UnbindAllZombieDiedHandlers();
            KillCount = 0;
            elapsedTime = 0f;
            nextCleanupTime = 0f;
            isRunning = true;
            hasStarted = true;
            hasRaisedCleared = false;
            pendingSpawns = 0;
            aliveZombies.Clear();
            nextSpawnTimes.Clear();
            spawnedCounts.Clear();
            failedSpawns = 0;
            waveSession++;
            announcedWaves.Clear();
            waveUnlockTimes.Clear();
        }

        public void StopWaves()
        {
            isRunning = false;
        }

        /// <summary>
        /// Swap wave schedule (e.g. when LevelMapBootstrap loads a different map level).
        /// Call before StartWaves.
        /// </summary>
        public void SetLevelConfig(LevelWaveConfig config)
        {
            levelConfig = config;
        }

        public LevelWaveConfig LevelConfig => levelConfig;

        private void Update()
        {
            if (!hasStarted || levelConfig == null)
            {
                return;
            }

            if (isRunning)
            {
                elapsedTime += Time.deltaTime;
            }

            if (elapsedTime >= nextCleanupTime)
            {
                nextCleanupTime = elapsedTime + Mathf.Max(0.05f, cleanupInterval);
                CleanupAliveList();
            }

            if (isRunning)
            {
                WaveData[] waves = levelConfig.Waves;
                if (waves != null)
                {
                    TryUnlockWaves(waves);
                    TryAnnounceWaves(waves);
                    for (int i = 0; isRunning && i < waves.Length; i++)
                    {
                        TickWave(waves[i]);
                    }
                }

                if (AreSpawnsFinished && pendingSpawns <= 0)
                {
                    isRunning = false;
                }
            }

            // Count living zombies every frame so corpses do not block Cleared/Win.
            TryRaiseCleared();
        }

        private void TryUnlockWaves(WaveData[] waves)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                WaveData wave = waves[i];
                if (wave == null || waveUnlockTimes.ContainsKey(wave))
                {
                    continue;
                }

                if (!ArePreviousWavesCleared(waves, i))
                {
                    continue;
                }

                // Wave 0 unlocks at t=0; later waves unlock when previous are cleared.
                waveUnlockTimes[wave] = i == 0 ? 0f : elapsedTime;
            }
        }

        private bool ArePreviousWavesCleared(WaveData[] waves, int waveIndex)
        {
            for (int i = 0; i < waveIndex; i++)
            {
                WaveData previous = waves[i];
                if (previous == null)
                {
                    continue;
                }

                if (!IsWaveSpawnQuotaReached(previous))
                {
                    return false;
                }
            }

            if (waveIndex <= 0)
            {
                return true;
            }

            return AliveCount == 0 && pendingSpawns <= 0;
        }

        private void TryAnnounceWaves(WaveData[] waves)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                WaveData wave = waves[i];
                if (wave == null || announcedWaves.Contains(wave))
                {
                    continue;
                }

                if (!wave.AnnounceEnabled)
                {
                    announcedWaves.Add(wave);
                    continue;
                }

                if (!waveUnlockTimes.TryGetValue(wave, out float unlockTime))
                {
                    continue;
                }

                float spawnAt = unlockTime + wave.StartTime;
                float announceAt = Mathf.Max(unlockTime, spawnAt - wave.AnnounceLeadSeconds);
                if (elapsedTime < announceAt)
                {
                    continue;
                }

                announcedWaves.Add(wave);
                WaveAnnounced?.Invoke(new WaveAnnounceInfo(
                    i,
                    wave.DisplayName,
                    wave.IsBoss,
                    spawnAt,
                    wave.AnnounceSubtitle));
            }
        }

        private void TickWave(WaveData wave)
        {
            if (wave == null)
            {
                return;
            }

            if (!waveUnlockTimes.TryGetValue(wave, out float unlockTime))
            {
                return;
            }

            float spawnAt = unlockTime + wave.StartTime;
            if (elapsedTime < spawnAt)
            {
                return;
            }

            if (IsWaveSpawnQuotaReached(wave))
            {
                return;
            }

            if (AliveCount >= wave.MaxAlive)
            {
                return;
            }

            if (!nextSpawnTimes.TryGetValue(wave, out float nextSpawnTime))
            {
                nextSpawnTime = spawnAt;
            }

            if (elapsedTime < nextSpawnTime)
            {
                return;
            }

            nextSpawnTimes[wave] = elapsedTime + Mathf.Max(0.05f, wave.SpawnInterval);
            SpawnZombie(wave);
        }

        private void FailSpawn(string reason)
        {
            Debug.LogWarning($"Wave spawn failed: {reason}", this);
            StopWaves();
            SpawnFailed?.Invoke();
        }

        private void SpawnZombie(WaveData wave)
        {
            bool useAddressables = HasValidConfigReference(wave);
            if (!useAddressables && wave.ZombiePrefab == null)
            {
                FailSpawn("Missing zombie config and prefab.");
                return;
            }

            ZombieSpawnPoint spawnPoint = PickSpawnPoint();
            if (spawnPoint == null)
            {
                FailSpawn("No zombie spawn point available.");
                return;
            }

            if (useAddressables)
            {
                if (pendingSpawns == 0)
                {
                    SpawnAddressableAsync(wave, spawnPoint, waveSession).Forget();
                }
                return;
            }

            Vector3 spawnPosition = ResolveNavMeshSpawnPosition(spawnPoint.Position);
            ZombieWar.Enemy.Enemy zombie = wave.ZombiePrefab.Spawn(spawnPosition, spawnPoint.Rotation);
            if (zombie == null)
            {
                return;
            }

            RegisterSpawned(wave, zombie);
            zombie.Initialize(wave.ZombieDataOverride, playerTarget, playerHealth);
        }

        private async UniTask SpawnAddressableAsync(WaveData wave, ZombieSpawnPoint point, int session)
        {
            pendingSpawns++;
            ZombieWar.Enemy.Enemy instance = null;
            var token = this.GetCancellationTokenOnDestroy();
            try
            {
                ZombieEnemyConfig config = await GetConfigLoader(wave).LoadAsync(token);
                if (config == null)
                {
                    throw new InvalidOperationException("Wave enemy config unavailable.");
                }

                await presentationAssets.EnsureLoadedAsync(config, token);
                if (!isRunning || session != waveSession || point == null)
                {
                    return;
                }

                Vector3 position = ResolveNavMeshSpawnPosition(point.Position);
                instance = await zombieEnemyPool.GetAsync(config, position, point.Rotation, token);
                if (!isRunning || session != waveSession)
                {
                    return;
                }
                if (instance == null)
                {
                    throw new InvalidOperationException("Enemy prefab unavailable.");
                }

                presentationAssets.Apply(instance, config);
                instance.Initialize(config.Stats, playerTarget, playerHealth, enemyTickSystem);
                RegisterSpawned(wave, instance);
                failedSpawns = 0;
                instance = null;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Scene teardown owns the remaining handles.
            }
            catch (Exception error)
            {
                if (session == waveSession && isRunning)
                {
                    Debug.LogWarning($"Wave spawn failed: {error.Message}", this);
                    GetConfigLoader(wave).Release();
                    if (++failedSpawns > MAX_SPAWN_RETRIES)
                    {
                        StopWaves();
                        SpawnFailed?.Invoke();
                    }
                }
            }
            finally
            {
                if (session == waveSession)
                {
                    pendingSpawns--;
                }
                if (instance != null)
                {
                    zombieEnemyPool.ReturnUnused(instance);
                }
            }
        }

        private void RegisterSpawned(WaveData wave, ZombieWar.Enemy.Enemy zombie)
        {
            IncrementSpawnedCount(wave);
            TrackAlive(zombie);
        }

        private void TrackAlive(ZombieWar.Enemy.Enemy zombie)
        {
            if (zombie == null)
            {
                return;
            }

            if (!aliveZombies.Contains(zombie))
            {
                aliveZombies.Add(zombie);
            }

            BindZombieDied(zombie);
        }

        private void BindZombieDied(ZombieWar.Enemy.Enemy zombie)
        {
            if (zombie == null || zombie.Health == null || zombieDiedHandlers.ContainsKey(zombie))
            {
                return;
            }

            Action handler = () => UnregisterAlive(zombie);
            zombieDiedHandlers[zombie] = handler;
            zombie.Health.Hit += OnEnemyHit;
            zombie.Health.Died += handler;
        }

        private void UnregisterAlive(ZombieWar.Enemy.Enemy zombie)
        {
            if (zombie == null)
            {
                return;
            }

            UnbindZombieDied(zombie);
            if (aliveZombies.Remove(zombie))
            {
                KillCount++;
                EnemyHit?.Invoke();
            }
            TryRaiseCleared();
        }

        private void UnbindZombieDied(ZombieWar.Enemy.Enemy zombie)
        {
            if (zombie == null || !zombieDiedHandlers.TryGetValue(zombie, out Action handler))
            {
                return;
            }

            if (zombie.Health != null)
            {
                zombie.Health.Hit -= OnEnemyHit;
                zombie.Health.Died -= handler;
            }

            zombieDiedHandlers.Remove(zombie);
        }

        private void UnbindAllZombieDiedHandlers()
        {
            foreach (KeyValuePair<ZombieWar.Enemy.Enemy, Action> pair in zombieDiedHandlers)
            {
                if (pair.Key != null && pair.Key.Health != null)
                {
                    pair.Key.Health.Hit -= OnEnemyHit;
                    pair.Key.Health.Died -= pair.Value;
                }
            }

            zombieDiedHandlers.Clear();
        }

        private int CountLivingZombies()
        {
            int count = 0;
            for (int i = 0; i < aliveZombies.Count; i++)
            {
                ZombieWar.Enemy.Enemy zombie = aliveZombies[i];
                if (zombie != null && zombie.gameObject.activeInHierarchy && zombie.IsAlive)
                {
                    count++;
                }
            }

            return count;
        }

        private void IncrementSpawnedCount(WaveData wave)
        {
            if (!spawnedCounts.TryGetValue(wave, out int count))
            {
                count = 0;
            }

            spawnedCounts[wave] = count + 1;
        }

        private bool IsWaveSpawnQuotaReached(WaveData wave)
        {
            if (wave.SpawnCount <= 0)
            {
                return elapsedTime >= Duration;
            }

            spawnedCounts.TryGetValue(wave, out int spawned);
            return spawned >= wave.SpawnCount;
        }

        private bool EvaluateSpawnsFinished()
        {
            if (!hasStarted || levelConfig == null)
            {
                return false;
            }

            WaveData[] waves = levelConfig.Waves;
            if (waves == null || waves.Length == 0)
            {
                return elapsedTime >= Duration;
            }

            for (int i = 0; i < waves.Length; i++)
            {
                WaveData wave = waves[i];
                if (wave == null)
                {
                    continue;
                }

                if (!IsWaveSpawnQuotaReached(wave))
                {
                    return false;
                }
            }

            return true;
        }

        private void TryRaiseCleared()
        {
            if (hasRaisedCleared || !IsCleared)
            {
                return;
            }

            hasRaisedCleared = true;
            Cleared?.Invoke();
        }

        private ZombieEnemyConfigLoader GetConfigLoader(WaveData wave)
        {
            if (configLoaders.TryGetValue(wave, out ZombieEnemyConfigLoader loader))
            {
                return loader;
            }

            loader = new ZombieEnemyConfigLoader(wave.ZombieConfigReference, this);
            configLoaders.Add(wave, loader);
            return loader;
        }

        private bool HasValidConfigReference(WaveData wave)
        {
            AssetReferenceT<TextAsset> reference = wave.ZombieConfigReference;
            return reference != null && reference.RuntimeKeyIsValid();
        }

        /// <summary>
        /// Call after NavMesh bake so player + spawn points sit on walkable ground.
        /// </summary>
        public void SnapSpawnPointsToNavMesh()
        {
            if (spawnPoints != null)
            {
                for (int i = 0; i < spawnPoints.Length; i++)
                {
                    ZombieSpawnPoint spawnPoint = spawnPoints[i];
                    if (spawnPoint == null)
                    {
                        continue;
                    }

                    spawnPoint.transform.position = ResolveGroundPosition(spawnPoint.Position);
                }
            }

            SnapPlayerToGround();
        }

        /// <summary>
        /// Moves the player to the loaded map center, then fans spawn points around that center
        /// on NavMesh. Call after the active map's NavMesh is ready.
        /// </summary>
        public void PlaceActorsOnMap(GameObject map, bool constrainPlayerToNavMesh = false)
        {
            if (map == null)
            {
                SnapSpawnPointsToNavMesh();
                return;
            }

            Vector3 mapCenter = ResolveMapCenter(map);
            Vector3 playerPos = ResolveGroundPosition(mapCenter);

            if (playerTarget != null)
            {
                playerTarget.position = playerPos;
                PlayerMovement movement = playerTarget.GetComponent<PlayerMovement>();
                if (movement != null)
                {
                    movement.ConstrainToNavMesh = constrainPlayerToNavMesh;
                    movement.SnapToGroundHeight(playerPos.y);
                }
            }

            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                float radius = ResolveSpawnRingRadius(map);
                for (int i = 0; i < spawnPoints.Length; i++)
                {
                    ZombieSpawnPoint spawnPoint = spawnPoints[i];
                    if (spawnPoint == null)
                    {
                        continue;
                    }

                    float angle = (Mathf.PI * 2f * i) / spawnPoints.Length;
                    Vector3 desired = playerPos + new Vector3(
                        Mathf.Cos(angle) * radius,
                        0f,
                        Mathf.Sin(angle) * radius);
                    spawnPoint.transform.position = ResolveGroundPosition(desired);
                }

                return;
            }

            SnapPlayerToGround();
        }

        private static Vector3 ResolveMapCenter(GameObject map)
        {
            Renderer[] renderers = map.GetComponentsInChildren<Renderer>();
            if (renderers != null && renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        bounds.Encapsulate(renderers[i].bounds);
                    }
                }

                return bounds.center;
            }

            return map.transform.position;
        }

        private static float ResolveSpawnRingRadius(GameObject map)
        {
            Renderer[] renderers = map.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
            {
                return 18f;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            float halfMin = Mathf.Min(bounds.size.x, bounds.size.z) * 0.5f;
            return Mathf.Clamp(halfMin * 0.35f, 10f, 28f);
        }

        private void SnapPlayerToGround()
        {
            if (playerTarget == null)
            {
                return;
            }

            Vector3 snapped = ResolveGroundPosition(playerTarget.position);
            playerTarget.position = snapped;

            PlayerMovement movement = playerTarget.GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.SnapToGroundHeight(snapped.y);
            }
        }

        private Vector3 ResolveNavMeshSpawnPosition(Vector3 desired)
        {
            return ResolveGroundPosition(desired);
        }

        /// <summary>
        /// Samples NavMesh from above the desired XZ so floating spawns drop onto the floor
        /// instead of staying at scene Awake height.
        /// </summary>
        private Vector3 ResolveGroundPosition(Vector3 desired)
        {
            float[] probeHeights =
            {
                desired.y + 40f,
                desired.y + 15f,
                desired.y,
                desired.y - 10f,
            };
            float[] radii = { 3f, 10f, 25f, 50f };

            Vector3 best = desired;
            bool found = false;
            float bestAbsDelta = float.MaxValue;

            for (int h = 0; h < probeHeights.Length; h++)
            {
                Vector3 probe = new Vector3(desired.x, probeHeights[h], desired.z);
                for (int r = 0; r < radii.Length; r++)
                {
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, radii[r], NavMesh.AllAreas))
                    {
                        continue;
                    }

                    // Prefer samples under (or close to) the probe — map floor below a floater.
                    float delta = Mathf.Abs(hit.position.y - desired.y);
                    float underBias = hit.position.y <= desired.y + 0.5f ? 0f : 5f;
                    float score = delta + underBias;
                    if (!found || score < bestAbsDelta)
                    {
                        bestAbsDelta = score;
                        best = hit.position;
                        found = true;
                    }
                }

                if (found && best.y <= desired.y + 0.5f)
                {
                    return best;
                }
            }

            if (found)
            {
                return best;
            }

            if (playerTarget != null)
            {
                Vector3 nearPlayer = new Vector3(
                    playerTarget.position.x + 6f,
                    playerTarget.position.y + 20f,
                    playerTarget.position.z + 6f);
                for (int r = 0; r < radii.Length; r++)
                {
                    if (NavMesh.SamplePosition(nearPlayer, out NavMeshHit hit, radii[r], NavMesh.AllAreas))
                    {
                        return hit.position;
                    }
                }
            }

            return desired;
        }

        private ZombieSpawnPoint PickSpawnPoint()
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                return null;
            }

            float totalWeight = 0f;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null)
                {
                    totalWeight += spawnPoints[i].Weight;
                }
            }

            float random = Random.value * totalWeight;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                ZombieSpawnPoint spawnPoint = spawnPoints[i];
                if (spawnPoint == null)
                {
                    continue;
                }

                random -= spawnPoint.Weight;
                if (random <= 0f)
                {
                    return spawnPoint;
                }
            }

            return spawnPoints[0];
        }

        private void CleanupAliveList()
        {
            for (int i = aliveZombies.Count - 1; i >= 0; i--)
            {
                ZombieWar.Enemy.Enemy zombie = aliveZombies[i];
                if (zombie == null || !zombie.gameObject.activeInHierarchy || !zombie.IsAlive)
                {
                    UnbindZombieDied(zombie);
                    aliveZombies.RemoveAt(i);
                }
            }
        }
    }
}
