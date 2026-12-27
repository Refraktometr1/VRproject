using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace TaikoRush
{
    public sealed class SakuraRiverInstaller : MonoInstaller
    {
        public PracticeSettings settings;
        public InputActionAsset actions;
        public RiverView view;

        public override void InstallBindings()
        {
            Container.BindInstance(settings);
            Container.BindInstance(actions);
            Container.BindInstance(view);
            Container.BindInterfacesAndSelfTo<TouchInput>().AsSingle();
            Container.Bind<PracticeKit>().FromInstance(
                new PracticeKit(settings.releaseHeight, settings.practiceMargin, settings.singleDrum));
            Container.Bind<CalibrationService>().FromInstance(
                new CalibrationService(settings.stableSeconds, settings.stableMovement, view.ModelWidth, settings.singleDrum));
            Container.BindInterfacesTo<PracticeSession>().AsSingle();
        }
    }
}
