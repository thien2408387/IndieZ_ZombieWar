using UnityEngine;
using ZombieWar.SDK.Data;

namespace ZombieWar.SDK.Gameplay
{
    public class DemoMagnetBoosterAction : MonoBehaviour, IBoosterInstantAction
    {
        public BoosterType Type => BoosterType.Booster1;

        public bool TryApply()
        {
            Debug.Log("[DemoMagnetBoosterAction] APPLY magnet booster (demo)");
            return true; // trả true để service consume booster/coin
        }
    }
}