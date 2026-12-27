using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;

namespace TaikoRush
{
    public interface IStickPoseSource
    {
        Grip Head { get; }
        Grip Read(Hand hand);
    }

    public interface IPracticeControls
    {
        Vector2 LeftAdjustment { get; }
        Vector2 RightAdjustment { get; }
        bool Confirm { get; }
        bool Back { get; }
        bool Check { get; }
        bool Reset { get; }
        void Pulse(Hand hand, float strength, float seconds);
    }

    public sealed class TouchInput : IStickPoseSource, IPracticeControls, IDisposable
    {
        sealed class TrackedGrip
        {
            readonly InputAction tracked, flags, position, rotation;

            public TrackedGrip(InputActionMap map, string name)
            {
                tracked = map[name + "Tracked"];
                flags = map[name + "Flags"];
                position = map[name + "Position"];
                rotation = map[name + "Rotation"];
            }

            public Grip Read()
            {
                const int positionAndRotation = 3;
                if (tracked.ReadValue<float>() < .5f || (flags.ReadValue<int>() & positionAndRotation) != positionAndRotation)
                    return default;
                return new Grip(position.ReadValue<Vector3>(), rotation.ReadValue<Quaternion>());
            }
        }

        readonly TrackedGrip head, left, right;
        readonly InputActionMap map;
        readonly InputAction[] pulses;
        public Grip Head => head.Read();
        public Grip Read(Hand hand) => hand == Hand.Left ? left.Read() : right.Read();
        public Vector2 LeftAdjustment => map["LeftAdjust"].ReadValue<Vector2>();
        public Vector2 RightAdjustment => map["RightAdjust"].ReadValue<Vector2>();
        public bool Confirm => map["RightConfirm"].WasPressedThisFrame();
        public bool Back => map["RightBack"].WasPressedThisFrame();
        public bool Check => map["LeftCheck"].WasPressedThisFrame();
        public bool Reset => map["LeftReset"].WasPressedThisFrame();

        public TouchInput(InputActionAsset actions)
        {
            map = actions.FindActionMap("Practice", true);
            head = new TrackedGrip(map, "Head");
            left = new TrackedGrip(map, "Left");
            right = new TrackedGrip(map, "Right");
            pulses = new[] { map["LeftPulse"], map["RightPulse"] };
            map.Enable();
        }

        public void Pulse(Hand hand, float strength, float seconds)
        {
            var action = pulses[(int)hand];
            if (action.controls.Count > 0)
                OpenXRInput.SendHapticImpulse(action, strength, seconds, action.controls[0].device);
        }

        public void Dispose()
        {
            foreach (var action in pulses)
                if (action.controls.Count > 0) OpenXRInput.StopHaptics(action, action.controls[0].device);
            map.Disable();
        }
    }
}
