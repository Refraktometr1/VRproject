using System;
using UnityEngine;
using Zenject;

namespace TaikoRush
{
    public interface IGameState
    {
        void Enter(Action<IGameState> transition);
        void Exit();
    }

    public sealed class GlobalStateMachine : IDisposable
    {
        readonly IPracticeSessionRegistry registry;
        readonly BootState boot;
        public IGameState Current { get; private set; }
        public string LoadError => Current == boot ? boot.Error : null;
        bool started;

        [Inject]
        public GlobalStateMachine(IPracticeSessionRegistry registry, BootState.Factory bootFactory,
            CalibrationState.Factory calibrationFactory, PracticeState.Factory practiceFactory)
            : this(registry, bootFactory.Create(), calibrationFactory.Create(), practiceFactory.Create()) { }

        public GlobalStateMachine(IPracticeSessionRegistry registry, BootState boot,
            CalibrationState calibration, PracticeState practice)
        {
            this.registry = registry;
            this.boot = boot;
            boot.Next = calibration;
            calibration.Next = practice;
            practice.Next = calibration;
        }

        public void StartGame()
        {
            if (started)
            {
                Debug.LogError("[Taiko] Duplicate start ignored.");
                return;
            }
            started = true;
            registry.Changed += CheckSession;
            Transition(boot);
        }

        void CheckSession()
        {
            if (registry.Current == null && Current != boot) Dispose();
        }

        public void RetryLoad()
        {
            if (LoadError != null) boot.Retry();
        }

        void Transition(IGameState target)
        {
            if (Current == target) return;
            Current?.Exit();
            Current = target;
            Debug.Log("[Taiko] Enter " + target.GetType().Name);
            target.Enter(Transition);
        }

        public void Dispose()
        {
            registry.Changed -= CheckSession;
            Current?.Exit();
            Current = null;
        }
    }

    public sealed class BootState : IGameState
    {
        public sealed class Factory : PlaceholderFactory<BootState> { }
        readonly ISceneLoader loader;
        readonly IPracticeSessionRegistry registry;
        internal CalibrationState Next;
        Action<IGameState> transition;
        bool loaded;
        int attempt;
        public string Error { get; private set; }

        public BootState(ISceneLoader loader, IPracticeSessionRegistry registry)
        {
            this.loader = loader;
            this.registry = registry;
        }

        public void Enter(Action<IGameState> change)
        {
            transition = change;
            registry.Changed += CheckReady;
            BeginLoad();
        }

        internal void Retry()
        {
            if (transition != null && Error != null) BeginLoad();
        }

        void BeginLoad()
        {
            Error = null;
            loaded = false;
            int current = ++attempt;
            loader.Load(() =>
            {
                if (current != attempt || Error != null) return;
                loaded = true;
                CheckReady();
            }, error =>
            {
                if (current != attempt || Error != null || loaded) return;
                Error = error ?? "Could not load Sakura River.";
                Debug.LogError("[Taiko] " + Error);
            });
        }

        void CheckReady()
        {
            if (loaded && registry.Current != null) transition?.Invoke(Next);
        }

        public void Exit()
        {
            ++attempt;
            registry.Changed -= CheckReady;
            transition = null;
        }
    }

    public abstract class SessionState : IGameState
    {
        readonly IPracticeSessionRegistry registry;
        protected IPracticeSession Session { get; private set; }
        protected Action<IGameState> Change { get; private set; }
        internal IGameState Next;
        protected abstract Mode InitialMode { get; }

        protected SessionState(IPracticeSessionRegistry registry) => this.registry = registry;

        public void Enter(Action<IGameState> change)
        {
            Change = change;
            Session = registry.Current;
            Session.Requested += Handle;
            Session.SetMode(InitialMode);
        }

        public void Exit()
        {
            Session.Requested -= Handle;
            Session = null;
            Change = null;
        }

        protected abstract void Handle(Command command);
    }

    public sealed class CalibrationState : SessionState
    {
        public sealed class Factory : PlaceholderFactory<CalibrationState> { }
        public CalibrationState(IPracticeSessionRegistry registry) : base(registry) { }
        protected override Mode InitialMode => Mode.Calibration;
        protected override void Handle(Command command)
        {
            if (command == Command.Confirm) Change(Next);
        }
    }

    public sealed class PracticeState : SessionState
    {
        public sealed class Factory : PlaceholderFactory<PracticeState> { }
        public PracticeState(IPracticeSessionRegistry registry) : base(registry) { }
        protected override Mode InitialMode => Mode.Free;
        protected override void Handle(Command command)
        {
            switch (command)
            {
                case Command.Recalibrate: Change(Next); break;
                case Command.StartCheck: Session.SetMode(Mode.Guided); break;
                case Command.Cancel: Session.SetMode(Mode.Free); break;
            }
        }
    }
}
