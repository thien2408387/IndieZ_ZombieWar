using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ZombieWar.Pooling
{
    public sealed class AddressableComponentPool<TComponent> : IAddressablePool
        where TComponent : Component
    {
        private readonly MonoBehaviour owner;
        private readonly Transform poolRoot;
        private readonly Dictionary<string, PoolBucket> buckets = new Dictionary<string, PoolBucket>(8);

        public AddressableComponentPool(MonoBehaviour owner, string rootName)
        {
            this.owner = owner;

            GameObject rootObject = new GameObject(rootName);
            // Defer OnEnable and NavMesh registration until the spawn pose is set.
            rootObject.SetActive(false);
            poolRoot = rootObject.transform;
            poolRoot.SetParent(owner.transform, false);
        }

        public void Prewarm(string assetAddress, int count, Action completedHandler = null)
        {
            RunPrewarmAsync(assetAddress, count, owner.GetCancellationTokenOnDestroy())
                .ContinueWith(() => completedHandler?.Invoke())
                .Forget();
        }

        public UniTask PrewarmAsync(string assetAddress, int count, CancellationToken cancellationToken)
        {
            return RunPrewarmAsync(assetAddress, count, cancellationToken);
        }

        public void Get(string assetAddress, Vector3 position, Quaternion rotation, Action<TComponent> completedHandler)
        {
            RunGetAsync(assetAddress, position, rotation, owner.GetCancellationTokenOnDestroy())
                .ContinueWith(component => completedHandler?.Invoke(component))
                .Forget();
        }

        public UniTask<TComponent> GetAsync(
            string assetAddress,
            Vector3 position,
            Quaternion rotation,
            CancellationToken cancellationToken)
        {
            return RunGetAsync(assetAddress, position, rotation, cancellationToken);
        }

        public void Release(PooledInstance pooledInstance)
        {
            if (pooledInstance == null)
            {
                return;
            }

            TComponent component = pooledInstance.GetComponent<TComponent>();
            if (component == null)
            {
                return;
            }

            string assetAddress = pooledInstance.PoolKey;
            if (!IsValidAddress(assetAddress) || !buckets.TryGetValue(assetAddress, out PoolBucket bucket))
            {
                DespawnAndDestroy(component);
                return;
            }

            Despawn(component);
            bucket.Active.Remove(component);
            bucket.Available.Push(component);
            component.transform.SetParent(poolRoot, false);
        }

        public void ReleaseAll()
        {
            foreach (KeyValuePair<string, PoolBucket> pair in buckets)
            {
                DestroyBucketInstances(pair.Value);
                ReleasePrefabHandle(pair.Value);
            }

            buckets.Clear();
        }

        private async UniTask RunPrewarmAsync(string assetAddress, int count, CancellationToken cancellationToken)
        {
            if (!IsValidAddress(assetAddress))
            {
                return;
            }

            PoolBucket bucket = await EnsureBucketLoadedAsync(assetAddress, cancellationToken);
            if (bucket == null)
            {
                return;
            }

            int targetCount = Mathf.Max(0, count);
            for (int i = bucket.Available.Count; i < targetCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                TComponent created = CreateInstance(bucket, assetAddress);
                if (created != null)
                {
                    bucket.Available.Push(created);
                }
            }
        }

        private async UniTask<TComponent> RunGetAsync(
            string assetAddress,
            Vector3 position,
            Quaternion rotation,
            CancellationToken cancellationToken)
        {
            if (!IsValidAddress(assetAddress))
            {
                return null;
            }

            PoolBucket bucket = await EnsureBucketLoadedAsync(assetAddress, cancellationToken);
            if (bucket == null)
            {
                return null;
            }

            TComponent instance = TakeOrCreate(bucket, assetAddress);
            if (instance == null)
            {
                Debug.LogWarning($"Pool could not provide instance. Address: {assetAddress}", owner);
                return null;
            }

            ActivateInstance(instance, position, rotation);
            return instance;
        }

        private static bool IsValidAddress(string assetAddress)
        {
            return !string.IsNullOrWhiteSpace(assetAddress);
        }

        private UniTask<PoolBucket> EnsureBucketLoadedAsync(string assetAddress, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!buckets.TryGetValue(assetAddress, out PoolBucket bucket))
            {
                // Prewarm and spawn may request the same prefab in the same frame.
                bucket = new PoolBucket();
                buckets.Add(assetAddress, bucket);
                LoadBucketAsync(assetAddress, bucket).Forget();
            }

            return bucket.Ready.Task.AttachExternalCancellation(cancellationToken);
        }

        private async UniTask LoadBucketAsync(string assetAddress, PoolBucket bucket)
        {
            AsyncOperationHandle<GameObject> handle = default;
            try
            {
                handle = Addressables.LoadAssetAsync<GameObject>(assetAddress);
                await handle.ToUniTask(cancellationToken: owner.GetCancellationTokenOnDestroy());

                if (!buckets.TryGetValue(assetAddress, out PoolBucket current) || current != bucket)
                {
                    bucket.Ready.TrySetCanceled();
                    return;
                }

                if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                {
                    throw new InvalidOperationException($"Could not load pool prefab: {assetAddress}", handle.OperationException);
                }

                bucket.PrefabHandle = handle;
                bucket.Prefab = handle.Result;
                handle = default;
                bucket.Ready.TrySetResult(bucket);
            }
            catch (Exception exception)
            {
                if (buckets.TryGetValue(assetAddress, out PoolBucket current) && current == bucket)
                {
                    buckets.Remove(assetAddress);
                }

                if (exception is OperationCanceledException)
                {
                    bucket.Ready.TrySetCanceled();
                }
                else
                {
                    Debug.LogWarning($"Pool load failed for {assetAddress}: {exception.Message}", owner);
                    bucket.Ready.TrySetResult(null);
                }
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
        }

        private TComponent TakeOrCreate(PoolBucket bucket, string assetAddress)
        {
            while (bucket.Available.Count > 0)
            {
                TComponent candidate = bucket.Available.Pop();
                if (candidate != null)
                {
                    bucket.Active.Add(candidate);
                    return candidate;
                }
            }

            TComponent created = CreateInstance(bucket, assetAddress);
            if (created != null)
            {
                bucket.Active.Add(created);
            }

            return created;
        }

        private TComponent CreateInstance(PoolBucket bucket, string assetAddress)
        {
            if (bucket.Prefab == null)
            {
                return null;
            }

            GameObject instance = UnityEngine.Object.Instantiate(bucket.Prefab, poolRoot);
            instance.name = bucket.Prefab.name;

            TComponent component = instance.GetComponent<TComponent>();
            if (component == null)
            {
                Debug.LogWarning($"Prefab does not have required component {typeof(TComponent).Name}. Address: {assetAddress}", owner);
                UnityEngine.Object.Destroy(instance);
                return null;
            }

            BindPooledInstance(instance, assetAddress);
            instance.SetActive(false);
            return component;
        }

        private void BindPooledInstance(GameObject instance, string assetAddress)
        {
            PooledInstance pooledInstance = instance.GetComponent<PooledInstance>();
            if (pooledInstance == null)
            {
                pooledInstance = instance.AddComponent<PooledInstance>();
            }

            IPoolReleaseListener releaseListener = instance.GetComponent<IPoolReleaseListener>();
            pooledInstance.Bind(this, assetAddress, releaseListener);
        }

        private static void ActivateInstance(TComponent component, Vector3 position, Quaternion rotation)
        {
            Transform instanceTransform = component.transform;
            // NavMeshAgent must not stay under a pooled parent with scale/rotation.
            instanceTransform.SetParent(null, true);
            instanceTransform.SetPositionAndRotation(position, rotation);
            component.gameObject.SetActive(true);
        }

        private static void Despawn(TComponent component)
        {
            if (component is IPoolable poolable)
            {
                poolable.OnDespawn();
                return;
            }

            component.gameObject.SetActive(false);
        }

        private static void DespawnAndDestroy(TComponent component)
        {
            Despawn(component);
            UnityEngine.Object.Destroy(component.gameObject);
        }

        private static void DestroyBucketInstances(PoolBucket bucket)
        {
            foreach (TComponent component in bucket.Active)
            {
                if (component != null)
                {
                    DespawnAndDestroy(component);
                }
            }

            bucket.Active.Clear();

            while (bucket.Available.Count > 0)
            {
                TComponent component = bucket.Available.Pop();
                if (component != null)
                {
                    UnityEngine.Object.Destroy(component.gameObject);
                }
            }
        }

        private static void ReleasePrefabHandle(PoolBucket bucket)
        {
            if (!bucket.PrefabHandle.IsValid())
            {
                return;
            }

            Addressables.Release(bucket.PrefabHandle);
            bucket.PrefabHandle = default;
            bucket.Prefab = null;
        }

        private sealed class PoolBucket
        {
            public readonly UniTaskCompletionSource<PoolBucket> Ready = new UniTaskCompletionSource<PoolBucket>();
            public GameObject Prefab;
            public AsyncOperationHandle<GameObject> PrefabHandle;
            public readonly Stack<TComponent> Available = new Stack<TComponent>(32);
            public readonly HashSet<TComponent> Active = new HashSet<TComponent>();
        }
    }
}
