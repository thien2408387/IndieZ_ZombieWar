using TMPro;
using UnityEngine;
using ZombieWar.SDK.Data;
using ZombieWar.SDK.Template;

namespace ZombieWar.SDK.UI.Template
{
    public class UIPopupGetLives : UIBasePopup
    {
        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI livesText;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI priceText;

        [SerializeField] private UIBaseButton refillBtn;

        private void OnEnable()
        {
            refillBtn.onClick.AddListener(OnClickRefill);
        }

        private void OnDisable()
        {
            refillBtn?.onClick?.RemoveListener(OnClickRefill);
        }

        public override void Show()
        {
            base.Show();
            RefreshUI();
        }

        private void Update()
        {
            if (isActiveAndEnabled) RefreshUI();
        }

        private void RefreshUI()
        {
            var user = UserProfileController.Instance;

            // Lives
            int lives = user.userData.life.liveAmount;
            livesText.text = lives >= LifeData.MAX_LIVES ? $"{LifeData.MAX_LIVES}" : $"{lives}";

            // Timer
            if (user.HasLiveInfinity)
            {
                timerText.text = "∞";
            }
            else if (lives < LifeData.MAX_LIVES)
            {
                int remain = user.NextRefillRemainSeconds;
                timerText.text = GameUtils.ConvertRemainTimeMMSS(remain);
            }
            else
            {
                timerText.text = "FULL";
            }

            // Price refill
            priceText.text = ConfigController.Instance.GameConfig.refillLifePrice.ToString();
        }

        private void OnClickRefill()
        {
            var user = UserProfileController.Instance;
            if (user.UseCoin(ConfigController.Instance.GameConfig.refillLifePrice))
            {
                user.RefillLives();
                RefreshUI();
            }
            else
            {
                AudioController.Instance.PlaySound(SoundName.UI_Invalid);
            }
        }
    }
}
