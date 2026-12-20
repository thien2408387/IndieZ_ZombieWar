using System;
using ZombieWar.SDK.Level;

namespace ZombieWar.SDK.Gameplay
{
    public interface ILevelRuntime
    {
        event Action LevelLoaded;

        void LoadCurrentLevel();
        void ReloadCurrentLevel();
        void SetCurrentLevel(int levelIndex);
        int GetCurrentLevelIndexPublic();
        LevelDifficultyType GetCurrentLevelDifficultyType();
    }
}
