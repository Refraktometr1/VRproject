using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;
using Object = UnityEngine.Object;
using Touch = UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile.OculusTouchController;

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
        public void P1_RetryIgnoresLateCallbacksAndKeepsOneSubscription()
        {
            var loader = new Loader();
            var registry = new PracticeSessionRegistry();
            using var machine = Machine(loader, registry);
            machine.StartGame();
            LogAssert.Expect(LogType.Error, "[Taiko] missing scene");
            loader.Fail("missing scene");
            var lateReady = loader.Ready;
            var lateFailure = loader.Fail;
            var session = new Session();
            registry.Register(session);
            lateReady();
            Assert.AreEqual("missing scene", machine.LoadError);
            machine.RetryLoad();
            machine.RetryLoad();
            Assert.AreEqual(2, loader.Loads);
            Assert.IsNull(machine.LoadError);
            lateReady();
            lateFailure("obsolete failure");
            Assert.IsInstanceOf<BootState>(machine.Current);
            loader.Ready();
            Assert.IsInstanceOf<CalibrationState>(machine.Current);
            Assert.AreEqual(1, session.Listeners);
            Assert.AreEqual(1, session.Modes.Count);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator RetryScreenWorksWithoutTheRiverScene()
        {
            var loader = new Loader();
            var registry = new PracticeSessionRegistry();
            using var machine = Machine(loader, registry);
            var root = new GameObject("Retry test");
            bool register = !InputSystem.ListLayouts().Contains(nameof(Touch));
            if (register) InputSystem.RegisterLayout<Touch>();
            var controller = InputSystem.AddDevice<Touch>();
            InputSystem.SetDeviceUsage(controller, CommonUsages.RightHand);
            Keyboard keyboard = null;
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                // Batch runs have no focused Game view to receive keyboard events.
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                var container = new DiContainer();
                container.BindInstance(machine);
                container.Inject(root.AddComponent<Bootstrapper>());
                yield return null;
                LogAssert.Expect(LogType.Error, "[Taiko] load failed");
                loader.Fail("load failed");
                yield return null;
                Assert.IsNotNull(root.GetComponentInChildren<Camera>());
                StringAssert.Contains("Press A to retry", root.GetComponentInChildren<TextMesh>().text);
                using (StateEvent.From(controller, out var state))
                {
                    controller.primaryButton.WriteValueIntoEvent(1f, state);
                    InputSystem.QueueEvent(state);
                }
                yield return null;
                Assert.IsTrue(controller.primaryButton.isPressed);
                yield return null;
                Assert.AreEqual(2, loader.Loads);
                Assert.IsNull(root.GetComponentInChildren<Camera>());
                InputSystem.ResetDevice(controller);
                LogAssert.Expect(LogType.Error, "[Taiko] still unavailable");
                loader.Fail("still unavailable");
                yield return null;
                Assert.IsNotNull(root.GetComponentInChildren<Camera>());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
                Assert.IsTrue(keyboard.enterKey.isPressed, "The simulated keyboard must receive input in batch mode.");
                yield return null;
                Assert.AreEqual(3, loader.Loads);
                Assert.IsNull(root.GetComponentInChildren<Camera>());
                loader.Ready();
                registry.Register(new Session());
                Assert.IsInstanceOf<CalibrationState>(machine.Current);
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(controller);
                if (register) InputSystem.RemoveLayout(nameof(Touch));
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
                Object.Destroy(root);
            }
        }
#endif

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
                var idle = Pose(0, .1f);
                bool Step(Grip grip) => kit.Step(time += .01, hand == Hand.Left ? grip : idle,
                    hand == Hand.Right ? grip : idle, 0, .32f);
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

        [Test]
        public void StartingGuideMidSwingRequiresAFreshFirstStrike()
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.SetLayout(Layout);
            kit.Switch(Mode.Free);
            int hits = 0;
            kit.Hit += _ => hits++;
            var high = Pose(Layout.Head(Drum.Left).x, .1f);
            var low = Pose(Layout.Head(Drum.Left).x, -.1f);
            var idle = Pose(0, .1f);
            kit.Step(.01, high, idle, 0, .32f);
            // The X command changes mode before the crossing frame is sampled.
            kit.Switch(Mode.Guided);
            kit.Step(.02, low, idle, 0, .32f);
            kit.Step(.03, low, idle, 0, .32f);
            Assert.AreEqual(0, kit.Guide.Progress);
            Assert.AreEqual(0, hits);
            kit.Step(.04, high, idle, 0, .32f);
            kit.Step(.05, low, idle, 0, .32f);
            Assert.AreEqual(1, kit.Guide.Progress);
            Assert.AreEqual(1, hits);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void P5_GuideRequiresBothHandsAndANewStrokeAfterRecovery(bool loseRight)
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.SetLayout(Layout);
            kit.Switch(Mode.Guided);
            int hits = 0;
            kit.Hit += _ => hits++;
            double time = 0;
            var high = Pose(-.365f, .1f);
            var low = Pose(-.365f, -.1f);
            var idle = Pose(0, .1f);
            void Step(Grip a, Grip b) => kit.Step(time += .01, a, b, 0, .32f);
            Step(high, idle);
            Step(loseRight ? low : default, loseRight ? default : idle);
            Step(low, idle);
            Assert.AreEqual(0, hits);
            Assert.AreEqual(0, kit.Guide.Progress);
            Step(high, idle);
            Step(low, idle);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1, kit.Guide.Progress);
            Step(Pose(0, .1f), default);
            Step(Pose(0, -.1f), default);
            Assert.AreEqual(1, kit.Guide.Progress);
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
            var view = Object.FindAnyObjectByType<RiverView>();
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
            foreach (var source in view.sounds)
            {
                Assert.NotNull(source.clip);
                Assert.IsTrue(source.clip.preloadAudioData, source.clip.name);
                Assert.AreEqual(AudioDataLoadState.Loaded, source.clip.loadState, source.clip.name);
            }
            var installer = Object.FindAnyObjectByType<SakuraRiverInstaller>();
            var kit = installer.GetComponent<SceneContext>().Container.Resolve<PracticeKit>();
            kit.SetLayout(Layout);
            view.Place(Layout);
            kit.Step(1, Pose(-.06f, .1f), Pose(.06f, .1f), 0, .32f);
            kit.Step(1.01, Pose(-.06f, -.1f), Pose(.06f, -.1f), 0, .32f);
            Assert.IsTrue(view.impacts[1].gameObject.activeSelf);
            Assert.IsFalse(view.impacts[0].gameObject.activeSelf);
            Assert.IsFalse(view.impacts[2].gameObject.activeSelf);
            var impactMesh = view.impacts[1].GetComponent<MeshFilter>().sharedMesh;
            var rings = view.drums[1].GetComponentsInChildren<MeshFilter>()
                .Where(filter => filter.sharedMesh == impactMesh).Select(filter => filter.transform).ToArray();
            Assert.AreEqual(2, rings.Length);
            CollectionAssert.AreEquivalent(new[] { -.06f, .06f }, rings.Select(ring => ring.localPosition.x));
            yield return new WaitForSecondsRealtime(.2f);
            yield return null;
            Assert.IsTrue(rings.All(ring => !ring.gameObject.activeSelf));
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
