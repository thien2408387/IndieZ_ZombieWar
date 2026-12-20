#if IAP
using UnityEngine;
using ZombieWar.SDK.UI;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using ZombieWar.SDK.IAP;
using ZombieWar.SDK.Data;

public class UIIAPShopDialog : UIBaseDialog
{
    public IAPShopUI ShopUI;

    public override void Show()
    {
        UIDialogManager.Instance.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        base.Show();

    }

    protected override void HideCompleted()
    {
        base.HideCompleted();
        UIDialogManager.Instance.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        if (!UIDialogManager.Instance.IsActiveDialog<UILoseDialog>() 
        && !UIDialogManager.Instance.IsActiveDialog<UIWinDialog>()
        && !UIDialogManager.Instance.IsActiveDialog<UIReviveDialog>())
        {
            ResourceManager.Instance.HideUIResource();
            LevelManager.Instance.PauseTime(false);

        }
    }
}
#endif