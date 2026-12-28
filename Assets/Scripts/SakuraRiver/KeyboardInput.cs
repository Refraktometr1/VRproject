#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Management;

namespace TaikoRush
{
    // A single Editor run. Leave the user's loaded scenes and XR project settings alone.
    public sealed class KeyboardInput : IPracticeControls, IStickPoseSource
    {
        const string MenuPath = "Taiko Rush/Play with Keyboard";
        const string PreviousScene = "TaikoRush.PreviousStartScene";
        const string Inactive = "(inactive)";
        public static bool Enabled => UnityEditor.SessionState.GetString(PreviousScene, Inactive) != Inactive;
        static XRGeneralSettings desktopXR;

        // XR Management starts the desktop loader between AfterAssembliesLoaded and
        // BeforeSplashScreen. Skip just that window without editing the settings asset.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void SkipXRStartup()
        {
            if (!Enabled) return;
            desktopXR = XRGeneralSettings.Instance;
            XRGeneralSettings.Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestoreXR()
        {
            if (desktopXR) XRGeneralSettings.Instance = desktopXR;
            desktopXR = null;
        }

        [MenuItem(MenuPath, true)]
        static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(MenuPath)]
        public static void Play()
        {
            var bootstrap = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Bootstrap.unity");
            if (!bootstrap) throw new System.InvalidOperationException("Missing Bootstrap scene.");
            var previous = EditorSceneManager.playModeStartScene;
            UnityEditor.SessionState.SetString(PreviousScene, previous ? AssetDatabase.GetAssetPath(previous) : "");
            EditorSceneManager.playModeStartScene = bootstrap;
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Register() => EditorApplication.playModeStateChanged += RestoreScene;

        static void RestoreScene(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !Enabled) return;
            RestoreXR();
            var path = UnityEditor.SessionState.GetString(PreviousScene, "");
            EditorSceneManager.playModeStartScene = path == "" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            UnityEditor.SessionState.EraseString(PreviousScene);
        }

        readonly PracticeKit kit;
        readonly PracticeSettings settings;
        readonly float[] lastStrike = { -1, -1 };
        readonly Drum[] lanes = { Drum.Left, Drum.Right };
        public Grip Head => new Grip(Vector3.up * 1.65f, Quaternion.identity);

        public KeyboardInput(PracticeKit kit, PracticeSettings settings, RiverView view)
        {
            this.kit = kit;
            this.settings = settings;
            view.KeyboardMode = true;
            var camera = Camera.main;
            camera.GetComponent<TrackedPoseDriver>().enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.fieldOfView = 68;
            camera.transform.SetPositionAndRotation(Head.Position, Quaternion.Euler(17, 0, 0));
        }

        public bool Confirm => kit.Mode == Mode.Calibration || Keyboard.current?.enterKey.wasPressedThisFrame == true
            || Keyboard.current?.numpadEnterKey.wasPressedThisFrame == true;
        public bool Back => kit.Mode != Mode.Free && Keyboard.current?.escapeKey.wasPressedThisFrame == true;
        public bool Reset => kit.Mode == Mode.Free && Keyboard.current?.tabKey.wasPressedThisFrame == true;
        public bool Check => false;
        public Vector2 LeftAdjustment => Vector2.zero;
        public Vector2 RightAdjustment => Vector2.zero;
        public void Pulse(Hand hand, float strength, float seconds) { }

        public Grip Read(Hand hand)
        {
            bool left = hand == Hand.Left;
            if (!kit.Placed)
                return new Grip(new Vector3(left ? -.25f : .25f, 1.30f, .49f), Quaternion.identity);

            var keyboard = Keyboard.current;
            int i = (int)hand;
            if (keyboard != null && (kit.Mode == Mode.Free || kit.Mode == Mode.Ride))
            {
                bool a = keyboard.aKey.wasPressedThisFrame, d = keyboard.dKey.wasPressedThisFrame;
                bool side = left ? a : d;
                // Use the left stick for center when the right stick is busy with D.
                bool center = keyboard.sKey.wasPressedThisFrame && (left == d);
                if (side || center)
                {
                    lanes[i] = side ? (left ? Drum.Left : Drum.Right) : Drum.Center;
                    lastStrike[i] = Time.unscaledTime;
                }
            }

            // Cross the same plane as a tracked tip, then lift automatically even if held.
            float age = Time.unscaledTime - lastStrike[i];
            float height = age == 0 ? -.001f : Mathf.Lerp(settings.releaseHeight + .005f, .15f, age / .12f);
            var home = left ? Drum.Left : Drum.Right;
            var tip = Vector3.Lerp(kit.Layout.Head(lanes[i]), kit.Layout.Head(home), (age - .15f) / .15f);
            tip += Vector3.up * height;
            return new Grip(tip - Vector3.forward * settings.stickLength, Quaternion.Euler(-settings.stickAngle, 0, 0));
        }
    }
}
#endif
