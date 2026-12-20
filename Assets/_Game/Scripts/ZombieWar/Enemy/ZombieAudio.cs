using UnityEngine;
using ZombieWar.SDK;
using ZombieWar.Core;

namespace ZombieWar.Enemy
{
    /// <summary>
    /// Zombie SFX: chase (moan/grunt), hit, death.
    /// Drag clips in Inspector or apply Addressable-loaded clips from config.
    /// </summary>
    public sealed class ZombieAudio : MonoBehaviour
    {
        [SerializeField] private ZombieHealth health;
        [SerializeField] private AudioSource audioSource;

        [SerializeField] private AudioClip chaseClip;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip deathClip;

        [SerializeField] private float chaseIntervalMin = 2.8f;
        [SerializeField] private float chaseIntervalMax = 4.5f;
        [SerializeField] [Range(0f, 1f)] private float chaseVolume = 0.85f;
        [SerializeField] [Range(0f, 1f)] private float hitVolume = 1f;
        [SerializeField] [Range(0f, 1f)] private float deathVolume = 1f;

        private float nextChaseSoundTime;
        private bool isListening;
        private bool isActive;
        private bool usesCentralTick;

        private void Awake()
        {
            BindLocalDependencies();
            EnsureAudioSource();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            BindLocalDependencies();
        }
#endif

        private void OnEnable()
        {
            BeginListen();
        }

        private void OnDisable()
        {
            EndListen();
            StopVoice();
        }

        private void Update()
        {
            if (usesCentralTick)
            {
                return;
            }

            Tick(Time.deltaTime);
        }

        public void SetCentralTick(bool value)
        {
            usesCentralTick = value;
        }

        public void ApplyConfig(ZombieEnemyAudioConfig config)
        {
            if (config == null)
            {
                return;
            }

            if (config.ChaseClip != null)
            {
                chaseClip = config.ChaseClip;
            }

            if (config.HitClip != null)
            {
                hitClip = config.HitClip;
            }

            if (config.DeathClip != null)
            {
                deathClip = config.DeathClip;
            }

            chaseIntervalMin = config.ChaseIntervalMin;
            chaseIntervalMax = config.ChaseIntervalMax;
        }

        public void OnSpawn()
        {
            isActive = true;
            BindLocalDependencies();
            EnsureAudioSource();
            BeginListen();

            // First chase voice shortly after spawn so loading→spawn feedback is audible.
            PlayChase();
            ScheduleNextChaseSound(immediate: false);
        }

        public void OnDespawn()
        {
            isActive = false;
            StopVoice();
        }

        public void Tick(float deltaTime)
        {
            if (!isActive || health == null || !health.IsAlive)
            {
                return;
            }

            if (Time.time < nextChaseSoundTime)
            {
                return;
            }

            PlayChase();
            ScheduleNextChaseSound(immediate: false);
        }

        public void PlayChase()
        {
            PlayOneShot(chaseClip, chaseVolume);
        }

        public void PlayHit()
        {
            PlayOneShot(hitClip, hitVolume);
        }

        public void PlayDeath()
        {
            StopVoice();
            PlayOneShot(deathClip, deathVolume);
        }

        private void BindLocalDependencies()
        {
            if (health == null)
            {
                health = GetComponent<ZombieHealth>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
        }

        private void EnsureAudioSource()
        {
            if (audioSource != null)
            {
                ConfigureAudioSource(audioSource);
                return;
            }

            audioSource = gameObject.AddComponent<AudioSource>();
            ConfigureAudioSource(audioSource);
        }

        private static void ConfigureAudioSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.loop = false;
            // Mix 2D/3D so chase voice stays audible while zombies approach from distance.
            source.spatialBlend = 0.65f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 45f;
        }

        private void BeginListen()
        {
            if (isListening || health == null)
            {
                return;
            }

            health.Hit += OnHit;
            health.Died += OnDied;
            isListening = true;
        }

        private void EndListen()
        {
            if (!isListening || health == null)
            {
                return;
            }

            health.Hit -= OnHit;
            health.Died -= OnDied;
            isListening = false;
        }

        private void OnHit(DamageInfo _)
        {
            if (!isActive)
            {
                return;
            }

            PlayHit();
        }

        private void OnDied()
        {
            isActive = false;
            PlayDeath();
        }

        private void ScheduleNextChaseSound(bool immediate)
        {
            float delay = immediate
                ? Random.Range(0.15f, 0.8f)
                : Random.Range(chaseIntervalMin, chaseIntervalMax);
            nextChaseSoundTime = Time.time + delay;
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null)
            {
                return;
            }

            EnsureAudioSource();
            if (audioSource == null)
            {
                return;
            }

            audioSource.PlayOneShot(clip, Mathf.Clamp01(volume) * AudioController.SFX_VOLUME_SCALE);
        }

        private void StopVoice()
        {
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }
    }
}
