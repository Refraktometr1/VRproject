#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TaikoRush.Tests
{
    public sealed class PracticeControlsTests
    {
        sealed class Controls : IPracticeControls
        {
            public Vector2 LeftAdjustment { get; set; }
            public Vector2 RightAdjustment { get; set; }
            public bool Confirm { get; set; }
            public bool Back { get; set; }
            public bool Check { get; set; }
            public bool Reset { get; set; }
            public void Pulse(Hand hand, float strength, float seconds) { }
        }

        sealed class Poses : IStickPoseSource
        {
            public Grip Head { get; set; } = new Grip(Vector3.up * 1.6f, Quaternion.identity);
            public Grip Left = new Grip(new Vector3(-.2f, 1, .3f), Quaternion.identity);
            public Grip Right = new Grip(new Vector3(.2f, 1, .3f), Quaternion.identity);
            public Grip Read(Hand hand) => hand == Hand.Left ? Left : Right;
        }

        static RiverView CreateView(GameObject root)
        {
            Transform Child(string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(root.transform, false);
                return child;
            }
            var view = root.AddComponent<RiverView>();
            view.sign = Child("Sign");
            view.heading = Child("Heading").gameObject.AddComponent<TextMesh>();
            view.detail = Child("Detail").gameObject.AddComponent<TextMesh>();
            view.sticks = new[] { Child("Left"), Child("Right") };
            view.row = Child("Row");
            view.drums = new Transform[3];
            view.targets = new Transform[3];
            view.impacts = new Transform[3];
            view.sounds = new AudioSource[3];
            var drum = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TaikoRush/Drum.prefab");
            for (int i = 0; i < view.drums.Length; ++i)
            {
                var instance = Object.Instantiate(drum, view.row).transform;
                view.drums[i] = instance;
                view.targets[i] = instance.Find("Reach target");
                view.impacts[i] = instance.Find("Impact");
                view.sounds[i] = instance.GetComponent<AudioSource>();
            }
            return view;
        }

        static RiverView CreateRideView(GameObject root)
        {
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            var view = CreateView(root);
            Transform Scenery(string name)
            {
                var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(root.transform, false);
                obj.GetComponent<MeshFilter>().sharedMesh =
                    AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Art/TaikoRush/{name}.asset");
                obj.GetComponent<MeshRenderer>().sharedMaterial =
                    AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/TaikoRush/Sakura Ink.mat");
                return obj.transform;
            }
            view.deck = Scenery("Cedar deck");
            view.water = Scenery("Sakura River");
            view.gate = Scenery("River gate");
            view.west = Scenery("West orchard");
            view.east = Scenery("East orchard");
            view.song = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/TaikoRush/PetalCurrent.wav");
            return view;
        }

        [Test]
        public void RetrySaveResubmitsTheCompletedSurveyUntilItSucceeds()
        {
            var root = new GameObject("Feedback controls");
            var settings = ScriptableObject.CreateInstance<PracticeSettings>();
            var view = CreateRideView(root);
            var controls = new Controls();
            var kit = new PracticeKit(settings.releaseHeight, settings.practiceMargin);
            var attempts = new System.Collections.Generic.List<string>();
            bool Save(Playtest response)
            {
                attempts.Add(JsonUtility.ToJson(response));
                return attempts.Count == 3;
            }
            using var session = new PracticeSession(new PracticeSessionRegistry(), kit, settings,
                controls, new Poses(), new CalibrationService(0, .04f, view.ModelWidth), view, Save);
            void Press(bool? answer)
            {
                controls.Check = answer == true;
                controls.Confirm = answer == false;
                controls.Reset = !answer.HasValue;
                session.Tick();
                controls.Check = controls.Confirm = controls.Reset = false;
            }
            try
            {
                session.Initialize();
                session.SetMode(Mode.Free);
                Press(false); // A starts the ride.
                session.CurrentRide.Tick(120);
                session.Tick();
                Press(true); // X opens feedback.
                foreach (bool? answer in new bool?[] { false, true, null, true, false, true })
                    Press(answer);
                Assert.AreEqual(1, attempts.Count);
                Assert.That(view.detail.text, Does.Contain("Retry save"));
                Press(true);
                Assert.AreEqual(2, attempts.Count);
                Assert.That(view.detail.text, Does.Contain("Retry save"));
                Press(false);
                Press(null);
                Assert.AreEqual(Mode.Finish, kit.Mode);
                Assert.AreEqual(2, attempts.Count);
                Press(true);
                Assert.That(view.detail.text, Does.Contain("Saved"));
                Press(true);
                Assert.AreEqual(3, attempts.Count);
                Assert.That(attempts, Is.All.EqualTo(attempts[0]));
                var saved = JsonUtility.FromJson<Playtest>(attempts[2]);
                Assert.AreEqual("Shrine", saved.intendedRoute);
                Assert.AreEqual("Garden", saved.routeTaken);
                Assert.AreEqual("Yes", saved.comfortable);
                Assert.AreEqual(120, saved.miss);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(settings);
            }
        }

        [UnityTest]
        public IEnumerator ReplayClearsTheCourseAndBeatEffectsButKeepsCalibration()
        {
            var root = new GameObject("Ride controls");
            var settings = ScriptableObject.CreateInstance<PracticeSettings>();
            var view = CreateRideView(root);
            var controls = new Controls();
            var kit = new PracticeKit(settings.releaseHeight, settings.practiceMargin);
            using var session = new PracticeSession(new PracticeSessionRegistry(), kit, settings,
                controls, new Poses(), new CalibrationService(0, .04f, view.ModelWidth), view);
            session.Requested += command =>
            {
                if (command == Command.Cancel) session.SetMode(Mode.Free);
            };
            try
            {
                session.Initialize();
                session.SetMode(Mode.Calibration);
                for (int frame = 0; frame < 30 && !kit.Placed; frame++)
                {
                    session.Tick();
                    yield return null;
                }
                Assert.True(kit.Placed);
                var layout = kit.Layout;
                session.SetMode(Mode.Free);
                controls.Confirm = true;
                session.Tick();
                controls.Confirm = false;
                Assert.AreEqual(Mode.Ride, kit.Mode);
                var previous = session.CurrentRide;
                Assert.AreEqual(RideType.Song, previous.Type);
                var course = root.transform.Find("River course");
                var start = course.position;
                previous.Tick(55.5);
                session.Tick();
                Assert.AreEqual(55.5, previous.Elapsed);
                Assert.AreEqual(56, previous.Notes[previous.Results].Time);
                Assert.True(view.row.gameObject.activeInHierarchy);
                Assert.AreEqual(2, root.GetComponentsInChildren<MeshFilter>().Count(m => m.name == "Beat ring"));
                previous.Strike(Drum.Right, 56);
                previous.Tick(56.1);
                session.Tick();
                Assert.AreEqual(Route.Shrine, previous.Course);
                Assert.IsTrue(root.GetComponentsInChildren<MeshFilter>().Any(m => m.name == "Bow ripples"));
                foreach (var note in previous.Notes.Skip(previous.Results))
                    previous.Strike(note.Drum ?? Drum.Right, note.Time);
                previous.Tick(120);
                session.Tick();
                Assert.AreEqual(Mode.Finish, kit.Mode);
                Assert.That(view.heading.text, Does.Contain("Shrine"));
                Assert.Greater(previous.Score, 0);
                Assert.Greater(previous.Spirit, 0);
                Assert.AreEqual(120, previous.Results);
                controls.Check = true;
                session.Tick();
                Assert.That(view.heading.text, Does.Contain("Which route"));
                controls.Check = false;
                controls.Back = true;
                session.Tick();
                controls.Back = false;
                Assert.AreEqual(Mode.Finish, kit.Mode);
                controls.Confirm = true;
                session.Tick();
                controls.Confirm = false;
                var fresh = session.CurrentRide;
                Assert.AreNotSame(previous, fresh);
                Assert.AreEqual(Mode.Ride, kit.Mode);
                Assert.AreEqual(0, fresh.Elapsed);
                Assert.AreEqual(0, fresh.Score + fresh.Spirit + fresh.Combo + fresh.BestCombo + fresh.Results);
                Assert.AreEqual(Route.Undecided, fresh.Course);
                Assert.IsNull(fresh.SelectedSide);
                Assert.AreEqual(Grade.None, fresh.LastGrade);
                Assert.AreEqual(layout, kit.Layout);
                Assert.AreEqual(start, course.position);
                Assert.False(root.GetComponentsInChildren<MeshFilter>().Any(m =>
                    m.name == "Beat ring" || m.name == "Bow ripples"));
                Assert.AreEqual(1, root.GetComponents<AudioSource>().Length);
                foreach (var type in new[] { RideType.ForkTest, RideType.StraightTest })
                {
                    controls.Back = true;
                    session.Tick();
                    controls.Back = false;
                    Assert.AreEqual(Mode.Free, kit.Mode);
                    Assert.IsNull(session.CurrentRide);
                    Assert.False(course.gameObject.activeSelf);
                    controls.Reset = true;
                    session.Tick();
                    controls.Reset = false;
                    controls.Confirm = true;
                    session.Tick();
                    controls.Confirm = false;
                    Assert.AreEqual(type, session.CurrentRide.Type);
                    Assert.AreEqual(32, session.CurrentRide.Duration);
                    Assert.AreEqual(type == RideType.ForkTest, course.Find("Two channels").gameObject.activeSelf);
                }
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(settings);
            }
        }

        [UnityTest]
        public IEnumerator HoldingMinimumSpacingStillAllowsCalibrationStrikes()
        {
            var root = new GameObject("Spacing limit test");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            var settings = ScriptableObject.CreateInstance<PracticeSettings>();
            settings.stickAngle = 0;
            var controls = new Controls();
            var poses = new Poses();
            var view = CreateView(root);
            var center = view.sounds[(int)Drum.Center];
            center.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/TaikoRush/Center.wav");
            center.mute = true;
            var kit = new PracticeKit(settings.releaseHeight, settings.practiceMargin);
            var calibration = new CalibrationService(0, .04f, view.ModelWidth);
            using var session = new PracticeSession(new PracticeSessionRegistry(), kit, settings,
                controls, poses, calibration, view);
            try
            {
                session.Initialize();
                session.SetMode(Mode.Calibration);
                session.Tick();
                session.Tick();
                Assert.IsTrue(kit.Placed);
                controls.LeftAdjustment = Vector2.left;
                float minimum = calibration.MinimumSpacing(settings.radius);
                double deadline = Time.unscaledTimeAsDouble + 2;
                while (kit.Layout.Spacing > minimum && Time.unscaledTimeAsDouble < deadline)
                {
                    yield return null;
                    session.Tick();
                }
                Assert.AreEqual(minimum, kit.Layout.Spacing, .000001f);

                int hits = 0;
                kit.Hit += _ => hits++;
                Vector3 grip = kit.Layout.Center - Vector3.forward * settings.stickLength;
                var high = new Grip(grip + Vector3.up * .1f, Quaternion.identity);
                var low = new Grip(grip - Vector3.up * .1f, Quaternion.identity);
                foreach (var pose in new[] { high, low, low, high, low })
                {
                    poses.Right = pose;
                    yield return null;
                    session.Tick();
                }
                Assert.AreEqual(2, hits);

                // An actual angle change must still break a sweep, even at the spacing limit.
                poses.Right = high;
                yield return null;
                session.Tick();
                controls.RightAdjustment = Vector2.right;
                poses.Right = low;
                yield return null;
                session.Tick();
                Assert.AreEqual(2, hits);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(settings);
            }
        }

        [UnityTest]
        public IEnumerator AdjustResetConfirmAndToggleGuideWithoutDevices()
        {
            var root = new GameObject("Practice controls test");
            var settings = ScriptableObject.CreateInstance<PracticeSettings>();
            var controls = new Controls();
            var poses = new Poses();
            var view = CreateView(root);
            var kit = new PracticeKit(settings.releaseHeight, settings.practiceMargin);
            using var session = new PracticeSession(new PracticeSessionRegistry(), kit, settings,
                controls, poses, new CalibrationService(0, .04f, view.ModelWidth), view);
            try
            {
                session.Initialize();
                session.SetMode(Mode.Calibration);
                Command? command = null;
                session.Requested += value => command = value;
                session.Tick();
                yield return null;
                session.Tick();
                Assert.IsTrue(kit.Placed);
                var baseline = kit.Layout;
                var originalRotation = view.sticks[0].rotation;
                controls.LeftAdjustment = controls.RightAdjustment = Vector2.one;
                session.Tick();
                Assert.Greater(kit.Layout.Center.y, baseline.Center.y);
                Assert.Greater(kit.Layout.Center.z, baseline.Center.z);
                Assert.Greater(kit.Layout.Spacing, baseline.Spacing);
                Assert.AreNotEqual(originalRotation.x, view.sticks[0].rotation.x);
                controls.LeftAdjustment = controls.RightAdjustment = Vector2.zero;
                controls.Reset = true;
                session.Tick();
                Assert.IsFalse(kit.Placed);
                controls.Reset = false;
                session.Tick();
                Assert.AreEqual(baseline.Center, kit.Layout.Center);
                Assert.AreEqual(baseline.Spacing, kit.Layout.Spacing);
                Assert.AreEqual(originalRotation, view.sticks[0].rotation);
                controls.Confirm = true;
                session.Tick();
                Assert.AreEqual(Command.Confirm, command);
                controls.Confirm = false;
                session.SetMode(Mode.Free);
                command = null;
                controls.Check = true;
                var right = poses.Right;
                poses.Right = default;
                session.Tick();
                Assert.IsNull(command);
                poses.Right = right;
                session.Tick();
                Assert.AreEqual(Command.StartCheck, command);
                controls.Check = false;
                session.SetMode(Mode.Guided);
                session.Tick();
                Assert.IsTrue(view.targets[0].gameObject.activeSelf);
                poses.Head = default;
                session.Tick();
                Assert.AreEqual("CHECK TRACKING", view.heading.text);
                Assert.IsFalse(view.targets[0].gameObject.activeSelf);
                Assert.AreEqual(0, kit.Guide.Progress);
                controls.Back = true;
                session.Tick();
                Assert.AreEqual(Command.Cancel, command);
                session.SetMode(Mode.Free);
                session.Tick();
                Assert.AreEqual(Command.Recalibrate, command);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(settings);
            }
        }
    }
}
#endif
