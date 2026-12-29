#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;

namespace TaikoRush.Tests
{
    public sealed class KeyboardPlayTests
    {
        Keyboard keyboard;
        Scene original;
        float volume;
        InputSettings.EditorInputBehaviorInPlayMode inputBehavior;
        InputSettings.BackgroundBehavior background;

        IEnumerator Tap(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
            yield return null; // A held key should not create more than one attack.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator KeyboardPlaysThroughBootstrapWithoutTrackedDevices()
        {
            original = SceneManager.GetActiveScene();
            // Batch test runs have no focused Game view to receive keyboard events.
            inputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            volume = AudioListener.volume;
            AudioListener.volume = 0;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            UnityEditor.SessionState.SetString("TaikoRush.PreviousStartScene", "");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Bootstrap.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            var registry = ProjectContext.Instance.Container.Resolve<IPracticeSessionRegistry>();
            var timeout = Time.realtimeSinceStartup + 8;
            var machine = ProjectContext.Instance.Container.Resolve<GlobalStateMachine>();
            while (!(machine.Current is PracticeState) && Time.realtimeSinceStartup < timeout)
                yield return null;
            var view = Object.FindAnyObjectByType<RiverView>();
            Assert.IsTrue(view.KeyboardMode);
            Assert.That(view.detail.text, Does.Contain("Enter"));
            Assert.AreEqual(1.65f, Camera.main.transform.position.y, .01f);
            Assert.Greater(Camera.main.WorldToViewportPoint(view.drums[1].position).y, .05f);
            var kit = Object.FindAnyObjectByType<SakuraRiverInstaller>().GetComponent<SceneContext>()
                .Container.Resolve<PracticeKit>();
            var session = (PracticeSession)registry.Current;
            var hits = new List<Drum>();
            kit.Hit += hit => hits.Add(hit.Drum);
            yield return Tap(Key.A);
            yield return Tap(Key.S);
            yield return Tap(Key.D);
            CollectionAssert.AreEqual(new[] { Drum.Left, Drum.Center, Drum.Right }, hits);
            hits.Clear();
            yield return Tap(Key.A, Key.D);
            CollectionAssert.AreEquivalent(new[] { Drum.Left, Drum.Right }, hits);
            yield return Tap(Key.Tab);
            yield return Tap(Key.Enter);
            var ride = session.CurrentRide;
            Assert.AreEqual(RideType.ForkTest, ride.Type);
            ride.Tick(ride.Duration);
            yield return null;
            yield return null;
            Assert.That(view.detail.text, Does.Contain("Replay"));
            yield return Tap(Key.Enter);
            Assert.AreNotSame(ride, session.CurrentRide);
            Assert.AreEqual(0, session.CurrentRide.Results);
            Assert.AreEqual(Route.Undecided, session.CurrentRide.Course);
            yield return Tap(Key.Escape);
            Assert.IsNull(session.CurrentRide);
            Assert.AreEqual(Mode.Free, kit.Mode);
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            UnityEditor.SessionState.EraseString("TaikoRush.PreviousStartScene");
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = inputBehavior;
            InputSystem.settings.backgroundBehavior = background;
            AudioListener.volume = volume;
            SceneManager.SetActiveScene(original);
            if (SceneManager.GetSceneByName(SceneLoader.River).isLoaded)
                yield return SceneManager.UnloadSceneAsync(SceneLoader.River);
            if (SceneManager.GetSceneByName("Bootstrap").isLoaded)
                yield return SceneManager.UnloadSceneAsync("Bootstrap");
            if (ProjectContext.HasInstance) Object.Destroy(ProjectContext.Instance.gameObject);
            yield return null;
        }
    }
}
#endif
