using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ZombieWar.Player
{
    public sealed class PlayerCharacterPrefabLoader
    {
        private readonly MonoBehaviour owner;
        private readonly InstanceSetup instanceSetup = new InstanceSetup();

        private AsyncOperationHandle<GameObject> characterInstanceHandle;
        private Action<Animator> completedHandler;
        private GameObject characterInstance;
        private bool isLoading;

        public PlayerCharacterPrefabLoader(MonoBehaviour owner)
        {
            this.owner = owner;
        }

        public void Load(PlayerCharacterAssetConfig config, Transform parent, Action<Animator> completedHandler)
        {
            if (isLoading || characterInstance != null)
            {
                return;
            }

            if (config == null || string.IsNullOrWhiteSpace(config.PrefabAddress))
            {
                return;
            }

            this.completedHandler = completedHandler;
            isLoading = true;

            try
            {
                characterInstanceHandle = Addressables.InstantiateAsync(config.PrefabAddress, parent);
                characterInstanceHandle.Completed += OnInstantiateCompleted;
            }
            catch (InvalidKeyException)
            {
                isLoading = false;
            }
        }

        public void Release()
        {
            if (!characterInstanceHandle.IsValid())
            {
                return;
            }

            characterInstanceHandle.Completed -= OnInstantiateCompleted;
            Addressables.ReleaseInstance(characterInstanceHandle);
            characterInstanceHandle = default;
            characterInstance = null;
            completedHandler = null;
            isLoading = false;
        }

        private void OnInstantiateCompleted(AsyncOperationHandle<GameObject> handle)
        {
            isLoading = false;

            if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
            {
                return;
            }

            characterInstance = handle.Result;
            Animator characterAnimator = instanceSetup.Prepare(characterInstance);
            completedHandler?.Invoke(characterAnimator);
        }

        // One-time prepare for the spawned character instance (owned by PrefabLoader).
        private sealed class InstanceSetup
        {
            private static readonly string[] FirstPersonRootNames =
            {
                "FPS_HANDS",
            };

            public Animator Prepare(GameObject characterInstance)
            {
                if (characterInstance == null)
                {
                    return null;
                }

                ResetLocalTransform(characterInstance.transform);
                DisableFirstPersonRoots(characterInstance.transform);
                return SelectPrimaryAnimator(characterInstance);
            }

            private static void ResetLocalTransform(Transform characterTransform)
            {
                characterTransform.localPosition = Vector3.zero;
                characterTransform.localRotation = Quaternion.identity;
                characterTransform.localScale = new Vector3(2f, 2f, 2f);
            }

            private static void DisableFirstPersonRoots(Transform characterRoot)
            {
                for (int i = 0; i < FirstPersonRootNames.Length; i++)
                {
                    Transform firstPersonRoot = FindChildByName(characterRoot, FirstPersonRootNames[i]);
                    if (firstPersonRoot != null)
                    {
                        firstPersonRoot.gameObject.SetActive(false);
                    }
                }
            }

            private static Transform FindChildByName(Transform root, string objectName)
            {
                if (root.name == objectName)
                {
                    return root;
                }

                for (int i = 0; i < root.childCount; i++)
                {
                    Transform found = FindChildByName(root.GetChild(i), objectName);
                    if (found != null)
                    {
                        return found;
                    }
                }

                return null;
            }

            private static Animator SelectPrimaryAnimator(GameObject characterRoot)
            {
                Animator[] animators = characterRoot.GetComponentsInChildren<Animator>(true);
                if (animators.Length == 0)
                {
                    return null;
                }

                Animator primary = null;
                RuntimeAnimatorController sharedController = null;

                for (int i = 0; i < animators.Length; i++)
                {
                    Animator candidate = animators[i];
                    if (candidate.runtimeAnimatorController != null)
                    {
                        sharedController = candidate.runtimeAnimatorController;
                    }

                    if (!IsValidHumanoidAnimator(candidate))
                    {
                        continue;
                    }

                    if (primary == null || IsDeeper(candidate.transform, primary.transform))
                    {
                        primary = candidate;
                    }
                }

                if (primary == null)
                {
                    primary = animators[0];
                }

                if (primary.runtimeAnimatorController == null)
                {
                    primary.runtimeAnimatorController = sharedController;
                }

                for (int i = 0; i < animators.Length; i++)
                {
                    Animator other = animators[i];
                    if (other == primary)
                    {
                        continue;
                    }

                    other.enabled = false;
                    other.runtimeAnimatorController = null;
                }

                primary.enabled = true;
                primary.applyRootMotion = false;
                primary.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                return primary;
            }

            private static bool IsValidHumanoidAnimator(Animator animator)
            {
                return animator.avatar != null
                       && animator.avatar.isValid
                       && animator.avatar.isHuman
                       && animator.GetBoneTransform(HumanBodyBones.Hips) != null;
            }

            private static bool IsDeeper(Transform candidate, Transform current)
            {
                return GetDepth(candidate) > GetDepth(current);
            }

            private static int GetDepth(Transform transform)
            {
                int depth = 0;
                Transform current = transform;
                while (current.parent != null)
                {
                    depth++;
                    current = current.parent;
                }

                return depth;
            }
        }
    }
}
