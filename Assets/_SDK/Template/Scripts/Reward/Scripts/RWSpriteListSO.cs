using ZombieWar.SDK.Template;
using UnityEngine;
using ZombieWar.SDK;
namespace ZombieWar.SDK.Template
{
    [CreateAssetMenu(fileName = "RewardSpriteListSO", menuName = "ZombieWar/Reward Sprite List SO")]
    public class RWSpriteListSO : ScriptableObject
    {
        public RewardSpriteSO[] rewardSpriteSOs;
    }
}

