using UnityEngine;
using UnityEngine.AI;

namespace ZombieWar.Player
{
    public sealed class PlayerMovement : MonoBehaviour
    {
        [SerializeField] private Joystick joystick = null;
        [SerializeField] private Transform visualRoot = null;
        [SerializeField] private EnemyTargetScanner targetScanner = null;

        [SerializeField] private float rotationDegreesPerSecond = 360f;

        // Gravity
        [SerializeField] private float gravity = -25f;

        // Ground detection
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private float groundCheckHeight = 1.0f;
        [SerializeField] private float groundCheckDistance = 2.0f;
        [SerializeField] private float groundOffset = 0.02f;
        [SerializeField] private float maxSlopeAngle = 50f;

        [SerializeField] private float combatFacingExitGrace = 0.2f;

        private float moveSpeed = 5f;
        private float verticalVelocity;

        private Vector3 moveDirection;
        private bool combatFacingActive;
        private float combatFacingExitAt;

        public float MoveAmount { get; private set; }

        public Vector3 MoveDirection => moveDirection;
        public bool ConstrainToNavMesh { get; set; }

        public Vector3 FacingDirection
        {
            get
            {
                Transform facingRoot = visualRoot != null ? visualRoot : transform;

                Vector3 facing = facingRoot.forward;
                facing.y = 0f;

                return facing.sqrMagnitude > 0.0001f
                    ? facing.normalized
                    : Vector3.forward;
            }
        }

        public bool HasCombatTarget =>
            targetScanner != null &&
            targetScanner.CurrentTarget != null;

        public void ApplyMoveSpeed(float value)
        {
            moveSpeed = Mathf.Max(0f, value);
        }

        public void SnapToGroundHeight(float worldY)
        {
            Vector3 position = transform.position;
            position.y = worldY;

            transform.position = position;
            verticalVelocity = 0f;
        }
        public void FaceWorldDirection(Vector3 worldDirection, bool instant)
        {
            worldDirection.y = 0f;

            if (worldDirection.sqrMagnitude < 0.001f)
            {
                return;
            }

            Transform facingRoot = visualRoot != null
                ? visualRoot
                : transform;

            Quaternion targetRotation =
                Quaternion.LookRotation(
                    worldDirection.normalized,
                    Vector3.up);

            if (instant)
            {
                facingRoot.rotation = targetRotation;
                return;
            }

            facingRoot.rotation = Quaternion.RotateTowards(
                facingRoot.rotation,
                targetRotation,
                rotationDegreesPerSecond * Time.deltaTime);
        }

        #region Unity Lifecycle

        private void Awake()
        {
            if (targetScanner == null)
            {
                targetScanner = GetComponent<EnemyTargetScanner>();
            }
        }

#if UNITY_EDITOR

        private void OnValidate()
        {
            if (targetScanner == null)
            {
                targetScanner = GetComponent<EnemyTargetScanner>();
            }

            maxSlopeAngle = Mathf.Clamp(maxSlopeAngle, 0f, 89f);
        }

#endif

        #endregion

        #region Update

        private void Update()
        {
            UpdateMoveDirection();
            MovePlayer();
            UpdateCombatFacingLatch();

            // PlayerCombat owns rotation while combat facing is active.
            if (!combatFacingActive)
            {
                RotateVisual(moveDirection);
            }
        }

        private void UpdateCombatFacingLatch()
        {
            if (HasCombatTarget)
            {
                combatFacingActive = true;
                combatFacingExitAt =
                    Time.time + Mathf.Max(0f, combatFacingExitGrace);

                return;
            }

            if (combatFacingActive &&
                Time.time >= combatFacingExitAt)
            {
                combatFacingActive = false;
            }
        }

        #endregion

        #region Movement

        private void UpdateMoveDirection()
        {
            Vector2 input = GetMoveInput();

            moveDirection = new Vector3(
                input.x,
                0f,
                input.y);

            MoveAmount =
                Mathf.Clamp01(moveDirection.magnitude);

            if (moveDirection.sqrMagnitude > 1f)
            {
                moveDirection.Normalize();
            }
        }

        private Vector2 GetMoveInput()
        {
            if (joystick == null)
            {
                return Vector2.zero;
            }

            return joystick.Direction;
        }

        private void MovePlayer()
        {
            Vector3 displacement =
                moveDirection *
                (moveSpeed * Time.deltaTime);

            if (ConstrainToNavMesh)
            {
                MoveOnNavMesh(displacement);
                return;
            }

            // First try to detect the ground at the current position.
            RaycastHit groundHit;

            if (TryGetGround(out groundHit))
            {
                // Check whether this surface is walkable.
                float slopeAngle =
                    Vector3.Angle(
                        groundHit.normal,
                        Vector3.up);

                if (slopeAngle <= maxSlopeAngle)
                {
                    // Project movement onto the slope.
                    Vector3 slopeMovement =
                        Vector3.ProjectOnPlane(
                            displacement,
                            groundHit.normal);

                    displacement.x = slopeMovement.x;
                    displacement.z = slopeMovement.z;

                    // Put the player on the slope.
                    float targetY =
                        groundHit.point.y + groundOffset;

                    displacement.y =
                        targetY - transform.position.y;

                    verticalVelocity = 0f;

                    transform.position += displacement;

                    return;
                }
            }
            ApplyGravity(ref displacement);

            transform.position += displacement;
        }

        private void MoveOnNavMesh(Vector3 displacement)
        {
            if (displacement.sqrMagnitude < 0.0000001f)
            {
                return;
            }

            Vector3 start = transform.position - Vector3.up * groundOffset;
            Vector3 destination = start + displacement;
            if (NavMesh.Raycast(start, destination, out NavMeshHit hit, NavMesh.AllAreas))
            {
                // Slide along the obstacle while keeping the next ray inside the mesh.
                Vector3 slide = Vector3.ProjectOnPlane(displacement, hit.normal);
                destination = start + slide;
                if (NavMesh.Raycast(start, destination, out hit, NavMesh.AllAreas))
                {
                    return;
                }
            }

            if (NavMesh.SamplePosition(destination, out NavMeshHit ground, 0.2f, NavMesh.AllAreas))
            {
                transform.position = ground.position + Vector3.up * groundOffset;
            }
        }

        private bool TryGetGround(out RaycastHit hit)
        {
            Vector3 origin =
                transform.position +
                Vector3.up * groundCheckHeight;

            float rayDistance =
                groundCheckHeight +
                groundCheckDistance;

            return Physics.Raycast(
                origin,
                Vector3.down,
                out hit,
                rayDistance,
                groundMask,
                QueryTriggerInteraction.Collide);
        }

        private void ApplyGravity(ref Vector3 displacement)
        {
            verticalVelocity +=
                gravity * Time.deltaTime;

            displacement.y +=
                verticalVelocity * Time.deltaTime;
        }

        private void RotateVisual(Vector3 direction)
        {
            if (visualRoot == null ||
                direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            Quaternion targetRotation =
                Quaternion.LookRotation(
                    direction,
                    Vector3.up);

            visualRoot.rotation =
                Quaternion.RotateTowards(
                    visualRoot.rotation,
                    targetRotation,
                    rotationDegreesPerSecond *
                    Time.deltaTime);
        }

        #endregion
    }
}

