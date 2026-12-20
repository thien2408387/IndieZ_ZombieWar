namespace ZombieWar.Pooling
{
    public interface IAddressablePool
    {
        void Release(PooledInstance instance);
    }
}
