using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using ZombieWar.Player;
using ZombieWar.Weapon;

namespace ZombieWar.UI
{
    /// <summary>
    /// Cycles guns with a cooldown and circular fill overlay on the Switch-Gun button.
    /// </summary>
    public sealed class WeaponSwitchButton : MonoBehaviour
    {
        [SerializeField] private Button switchButton;
        [SerializeField] private Image cooldownFill;

        [SerializeField] private WeaponController weaponController;
        [SerializeField] private PlayerCombat playerCombat;

        [SerializeField] private float cooldownSeconds = 2.5f;

        private Tween swapTween;
        private float nextReadyTime;
        private bool isCoolingDown;

        public bool IsReady => Time.time >= nextReadyTime;
        public float CooldownNormalized
        {
            get
            {
                if (cooldownSeconds <= 0f)
                {
                    return 0f;
                }

                float remaining = nextReadyTime - Time.time;
                return Mathf.Clamp01(remaining / cooldownSeconds);
            }
        }

        private void Awake()
        {
            BindLocalDependencies();
            ApplyFillVisual(0f);
            SetButtonInteractable(true);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            BindLocalDependencies();
            cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
            ConfigureCooldownFillImage();
        }
#endif

        private void OnEnable()
        {
            if (switchButton != null)
            {
                switchButton.onClick.AddListener(OnSwitchClicked);
            }
        }

        private void OnDisable()
        {
            swapTween?.Kill(true);
            if (switchButton != null)
            {
                switchButton.onClick.RemoveListener(OnSwitchClicked);
            }
        }

        private void Update()
        {
            if (!isCoolingDown)
            {
                return;
            }

            float fill = CooldownNormalized;
            ApplyFillVisual(fill);

            if (fill <= 0f)
            {
                isCoolingDown = false;
                SetButtonInteractable(true);
            }
        }

        public void SwitchWeapon()
        {
            OnSwitchClicked();
        }

        private void BindLocalDependencies()
        {
            if (switchButton == null)
            {
                switchButton = GetComponent<Button>();
            }

            if (cooldownFill == null)
            {
                Transform fillTransform = transform.Find("CooldownFill");
                if (fillTransform != null)
                {
                    cooldownFill = fillTransform.GetComponent<Image>();
                }
            }

            ConfigureCooldownFillImage();
        }

        private void ConfigureCooldownFillImage()
        {
            if (cooldownFill == null)
            {
                return;
            }

            cooldownFill.raycastTarget = false;
            cooldownFill.type = Image.Type.Filled;
            cooldownFill.fillMethod = Image.FillMethod.Radial360;
            cooldownFill.fillOrigin = (int)Image.Origin360.Top;
            cooldownFill.fillClockwise = true;
        }

        private void OnSwitchClicked()
        {
            if (!IsReady)
            {
                return;
            }

            bool switched = false;
            int previousIndex = weaponController != null ? weaponController.CurrentIndex : -1;

            if (weaponController != null)
            {
                if (!weaponController.IsReady || !weaponController.IsSwitchReady)
                {
                    return;
                }

                weaponController.SwitchNext();
                switched = weaponController.CurrentIndex != previousIndex;
            }
            else if (playerCombat != null)
            {
                playerCombat.SwitchWeapon();
                switched = true;
            }

            if (!switched)
            {
                return;
            }

            BeginCooldown();
            if (switchButton != null)
            {
                swapTween?.Kill(true);
                swapTween = switchButton.transform.DOPunchScale(Vector3.one * 0.09f, 0.25f, 2, 0.2f);
            }
        }

        private void BeginCooldown()
        {
            float duration = Mathf.Max(0f, cooldownSeconds);
            nextReadyTime = Time.time + duration;
            isCoolingDown = duration > 0f;
            ApplyFillVisual(isCoolingDown ? 1f : 0f);
            SetButtonInteractable(!isCoolingDown);
        }

        private void ApplyFillVisual(float amount)
        {
            if (cooldownFill == null)
            {
                return;
            }

            cooldownFill.fillAmount = Mathf.Clamp01(amount);
            cooldownFill.enabled = amount > 0.001f;
        }

        private void SetButtonInteractable(bool interactable)
        {
            if (switchButton != null)
            {
                switchButton.interactable = interactable;
            }
        }
    }
}
