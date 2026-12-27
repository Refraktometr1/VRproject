#if UNITY_EDITOR
using System.Collections;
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
