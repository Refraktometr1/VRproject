#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;
using UnityEngine.TestTools;
using UnityEditor;
using Touch = UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile.OculusTouchController;

namespace TaikoRush.Tests
{
    public sealed class TouchBindingTests
    {
        [UnityTest]
        public IEnumerator ProductionInputMapSeparatesHandsAndRejectsPartialTracking()
        {
            // Exercise production action paths without requiring a headset or an OpenXR runtime.
            bool register = !InputSystem.ListLayouts().Contains(nameof(Touch));
            if (register) InputSystem.RegisterLayout<Touch>();
            var left = InputSystem.AddDevice<Touch>();
            var right = InputSystem.AddDevice<Touch>();
            var head = InputSystem.AddDevice<XRHMD>();
            var actions = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                "Assets/Input/TaikoRush.inputactions"));
            try
            {
                InputSystem.SetDeviceUsage(left, CommonUsages.LeftHand);
                InputSystem.SetDeviceUsage(right, CommonUsages.RightHand);
                actions.devices = new InputDevice[] { left, right, head };
                using var source = new TouchInput(actions);
                yield return null;

                using (StateEvent.From(left, out var state))
                {
                    left.devicePosition.WriteValueIntoEvent(new Vector3(-.2f, 1, .36f), state);
                    left.deviceRotation.WriteValueIntoEvent(Quaternion.identity, state);
                    left.isTracked.WriteValueIntoEvent(1f, state);
                    left.trackingState.WriteValueIntoEvent(3, state);
                    InputSystem.QueueEvent(state);
                }
                using (StateEvent.From(head, out var headState))
                {
                    head.centerEyePosition.WriteValueIntoEvent(Vector3.up * 1.63f, headState);
                    head.centerEyeRotation.WriteValueIntoEvent(Quaternion.identity, headState);
                    head.isTracked.WriteValueIntoEvent(1f, headState);
                    head.trackingState.WriteValueIntoEvent(3, headState);
                    InputSystem.QueueEvent(headState);
                }
                yield return null;
                Assert.IsTrue(source.Head.Valid);
                Assert.AreEqual(1.63f, source.Head.Position.y);
                Assert.IsTrue(source.Read(Hand.Left).Valid);
                Assert.AreEqual(-.2f, source.Read(Hand.Left).Position.x);
                Assert.IsFalse(source.Read(Hand.Right).Valid);
                // Tracking can already be active when SakuraRiver loads additively.
                actions.Disable();
                actions.Enable();
                yield return null;
                Assert.IsTrue(source.Head.Valid);
                Assert.IsTrue(source.Read(Hand.Left).Valid);
                InputSystem.QueueDeltaStateEvent(left.trackingState, 1);
                yield return null;
                Assert.IsFalse(source.Read(Hand.Left).Valid, "Rotation is required.");

                Assert.AreSame(right.primaryButton, actions["RightConfirm"].controls.Single());
                Assert.AreSame(right.secondaryButton, actions["RightBack"].controls.Single());
                Assert.AreSame(left.primaryButton, actions["LeftCheck"].controls.Single());
                Assert.AreSame(left.secondaryButton, actions["LeftReset"].controls.Single());
                Assert.AreSame(left.thumbstick, actions["LeftAdjust"].controls.Single());
                Assert.AreSame(right.thumbstick, actions["RightAdjust"].controls.Single());
                Assert.AreSame(left.haptic, actions["LeftPulse"].controls.Single());
                Assert.AreSame(right.haptic, actions["RightPulse"].controls.Single());
            }
            finally
            {
                Object.Destroy(actions);
                InputSystem.RemoveDevice(left);
                InputSystem.RemoveDevice(right);
                InputSystem.RemoveDevice(head);
                if (register) InputSystem.RemoveLayout(nameof(Touch));
            }
        }
    }
}
#endif
