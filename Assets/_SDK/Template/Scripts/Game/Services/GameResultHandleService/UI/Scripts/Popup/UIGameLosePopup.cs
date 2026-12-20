using System;
using ZombieWar.SDK.Data;
using ZombieWar.SDK.Level;
using ZombieWar.SDK.UI;
using ZombieWar.SDK.UI.Template;
using ZombieWar.SDK.Template;
using TMPro;
using UnityEngine;

namespace ZombieWar.SDK
{
    public class UIGameLosePopup : UIBasePopup
    {
        [SerializeField] private TextMeshProUGUI levelTxt;
        [SerializeField] private UIBaseButton retryBtn;

        private LosePopupData _data;
        public Action OnRetry;

        private void OnEnable()
        {
            retryBtn?.onClick?.AddListener(OnClickRetry);
        }

        private void OnDisable()
        {
            retryBtn?.onClick?.RemoveListener(OnClickRetry);
        }

        public void SetData(LosePopupData data)
        {
            _data = data;
            levelTxt.text = $"Level {data.level}";
        }

        protected override void HideCompleted()
        {
            base.HideCompleted();
            OnRetry?.Invoke();
            OnRetry = null;
        }

        private void OnClickRetry()
        {
            UIPopupController.Instance.HidePopup<UIGameLosePopup>();
        }
    }
}
