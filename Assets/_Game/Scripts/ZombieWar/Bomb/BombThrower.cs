using ZombieWar.Pooling;
using UnityEngine;

namespace ZombieWar.Bomb
{
    public sealed class BombThrower : MonoBehaviour
    {
        [SerializeField] private BombController bombPrefab;
        [SerializeField] private BombData bombData;
        [SerializeField] private Transform throwPoint;
        [SerializeField] private float throwForce = 8f;
        [SerializeField] private float upwardForce = 3f;
        [SerializeField] private float cooldown = 5f;

        private float nextThrowTime;
        public int SecondsRemaining => Mathf.Max(0, Mathf.CeilToInt(nextThrowTime - Time.time));

        public bool TryThrow()
        {
            if (Time.timeScale <= 0f || bombData == null || bombPrefab == null || throwPoint == null || Time.time < nextThrowTime)
            {
                return false;
            }

            BombController bomb = bombPrefab.Spawn(throwPoint.position, throwPoint.rotation);
            if (bomb == null)
            {
                return false;
            }

            nextThrowTime = Time.time + cooldown;
            bomb.Initialize(bombData, gameObject);
            Rigidbody body = bomb.Body;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                Vector3 force = throwPoint.forward * throwForce + Vector3.up * upwardForce;
                body.AddForce(force, ForceMode.VelocityChange);
            }

            return true;
        }
    }
}
