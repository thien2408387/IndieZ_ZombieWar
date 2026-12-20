using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;

namespace ZombieWar.Level
{
    /// <summary>
    /// Composition root for map load/release.
    /// Loads one Addressable map at a time; rebakes NavMesh after map ready
    /// so zombie agents match the loaded level geometry.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class LevelMapBootstrap : MonoBehaviour
    {
        [SerializeField] private LevelMapCatalog catalog;
        [SerializeField] private int levelNumber = 1;
        [SerializeField] private bool useProfileLevel = true;
        [SerializeField] private Transform mapParent;
        [SerializeField] private bool loadOnEnable = true;
        [SerializeField] private bool preloadNextLevel = true;

        [SerializeField] private WaveManager waveManager;

        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private bool bakeNavMeshOnMapReady = true;

        private LevelMapLoader mapLoader;
        private CancellationTokenSource loadCts;
        private bool isMapReady;

        public event Action<GameObject> MapReady;
        public event Action<LevelMapEntry> LevelPrepared;
        public event Action MapReleased;
        public event Action OnMapLoadFailed;
        public bool HasLoadFailed { get; private set; }

        public bool IsMapReady => isMapReady;
        public GameObject CurrentMap => mapLoader != null ? mapLoader.MapInstance : null;
        public int LevelNumber => levelNumber;
        public LevelMapEntry CurrentEntry { get; private set; }

        public bool HasNextLevel =>
            catalog != null && catalog.TryGetNextEntry(levelNumber, out _);

        private void Awake()
        {
            mapLoader = new LevelMapLoader(this);
            if (mapParent == null)
            {
                mapParent = transform;
            }
        }

        private void OnEnable()
        {
            if (loadOnEnable)
            {
                LoadConfiguredLevel();
            }
        }

        private void OnDisable()
        {
            CancelLoad();
            ReleaseMapInstance();
        }

        public void LoadConfiguredLevel()
        {
            int requestedLevel = useProfileLevel ? ResolveSessionLevel(catalog, levelNumber) : levelNumber;
            LoadLevelAsync(requestedLevel).Forget();
        }

        public async UniTask<GameObject> LoadLevelAsync(int targetLevelNumber)
        {
            if (mapLoader.IsLoading)
            {
                return null;
            }

            ReleaseMap();
            HasLoadFailed = false;
            CurrentEntry = null;
            loadCts = new CancellationTokenSource();
            CancellationToken token = loadCts.Token;
            levelNumber = targetLevelNumber;

            if (catalog == null || !catalog.TryGetEntry(levelNumber, out LevelMapEntry entry) ||
                (waveManager != null && !entry.HasWaveConfig))
            {
                return FailLoad($"Invalid configuration for level {levelNumber}.");
            }

            CurrentEntry = entry;
            waveManager?.SetLevelConfig(entry.WaveConfig);
            DestroyForeignMaps(keepAlive: null);

            GameObject map;
            try
            {
                map = await mapLoader.LoadAsync(entry.MapAddress, mapParent, token);
                token.ThrowIfCancellationRequested();
                if (map == null)
                {
                    return FailLoad($"Cannot load map '{entry.MapAddress}'.");
                }

                DestroyForeignMaps(keepAlive: map);

                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, token);
                BakeNavMeshIfNeeded(map);
                PlaceActorsOnMap(map);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return null;
            }
            catch (Exception ex)
            {
                return FailLoad($"Cannot prepare map '{entry.MapAddress}': {ex.Message}");
            }

            isMapReady = true;
            LevelPrepared?.Invoke(entry);
            MapReady?.Invoke(map);

            if (preloadNextLevel && catalog.TryGetNextEntry(targetLevelNumber, out LevelMapEntry next))
            {
                mapLoader.PreloadAsync(next.MapAddress, token).Forget();
            }

            return map;
        }

        private GameObject FailLoad(string message)
        {
            ReleaseMapInstance();
            HasLoadFailed = true;
            Debug.LogError(message, this);
            OnMapLoadFailed?.Invoke();
            return null;
        }

        public void ReleaseMap()
        {
            CancelLoad();
            ReleaseMapInstance();
        }

        private void BakeNavMeshIfNeeded(GameObject map)
        {
            if (!bakeNavMeshOnMapReady)
            {
                return;
            }

            // Prefer baked NavMesh carried by the level prefab.
            if (map != null)
            {
                NavMeshSurface mapSurface = map.GetComponentInChildren<NavMeshSurface>(true);
                if (mapSurface != null && mapSurface.navMeshData != null)
                {
                    // Scene surface from a previous map must not stay merged into NavMesh.
                    if (navMeshSurface != null && navMeshSurface != mapSurface)
                    {
                        navMeshSurface.RemoveData();
                    }

                    if (!mapSurface.enabled)
                    {
                        mapSurface.enabled = true;
                    }

                    return;
                }
            }

            if (navMeshSurface == null)
            {
                Debug.LogError(
                    "[Zombie War] LevelMapBootstrap.navMeshSurface is not assigned. " +
                    "Create ZW_Navigation in the scene (menu: Zombie War/Setup And Bake NavMesh), " +
                    "then drag NavMeshSurface into LevelMapBootstrap. Do not Find/Add at runtime.",
                    this);
                return;
            }

            navMeshSurface.RemoveData();
            navMeshSurface.BuildNavMesh();
        }

        private void PlaceActorsOnMap(GameObject map)
        {
            if (waveManager == null)
            {
                return;
            }

            waveManager.PlaceActorsOnMap(map, CurrentEntry.ConstrainPlayerToNavMesh);
        }

        /// <summary>
        /// Removes baked / leftover map children under mapParent that are not the active Addressable instance.
        /// </summary>
        private void DestroyForeignMaps(GameObject keepAlive)
        {
            Transform parent = mapParent != null ? mapParent : transform;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (keepAlive != null && child.gameObject == keepAlive)
                {
                    continue;
                }

                NavMeshSurface leftoverSurface = child.GetComponentInChildren<NavMeshSurface>(true);
                if (leftoverSurface != null)
                {
                    leftoverSurface.RemoveData();
                }

                if (Application.isPlaying)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private void ReleaseMapInstance()
        {
            if (mapLoader == null)
            {
                return;
            }

            bool hadMap = mapLoader.HasMap;
            mapLoader.Release();
            isMapReady = false;
            if (hadMap)
            {
                MapReleased?.Invoke();
            }
        }

        private void CancelLoad()
        {
            if (loadCts == null)
            {
                return;
            }

            loadCts.Cancel();
            loadCts.Dispose();
            loadCts = null;
        }

        public static int ResolveSessionLevel(LevelMapCatalog catalog, int fallback = 1)
        {
            int requested;
            if (PlayerPrefs.HasKey(SESSION_LEVEL_KEY))
            {
                requested = PlayerPrefs.GetInt(SESSION_LEVEL_KEY);
            }
            else
            {
                var profile = ZombieWar.SDK.Data.UserProfileController.Instance;
                requested = profile != null ? profile.LEVEL : fallback;
            }

            return catalog != null && requested > 0 && catalog.TryGetEntry(requested, out _) ? requested : 1;
        }

        private const string SESSION_LEVEL_KEY = "ZW_SessionLevel";

        public static void PersistSessionLevel(int level)
        {
            int clamped = Mathf.Max(1, level);
            PlayerPrefs.SetInt(SESSION_LEVEL_KEY, clamped);
            // Keep profile key in sync so Menu PLAY and Clear All PlayerPrefs stay consistent.
            PlayerPrefs.SetInt("currentLevel", clamped);
            PlayerPrefs.Save();
        }
    }
}
