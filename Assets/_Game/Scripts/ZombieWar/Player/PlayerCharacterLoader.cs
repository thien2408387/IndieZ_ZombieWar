using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ZombieWar.Player
{
    public interface IPlayerWeaponAttach
    {
        void Bind(Animator humanoidAnimator);
    }

    public sealed class PlayerCharacterLoader : MonoBehaviour
    {
        [SerializeField] private AssetReferenceT<TextAsset> characterConfigReference;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerAnimation playerAnimation;
        [SerializeField] private MonoBehaviour playerWeaponAttachBehaviour;

        private PlayerCharacterConfigLoader configLoader;
        private PlayerCharacterPrefabLoader prefabLoader;
        private PlayerAnimatorControllerLoader animatorControllerLoader;
        private PlayerCharacterRuntimeBinder runtimeBinder;
        private PlayerCharacterConfig characterConfig;
        private Animator characterAnimator;
        private IPlayerWeaponAttach playerWeaponAttach;
        private bool hasValidDependencies;

        private void Awake()
        {
            BindLocalDependencies();
            hasValidDependencies = ValidateDependencies();
            if (!hasValidDependencies)
            {
                return;
            }

            configLoader = new PlayerCharacterConfigLoader(characterConfigReference, this);
            prefabLoader = new PlayerCharacterPrefabLoader(this);
            animatorControllerLoader = new PlayerAnimatorControllerLoader(this);
            runtimeBinder = new PlayerCharacterRuntimeBinder(movement, playerAnimation);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            BindLocalDependencies();
        }
#endif

        private void BindLocalDependencies()
        {
            if (movement == null)
            {
                movement = GetComponent<PlayerMovement>();
            }

            if (playerAnimation == null)
            {
                playerAnimation = GetComponent<PlayerAnimation>();
            }

            if (playerWeaponAttachBehaviour == null)
            {
                MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (behaviours[i] is IPlayerWeaponAttach)
                    {
                        playerWeaponAttachBehaviour = behaviours[i];
                        break;
                    }
                }
            }

            playerWeaponAttach = playerWeaponAttachBehaviour as IPlayerWeaponAttach;

            if (visualRoot == null)
            {
                visualRoot = transform;
            }
        }

        private void OnEnable()
        {
            if (!hasValidDependencies)
            {
                return;
            }

            LoadCharacter();
        }

        private void OnDisable()
        {
            configLoader?.Release();
            prefabLoader?.Release();
            animatorControllerLoader?.Release();
        }

        private bool ValidateDependencies()
        {
            if (characterConfigReference == null || !characterConfigReference.RuntimeKeyIsValid())
            {
                return false;
            }

            if (movement == null)
            {
                return false;
            }

            if (playerAnimation == null)
            {
                return false;
            }

            return true;
        }

        private void LoadCharacter()
        {
            configLoader.Load(OnCharacterConfigLoaded);
        }

        private void OnCharacterConfigLoaded(PlayerCharacterConfig config)
        {
            characterConfig = config;
            runtimeBinder.ApplyStats(characterConfig.Stats);
            prefabLoader.Load(characterConfig.Character, visualRoot, OnCharacterPrefabLoaded);
        }

        private void OnCharacterPrefabLoaded(Animator animator)
        {
            characterAnimator = animator;
            animatorControllerLoader.Load(characterConfig.Animation, OnAnimatorControllerLoaded);
        }

        private void OnAnimatorControllerLoaded(RuntimeAnimatorController controller)
        {
            runtimeBinder.BindAnimator(characterConfig.Animation, characterAnimator, controller);
            playerWeaponAttach?.Bind(characterAnimator);
        }
    }
}
