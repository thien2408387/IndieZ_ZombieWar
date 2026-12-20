using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ZombieWar.Weapon
{
    /// <summary>
    /// Attaches the current GunData visual (Addressables) to the humanoid RightHand and wires fire/recoil roots.
    /// </summary>
    public sealed class PlayerWeaponAttach : MonoBehaviour, ZombieWar.Player.IPlayerWeaponAttach
    {
        private const string WEAPON_SOCKET_NAME = "WeaponSocket";
        private const string RECOIL_ROOT_NAME = "RecoilRoot";
        private const string FIRE_POINT_NAME = "FirePoint";

        [SerializeField] private WeaponController weaponController;
        [SerializeField] private ProjectileWeapon projectileWeapon;
        [SerializeField] private GunRecoil gunRecoil;
        [SerializeField] private HumanBodyBones handBone = HumanBodyBones.RightHand;

        private Animator characterAnimator;
        private Transform weaponSocket;
        private Transform recoilRoot;
        private GameObject currentVisual;
        private Transform currentFirePoint;
        private AsyncOperationHandle<GameObject> visualHandle;
        private int equipRequestId;
        private bool isListening;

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

        private void OnEnable()
        {
            BeginListen();
        }

        private void OnDisable()
        {
            EndListen();
            ClearVisual();
        }

        public void Bind(Animator humanoidAnimator)
        {
            characterAnimator = humanoidAnimator;
            if (characterAnimator == null)
            {
                return;
            }

            EnsureSocketHierarchy();
            gunRecoil?.SetWeapon(projectileWeapon);
            gunRecoil?.SetRecoilRoot(recoilRoot);
            BeginListen();

            if (weaponController != null && weaponController.IsReady && weaponController.CurrentGun != null)
            {
                EquipVisual(weaponController.CurrentGun, weaponController.CurrentIndex);
            }
        }

        private void BindLocalDependencies()
        {
            if (weaponController == null)
            {
                weaponController = GetComponent<WeaponController>();
            }

            if (projectileWeapon == null)
            {
                projectileWeapon = GetComponent<ProjectileWeapon>();
            }

            if (gunRecoil == null)
            {
                gunRecoil = GetComponent<GunRecoil>();
            }
        }

        private void BeginListen()
        {
            if (isListening || weaponController == null)
            {
                return;
            }

            weaponController.WeaponChanged += EquipVisual;
            isListening = true;
        }

        private void EndListen()
        {
            if (!isListening || weaponController == null)
            {
                return;
            }

            weaponController.WeaponChanged -= EquipVisual;
            isListening = false;
        }

        private void EnsureSocketHierarchy()
        {
            Transform hand = characterAnimator.GetBoneTransform(handBone);
            if (hand == null)
            {
                return;
            }

            weaponSocket = hand.Find(WEAPON_SOCKET_NAME);
            if (weaponSocket == null)
            {
                GameObject socketObject = new GameObject(WEAPON_SOCKET_NAME);
                weaponSocket = socketObject.transform;
                weaponSocket.SetParent(hand, false);
                weaponSocket.localPosition = Vector3.zero;
                weaponSocket.localRotation = Quaternion.identity;
                weaponSocket.localScale = Vector3.one;
            }

            recoilRoot = weaponSocket.Find(RECOIL_ROOT_NAME);
            if (recoilRoot == null)
            {
                GameObject recoilObject = new GameObject(RECOIL_ROOT_NAME);
                recoilRoot = recoilObject.transform;
                recoilRoot.SetParent(weaponSocket, false);
                recoilRoot.localPosition = Vector3.zero;
                recoilRoot.localRotation = Quaternion.identity;
                recoilRoot.localScale = Vector3.one;
            }
        }

        private void EquipVisual(GunData gunData, int _)
        {
            if (gunData == null || recoilRoot == null)
            {
                return;
            }

            ClearVisual();

            string address = gunData.VisualPrefabAddress;
            if (string.IsNullOrWhiteSpace(address))
            {
                return;
            }

            int requestId = ++equipRequestId;
            try
            {
                visualHandle = Addressables.InstantiateAsync(address, recoilRoot);
                visualHandle.Completed += handle => OnVisualInstantiated(handle, gunData, requestId);
            }
            catch (InvalidKeyException)
            {
            }
        }

        private void OnVisualInstantiated(AsyncOperationHandle<GameObject> handle, GunData gunData, int requestId)
        {
            if (requestId != equipRequestId)
            {
                return;
            }

            if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
            {
                return;
            }

            currentVisual = handle.Result;
            currentVisual.name = gunData.DisplayName;
            currentVisual.transform.localPosition = gunData.GripLocalPosition;
            currentVisual.transform.localRotation = Quaternion.Euler(gunData.GripLocalEuler);
            currentVisual.transform.localScale = Vector3.one * gunData.VisualLocalScale;

            currentFirePoint = EnsureFirePoint(currentVisual.transform, gunData.FirePointLocalPosition);
            projectileWeapon?.SetFirePoint(currentFirePoint);
            gunRecoil?.SetRecoilRoot(recoilRoot);
            gunRecoil?.SetWeapon(projectileWeapon);
        }

        private static Transform EnsureFirePoint(Transform gunRoot, Vector3 localPosition)
        {
            Transform firePoint = gunRoot.Find(FIRE_POINT_NAME);
            if (firePoint == null)
            {
                GameObject firePointObject = new GameObject(FIRE_POINT_NAME);
                firePoint = firePointObject.transform;
                firePoint.SetParent(gunRoot, false);
            }

            firePoint.localPosition = localPosition;
            firePoint.localRotation = Quaternion.identity;
            firePoint.localScale = Vector3.one;
            return firePoint;
        }

        private void ClearVisual()
        {
            equipRequestId++;
            currentFirePoint = null;
            currentVisual = null;

            if (!visualHandle.IsValid())
            {
                return;
            }

            Addressables.ReleaseInstance(visualHandle);
            visualHandle = default;
        }
    }
}
