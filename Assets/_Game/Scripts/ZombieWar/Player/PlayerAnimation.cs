using UnityEngine;

namespace ZombieWar.Player
{
    public sealed class PlayerAnimation : MonoBehaviour
    {
        private static readonly int DefaultMoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int DefaultMotionSpeedHash = Animator.StringToHash("MotionSpeed");
        private static readonly int DefaultGroundedHash = Animator.StringToHash("Grounded");
        private static readonly int DefaultShootHash = Animator.StringToHash("Shoot");
        private static readonly int DefaultHitHash = Animator.StringToHash("Hit");
        private static readonly int DefaultDieHash = Animator.StringToHash("Die");

        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private int upperBodyLayerIndex = 1;
        [SerializeField] private float upperBodyWeight = 1f;
        // StarterAssets blend thresholds: Idle 0 / Shoot_Rifle 1.5 / Shoot_Rifle 6.
        [SerializeField] private float blendTreeMaxSpeed = 6f;
        [SerializeField] private float speedDampTime = 0.08f;
        [SerializeField] private float moveSnapIn = 0.85f;
        [SerializeField] private float moveSnapOut = 0.05f;
        [SerializeField] private float shootAnimCooldown = 0.2f;

        private Animator animator;
        private bool hasMotionSpeedParameter;
        private bool hasGroundedParameter;
        private bool hasMoveSpeedParameter;
        private bool usesManualAnimatorTick;
        private bool hasHitTrigger;
        private bool hasDieTrigger;
        private bool playingDeath;
        private float nextShootAnimTime;

        private int moveSpeedHash = DefaultMoveSpeedHash;
        private int motionSpeedHash = DefaultMotionSpeedHash;
        private int groundedHash = DefaultGroundedHash;
        private int shootHash = DefaultShootHash;
        private int hitHash = DefaultHitHash;
        private int dieHash = DefaultDieHash;

        private void Awake()
        {
            BindLocalDependencies();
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

            if (health == null)
            {
                health = GetComponent<PlayerHealth>();
            }
        }

        private void OnEnable()
        {
            if (health == null)
            {
                return;
            }

            health.Damaged += PlayHitHandler;
            health.Died += PlayDieHandler;
        }

        private void OnDisable()
        {
            if (health == null)
            {
                return;
            }

            health.Damaged -= PlayHitHandler;
            health.Died -= PlayDieHandler;
        }

        private void Update()
        {
            if (animator == null)
            {
                return;
            }

            if (playingDeath)
            {
                // Gameplay pauses at zero HP. Only the final pose continues to advance.
                animator.Update(Time.unscaledDeltaTime);
                return;
            }

            TickLocomotion(Time.deltaTime);
        }

        public void ApplyConfig(PlayerCharacterAnimationConfig config)
        {
            if (config == null)
            {
                return;
            }

            moveSpeedHash = ToHash(config.MoveSpeedParameter, DefaultMoveSpeedHash);
            shootHash = ToHash(config.ShootTrigger, DefaultShootHash);
            hitHash = ToHash(config.HitTrigger, DefaultHitHash);
            dieHash = ToHash(config.DieTrigger, DefaultDieHash);
        }

        public void SetAnimator(Animator value, RuntimeAnimatorController controller)
        {
            playingDeath = false;
            animator = value;
            if (animator == null)
            {
                ClearParameterFlags();
                usesManualAnimatorTick = false;
                return;
            }

            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
            }

            PrepareAnimator();
            CacheParameterFlags();
            ApplyDefaults();
            ApplyUpperBodyLayer();
        }

        public void PlayShoot()
        {
            if (animator == null || playingDeath || Time.time < nextShootAnimTime)
            {
                return;
            }

            nextShootAnimTime = Time.time + Mathf.Max(0.05f, shootAnimCooldown);
            animator.SetTrigger(shootHash);
        }

        private void TickLocomotion(float deltaTime)
        {
            if (hasMotionSpeedParameter)
            {
                animator.SetFloat(motionSpeedHash, 1f);
            }

            if (hasGroundedParameter)
            {
                animator.SetBool(groundedHash, true);
            }

            if (hasMoveSpeedParameter && movement != null)
            {
                float moveAmount = movement.MoveAmount;
                float blendSpeed = moveAmount * blendTreeMaxSpeed;

                // Soft snap near idle/full run so Speed does not linger in mid-blend.
                if (moveAmount <= moveSnapOut)
                {
                    animator.SetFloat(moveSpeedHash, 0f);
                }
                else if (moveAmount >= moveSnapIn)
                {
                    animator.SetFloat(moveSpeedHash, blendTreeMaxSpeed);
                }
                else
                {
                    animator.SetFloat(moveSpeedHash, blendSpeed, speedDampTime, deltaTime);
                }
            }

            // Manual-only tick: animator.enabled is false so Unity does not also advance it
            // (double Update was causing jerky locomotion).
            if (usesManualAnimatorTick)
            {
                animator.Update(deltaTime);
            }
        }

        private void PrepareAnimator()
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Addressable Survivalist needs an explicit tick in this scene, but must not
            // also receive Unity's automatic Animator update (that doubles delta and jitters).
            usesManualAnimatorTick = true;
            animator.enabled = false;
            animator.Rebind();
            animator.Update(0f);
        }

        private void ApplyDefaults()
        {
            if (hasMotionSpeedParameter)
            {
                animator.SetFloat(motionSpeedHash, 1f);
            }

            if (hasGroundedParameter)
            {
                animator.SetBool(groundedHash, true);
            }
        }

        private void ApplyUpperBodyLayer()
        {
            if (upperBodyLayerIndex < 0 || upperBodyLayerIndex >= animator.layerCount)
            {
                return;
            }

            animator.SetLayerWeight(upperBodyLayerIndex, upperBodyWeight);
        }

        private void CacheParameterFlags()
        {
            hasMoveSpeedParameter = HasParameter(moveSpeedHash);
            hasMotionSpeedParameter = HasParameter(motionSpeedHash);
            hasGroundedParameter = HasParameter(groundedHash);
            hasHitTrigger = HasParameter(hitHash, AnimatorControllerParameterType.Trigger);
            hasDieTrigger = HasParameter(dieHash, AnimatorControllerParameterType.Trigger);
        }

        private void ClearParameterFlags()
        {
            hasMoveSpeedParameter = false;
            hasMotionSpeedParameter = false;
            hasGroundedParameter = false;
            hasHitTrigger = false;
            hasDieTrigger = false;
        }

        private bool HasParameter(int parameterHash, AnimatorControllerParameterType? type = null)
        {
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].nameHash == parameterHash && (!type.HasValue || parameters[i].type == type.Value))
                {
                    return true;
                }
            }

            return false;
        }

        private static int ToHash(string parameterName, int fallbackHash)
        {
            if (string.IsNullOrWhiteSpace(parameterName))
            {
                return fallbackHash;
            }

            return Animator.StringToHash(parameterName);
        }

        private void PlayHitHandler()
        {
            if (animator == null || !hasHitTrigger || playingDeath || !health.IsAlive)
            {
                return;
            }

            animator.SetTrigger(hitHash);
        }

        private void PlayDieHandler()
        {
            if (animator == null || !hasDieTrigger || playingDeath)
            {
                return;
            }

            playingDeath = true;
            if (upperBodyLayerIndex > 0 && upperBodyLayerIndex < animator.layerCount)
            {
                animator.SetLayerWeight(upperBodyLayerIndex, 0f);
            }
            animator.SetTrigger(dieHash);
        }
    }
}
