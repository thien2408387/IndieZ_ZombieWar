using System;

namespace ZombieWar.Pooling
{
    public interface IPoolReleaseListener
    {
        event Action ReleaseRequested;
        float ReleaseDelay { get; }
    }
}
