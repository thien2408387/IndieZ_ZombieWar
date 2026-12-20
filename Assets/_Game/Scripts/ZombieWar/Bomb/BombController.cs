using System.Collections;
using System.Collections.Generic;
using ZombieWar.Enemy;
using ZombieWar.SDK;
using ZombieWar.Pooling;
using UnityEngine;
using ZombieWar.Core;

namespace ZombieWar.Bomb
{
    public sealed class BombController : MonoBehaviour
    {
        [SerializeField] private BombData data;
        [SerializeField] private Rigidbody body;
        [SerializeField] private DamageableHitboxResolver hitboxResolver;
        [SerializeField] private int maxHits = 128;

        public Rigidbody Body => body;

        private readonly HashSet<IDamageable> affected = new HashSet<IDamageable>();
        private const float WARNING_DURATION = 0.6f;
        private static readonly int BASE_COLOR = Shader.PropertyToID("_BaseColor");
        private MeshRenderer shell;
        private MaterialPropertyBlock warning;
        private Collider[] hits;
        private GameObject owner;
        
        private void Awake()
        {
            shell = GetComponent<MeshRenderer>();
            warning = new MaterialPropertyBlock();
            warning.SetColor(BASE_COLOR, new Color(1f, 0.025f, 0.01f));
            hits = new Collider[Mathf.Max(16, maxHits)];
        }

        public void Initialize(BombData bombData, GameObject source)
        {
            data = bombData;
            owner = source;
            affected.Clear();
            StopAllCoroutines();
            StartCoroutine(FuseRoutine());
        }

        private IEnumerator FuseRoutine()
        {
            float fuse = data != null ? data.FuseTime : 1f;
            if (shell != null)
            {
                shell.SetPropertyBlock(null, 0);
                StartCoroutine(FlashWarning(fuse));
            }
            yield return new WaitForSeconds(fuse);
            Explode();
        }

        private IEnumerator FlashWarning(float fuse)
        {
            float remaining = Mathf.Min(fuse, WARNING_DURATION);
            if (fuse > remaining)
            {
                yield return new WaitForSeconds(fuse - remaining);
            }

            float start = Time.time;
            while (Time.time - start < remaining)
            {
                float progress = (Time.time - start) / remaining;
                bool flash = Mathf.Repeat(progress * 3f, 1f) < 0.55f;
                shell.SetPropertyBlock(flash ? warning : null, 0);
                yield return null;
            }
        }

        private void OnDisable()
        {
            if (shell != null)
            {
                shell.SetPropertyBlock(null, 0);
            }
        }

        private void Explode()
        {
            if (data == null)
            {
                gameObject.Recycle();
                return;
            }

            Vector3 center = transform.position;
            int count = Physics.OverlapSphereNonAlloc(center, data.Radius, hits, data.DamageMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit == null)
                {
                    continue;
                }

                Vector3 closestPoint = hit.ClosestPoint(center);
                Vector3 offset = closestPoint - center;
                float distance = offset.magnitude;
                float t = Mathf.Clamp01(distance / Mathf.Max(0.01f, data.Radius));
                float damage = Mathf.Lerp(data.MaxDamage, data.MinDamage, t);
                Vector3 direction = offset.sqrMagnitude > 0.0001f ? offset / distance : Vector3.up;

                DamageableHitbox hitbox = GetHitbox(hit);
                if (hitbox != null && hitbox.Damageable is ZombieHealth zombie && zombie.IsAlive && affected.Add(zombie))
                {
                    DamageInfo damageInfo = new DamageInfo(damage, closestPoint, direction, owner, DamageType.Explosion);
                    zombie.TakeDamage(damageInfo);
                    if (zombie.IsAlive && zombie.TryGetComponent(out ZombieMovement movement))
                    {
                        movement.ApplyPulse(direction, 1f - t);
                    }
                }

            }

            PooledVfx.Spawn(data.ExplosionVfxPrefab, center, Quaternion.identity, 2f);
            if (data.ExplosionClip != null && AudioController.Instance != null)
            {
                AudioController.Instance.PlaySound(data.ExplosionClip);
            }
            gameObject.Recycle();
        }

        private DamageableHitbox GetHitbox(Collider hit)
        {
            if (hitboxResolver != null && hitboxResolver.TryResolve(hit, out DamageableHitbox resolved))
            {
                return resolved;
            }
            return hit.GetComponentInParent<DamageableHitbox>();
        }
    }
}
