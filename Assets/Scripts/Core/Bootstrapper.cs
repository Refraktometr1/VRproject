using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace TaikoRush
{
    public sealed class Bootstrapper : MonoBehaviour
    {
        [Inject] GlobalStateMachine machine;
        GameObject retryScreen;
        InputAction retry;

        void Start() => machine.StartGame();

        void Update()
        {
            if (machine.LoadError == null)
            {
                if (retryScreen) HideRetry();
                if (!(machine.Current is BootState)) enabled = false;
                return;
            }
            if (!retryScreen) ShowRetry();
            if (!retry.WasPressedThisFrame()) return;
            HideRetry();
            machine.RetryLoad();
        }

        void ShowRetry()
        {
            // Bootstrap has no XR rig. Provide a stereo camera and head-relative text
            // independent of every asset and installer in the failed scene.
            retryScreen = new GameObject("Sakura River retry", typeof(Camera));
            retryScreen.transform.SetParent(transform, false);
            var camera = retryScreen.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(24, 38, 63, 255);
            camera.depth = 100;
            camera.farClipPlane = 2;
            var label = new GameObject("Retry message").AddComponent<TextMesh>();
            label.transform.SetParent(camera.transform, false);
            label.transform.localPosition = Vector3.forward * 1.4f;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 56;
            label.characterSize = .009f;
            label.color = new Color32(255, 222, 160, 255);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.text = "Sakura River could not load\n\nPress A to retry";
#if UNITY_EDITOR
            label.text += "  /  Enter";
#endif
            retry = new InputAction("Retry", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
            retry.AddBinding("<Keyboard>/enter");
            retry.Enable();
        }

        void HideRetry()
        {
            retry?.Dispose();
            retry = null;
            if (!retryScreen) return;
            retryScreen.SetActive(false);
            Destroy(retryScreen);
            retryScreen = null;
        }

        void OnDestroy() => HideRetry();
    }
}
