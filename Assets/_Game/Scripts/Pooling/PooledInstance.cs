using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace ZombieWar.Pooling
{
    public sealed class PooledInstance : MonoBehaviour
    {
        private IAddressablePool pool;
        private IPoolReleaseListener releaseListener;
        private string poolKey;
        private CancellationTokenSource releaseCts;

        public string PoolKey => poolKey;

        public void Bind(IAddressablePool ownerPool, string key, IPoolReleaseListener listener)
        {
            pool = ownerPool;
            poolKey = key;
            releaseListener = listener;
        }

        private void OnEnable()
        {
            if (releaseListener != null)
            {
                releaseListener.ReleaseRequested += ScheduleRelease;
            }
        }

        private void OnDisable()
        {
            if (releaseListener != null)
            {
                releaseListener.ReleaseRequested -= ScheduleRelease;
            }

            CancelRelease();
        }

        private void ScheduleRelease()
        {
            if (pool == null)
            {
                return;
            }

            CancelRelease();
            releaseCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            ReleaseAfterDelayAsync(releaseCts.Token).Forget();
        }

        private async UniTask ReleaseAfterDelayAsync(CancellationToken cancellationToken)
        {
            float delay = releaseListener != null ? releaseListener.ReleaseDelay : 0f;
            if (delay > 0f)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested || pool == null)
            {
                return;
            }

            pool.Release(this);
        }

        private void CancelRelease()
        {
            if (releaseCts == null)
            {
                return;
            }

            releaseCts.Cancel();
            releaseCts.Dispose();
            releaseCts = null;
        }
    }
}
