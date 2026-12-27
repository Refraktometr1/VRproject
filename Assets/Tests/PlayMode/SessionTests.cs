using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;
using Object = UnityEngine.Object;

namespace TaikoRush.Tests
{
    public sealed class SessionTests
    {
        sealed class Loader : ISceneLoader
        {
            public int Loads;
            public Action Ready;
            public Action<string> Fail;
            public void Load(Action ready, Action<string> failed)
            {
                Loads++;
                Ready = ready;
                Fail = failed;
            }
        }

        sealed class Session : IPracticeSession
        {
            public event Action<Command> Requested;
            public int Listeners => Requested?.GetInvocationList().Length ?? 0;
            public readonly List<Mode> Modes = new List<Mode>();
            public void SetMode(Mode mode) => Modes.Add(mode);
            public void Send(Command command) => Requested?.Invoke(command);
        }

        static GlobalStateMachine Machine(Loader loader, PracticeSessionRegistry registry) =>
            new GlobalStateMachine(registry, new BootState(loader, registry),
                new CalibrationState(registry), new PracticeState(registry));

        [TestCase(true)]
        [TestCase(false)]
        public void P1_StartupWaitsForBothSignalsAndStartsOnlyOnce(bool registrationFirst)
        {
            var loader = new Loader();
            var registry = new PracticeSessionRegistry();
            var session = new Session();
            using var machine = Machine(loader, registry);
            machine.StartGame();
            if (registrationFirst) registry.Register(session);
            else loader.Ready();
            Assert.IsInstanceOf<BootState>(machine.Current);
            if (registrationFirst) loader.Ready();
            else registry.Register(session);
            Assert.IsInstanceOf<CalibrationState>(machine.Current);
            loader.Ready();
            LogAssert.Expect(LogType.Error, "[Taiko] Duplicate start ignored.");
            machine.StartGame();
            Assert.AreEqual(1, loader.Loads);
            Assert.AreEqual(1, session.Modes.Count);
            Assert.Throws<InvalidOperationException>(() => registry.Register(new Session()));
        }

        [Test]
        public void P1_LoadFailureDoesNotEnterPracticeOnALateCallback()
        {
            var loader = new Loader();
            var registry = new PracticeSessionRegistry();
            using var machine = Machine(loader, registry);
            machine.StartGame();
            LogAssert.Expect(LogType.Error, "[Taiko] missing scene");
            loader.Fail("missing scene");
            registry.Register(new Session());
            loader.Ready();
            Assert.IsInstanceOf<BootState>(machine.Current);
        }

        [Test]
        public void P2_ReentryHasOneCommandListenerAndUnloadDetachesIt()
        {
            var loader = new Loader();
            var registry = new PracticeSessionRegistry();
            var session = new Session();
            using var machine = Machine(loader, registry);
            machine.StartGame();
            registry.Register(session);
            loader.Ready();
            for (int i = 0; i < 3; i++)
            {
                session.Send(Command.Confirm);
                session.Send(Command.StartCheck);
                session.Send(Command.Cancel);
                Assert.IsInstanceOf<PracticeState>(machine.Current);
                session.Send(Command.Recalibrate);
                Assert.IsInstanceOf<CalibrationState>(machine.Current);
                Assert.AreEqual(1, session.Listeners);
            }
            Assert.AreEqual(1, loader.Loads);
            Assert.AreEqual(13, session.Modes.Count);
            registry.Release(session);
            Assert.AreEqual(0, session.Listeners);
            Assert.IsNull(machine.Current);
        }

        static DrumLayout Layout => new DrumLayout(Vector3.zero, Quaternion.identity, .365f, .145f);
        static Grip Pose(float x, float y) => new Grip(new Vector3(x, y, -.32f), Quaternion.identity);

        [Test]
        public void P3_TrackingGapsAndLayoutChangesCannotCreateHits()
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.Switch(Mode.Calibration);
            kit.SetLayout(Layout);
            int count = 0;
            kit.Hit += _ => count++;
            double time = 0;
            void Step(Grip grip) => kit.Step(time += .01, default, grip, 0, .32f);
            var high = Pose(0, .1f);
            var low = Pose(0, -.1f);
            Step(high);
            Step(low);
            kit.Switch(Mode.Free);
            Step(low);
            Step(high);
            kit.Invalidate();
            Step(low);
            Step(high);
            kit.SetLayout(Layout);
            Step(low);
            Step(high);
            Step(default);
            Step(low);
            Assert.AreEqual(1, count);
            Step(high);
            Step(low);
            Assert.AreEqual(2, count);
        }

        [Test]
        public void P4_MarginAndGuideReturnToFreePractice()
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.SetLayout(Layout);
            var hits = new List<DrumHit>();
            kit.Hit += hits.Add;
            double time = 0;
            bool Swing(Hand hand, float x)
            {
                bool Step(Grip grip) => kit.Step(time += .01, hand == Hand.Left ? grip : default,
                    hand == Hand.Right ? grip : default, 0, .32f);
                Step(Pose(x, .1f));
                return Step(Pose(x, -.1f));
            }

            kit.Switch(Mode.Free);
            Swing(Hand.Left, -.52f);
            Assert.AreEqual(1, hits.Count);
            kit.Switch(Mode.Guided);
            Swing(Hand.Left, -.52f);
            Assert.AreEqual(1, hits.Count);
            Swing(Hand.Right, -.365f);
            Assert.AreEqual(0, kit.Guide.Progress);
            for (int i = 0; i < 6; i++)
                Assert.AreEqual(i == 5, Swing(kit.Guide.ExpectedHand, Layout.Head(kit.Guide.ExpectedDrum).x));
            kit.Switch(Mode.Free);
            Swing(Hand.Left, -.52f);
            Assert.AreEqual(9, hits.Count);
            kit.Switch(Mode.Guided);
            Swing(Hand.Left, -.365f);
            Assert.AreEqual(1, kit.Guide.Progress);
            kit.Switch(Mode.Free);
            Assert.AreEqual(0, kit.Guide.Progress);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator ProductionScenesResolveAndDisposeOneRig()
        {
            var original = SceneManager.GetActiveScene();
            var load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Bootstrap.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return load;
            for (int i = 0; i < 180 && !SceneManager.GetSceneByName(SceneLoader.River).isLoaded; i++)
                yield return null;
            yield return null;
            yield return null;
            var scene = SceneManager.GetSceneByName(SceneLoader.River);
            Assert.True(scene.isLoaded);
            var container = ProjectContext.Instance.Container;
            var registry = container.Resolve<IPracticeSessionRegistry>();
            var machine = container.Resolve<GlobalStateMachine>();
            Assert.IsInstanceOf<CalibrationState>(machine.Current);
            Assert.NotNull(registry.Current);
            var view = Object.FindFirstObjectByType<RiverView>();
            Assert.NotNull(view);
            var context = SceneManager.GetActiveScene();
            Assert.AreEqual(scene, context);
            int cameras = 0, listeners = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                cameras += root.GetComponentsInChildren<Camera>().Length;
                listeners += root.GetComponentsInChildren<AudioListener>().Length;
            }
            Assert.AreEqual(1, cameras);
            Assert.AreEqual(1, listeners);
            foreach (var source in view.sounds) Assert.NotNull(source.clip);
            var installer = Object.FindFirstObjectByType<SakuraRiverInstaller>();
            var kit = installer.GetComponent<SceneContext>().Container.Resolve<PracticeKit>();
            kit.SetLayout(Layout);
            view.Place(Layout);
            kit.Step(1, default, Pose(0, .1f), 0, .32f);
            kit.Step(1.01, default, Pose(0, -.1f), 0, .32f);
            Assert.IsTrue(view.impacts[1].gameObject.activeSelf);
            Assert.IsFalse(view.impacts[0].gameObject.activeSelf);
            Assert.IsFalse(view.impacts[2].gameObject.activeSelf);
            SceneManager.SetActiveScene(original);
            yield return SceneManager.UnloadSceneAsync(scene);
            Assert.IsNull(registry.Current);
            yield return SceneManager.UnloadSceneAsync("Bootstrap");
            Object.Destroy(ProjectContext.Instance.gameObject);
            yield return null;
        }
#endif
    }
}
