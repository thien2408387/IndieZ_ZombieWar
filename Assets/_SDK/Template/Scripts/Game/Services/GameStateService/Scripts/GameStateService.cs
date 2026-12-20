using System;
using UnityEngine;

namespace ZombieWar.SDK.Gameplay
{
    public enum GameState
    {
        Pause,
        Playing,
        Win,
        Lose
    }

    public sealed class GameStateService : GameplayServiceBehaviour
    {
        public event Action<GameState, GameState> OnChangeState; // (prev, next)

        public GameState State { get; private set; } = GameState.Playing;
        public FailType CurrentFailType { get; private set; } = FailType.TimeUp;

        public override void OnStart()
        {
            SetState(GameState.Pause);
        }

        public override void OnStop()
        {
            OnChangeState = null;
        }

        public bool Is(GameState s) => State == s;

        public bool SetState(GameState next)
        {
            if (State == next) return false;

            var prev = State;
            State = next;
            OnChangeState?.Invoke(prev, next);
            return true;
        }

        public bool Play() => SetState(GameState.Playing);

        public bool Pause()
        {
            if (State != GameState.Playing) return false;
            return SetState(GameState.Pause);
        }

        public bool Resume()
        {
            if (State != GameState.Pause) return false;
            return SetState(GameState.Playing);
        }

        public bool Win()
        {
            if (State != GameState.Playing && State != GameState.Pause) return false;
            return SetState(GameState.Win);
        }

        public bool Lose(FailType failType)
        {
            Debug.Log($"Lose {failType}");
            if (State != GameState.Playing && State != GameState.Pause) return false;

            CurrentFailType = failType;
            return SetState(GameState.Lose);
        }

        public void ResetToPlaying()
        {
            SetState(GameState.Playing);
        }
    }
}
