using System;
using ZombieWar.SDK.Template;

namespace ZombieWar.SDK.Gameplay
{
    public interface IReviveAction
    {
        FailType FailType { get; }
        void Execute();
    }
}
