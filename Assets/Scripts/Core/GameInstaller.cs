using Zenject;

namespace TaikoRush
{
    public sealed class GameInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<ISceneLoader>().To<SceneLoader>().AsSingle();
            Container.Bind<IPracticeSessionRegistry>().To<PracticeSessionRegistry>().AsSingle();
            Container.BindFactory<BootState, BootState.Factory>();
            Container.BindFactory<CalibrationState, CalibrationState.Factory>();
            Container.BindFactory<PracticeState, PracticeState.Factory>();
            Container.BindInterfacesAndSelfTo<GlobalStateMachine>().AsSingle();
        }
    }
}
