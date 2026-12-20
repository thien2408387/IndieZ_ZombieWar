using UnityEngine;
using ZombieWar.SDK;
using ZombieWar.Core;

namespace ZombieWar.Weapon
{
    public sealed class WeaponSwitchVfx : MonoBehaviour
    {
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Transform glintAnchor;

        [Header("Switch SFX")]
        [SerializeField] private AudioClip switchClip;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] [Range(0f, 1f)] private float switchVolume = 1f;
        [SerializeField] private bool playOnInitialEquip;

        private bool hasSeenInitialEquip;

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
            hasSeenInitialEquip = weaponController != null && weaponController.IsReady;

            if (weaponController != null)
            {
                weaponController.WeaponChanged += OnWeaponChanged;
            }
        }

        private void OnDisable()
        {
            if (elapsed < DURATION)
            {
                elapsed = DURATION;
                DrawSwap(1f);
            }

            if (weaponController != null)
            {
                weaponController.WeaponChanged -= OnWeaponChanged;
            }
        }

        public void Play()
        {
            PlaySwitchEffects();
        }

        public void PlaySwitchEffects()
        {
            PlayTacticalSwap();
            PlaySwitchSound();
        }

        public void PlaySwitchSound()
        {
            if (switchClip == null)
            {
                return;
            }

            EnsureAudioSource();
            if (audioSource == null)
            {
                return;
            }

            audioSource.PlayOneShot(switchClip, Mathf.Clamp01(switchVolume) * AudioController.SFX_VOLUME_SCALE);
        }

        private void BindLocalDependencies()
        {
            if (weaponController == null)
            {
                weaponController = GetComponent<WeaponController>();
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
                return;
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.2f;
            audioSource.loop = false;
        }

        private void OnWeaponChanged(GunData _, int __)
        {
            if (!playOnInitialEquip && !hasSeenInitialEquip)
            {
                hasSeenInitialEquip = true;
                return;
            }

            hasSeenInitialEquip = true;
            PlaySwitchEffects();
        }

        private const float DURATION = 0.3f;
        private const int SEGMENTS = 28;
        private readonly LineRenderer[] arcs = new LineRenderer[2];
        private readonly LineRenderer[] sparks = new LineRenderer[4];
        private float elapsed = DURATION;

        private LineRenderer CreateLine(string label, Transform anchor, int points, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(anchor, false);
            line.useWorldSpace = false;
            line.sharedMaterial = lineMaterial;
            line.positionCount = points;
            line.startWidth = width * 0.15f;
            line.endWidth = width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void PlayTacticalSwap()
        {
            if (lineMaterial == null)
            {
                return;
            }

            if (arcs[0] == null)
            {
                for (int i = 0; i < arcs.Length; i++)
                {
                    var arc = CreateLine("Swap Arc", transform, SEGMENTS + 1, 0.085f);
                    arcs[i] = arc;
                    arc.transform.localPosition = Vector3.up * 0.08f;
                    arc.alignment = LineAlignment.TransformZ;
                    for (int j = 0; j <= SEGMENTS; j++)
                    {
                        float angle = j * 125f / SEGMENTS * Mathf.Deg2Rad;
                        arc.SetPosition(j, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
                    }
                }

                for (int i = 0; i < sparks.Length; i++)
                {
                    sparks[i] = CreateLine("Swap Glint", glintAnchor != null ? glintAnchor : transform, 2, 0.045f);
                }
            }

            elapsed = 0f;
            DrawSwap(0f);
        }

        private void LateUpdate()
        {
            if (elapsed >= DURATION)
            {
                return;
            }

            elapsed += Time.deltaTime;
            DrawSwap(Mathf.Clamp01(elapsed / DURATION));
        }

        private void DrawSwap(float t)
        {
            float ease = 1f - (1f - t) * (1f - t);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < arcs.Length; i++)
            {
                var arc = arcs[i];
                arc.enabled = t < 1f;
                arc.transform.localRotation = Quaternion.Euler(0f, 180f * i + 75f * ease, 0f) * Quaternion.Euler(90f, 0f, 0f);
                arc.transform.localScale = Vector3.one * Mathf.Lerp(1.12f, 0.45f, t * t);
                arc.startColor = new Color(1f, 0.32f, 0.02f, alpha * 0.55f);
                arc.endColor = new Color(1f, 0.82f, 0.18f, alpha);
            }

            float flash = Mathf.Clamp01(t * 1.6f);
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i];
                spark.enabled = flash < 1f;
                Vector3 ray = Quaternion.Euler(0f, i * 90f + 35f, 0f) * Vector3.forward;
                ray.y = 0.45f;
                spark.SetPosition(0, ray * (0.06f + 0.48f * flash));
                spark.SetPosition(1, ray * (0.27f + 0.27f * flash));
                spark.startColor = new Color(1f, 0.52f, 0.08f, 1f - flash);
                spark.endColor = new Color(1f, 0.96f, 0.68f, 1f - flash);
            }
        }
    }
}
