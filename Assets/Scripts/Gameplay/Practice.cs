using System;
using UnityEngine;

namespace TaikoRush
{
    public enum Hand { Left, Right }
    public enum Drum { Left, Center, Right }
    public enum Mode { Waiting, Calibration, Free, Guided, Ride, Finish }
    public enum Command { Confirm, Recalibrate, StartCheck, Cancel }

    public interface IPracticeSession
    {
        event Action<Command> Requested;
        void SetMode(Mode mode);
    }

    public sealed class ReachCheck
    {
        public const int Count = 6;
        public int Progress { get; private set; }
        public bool Complete => Progress == Count;
        public Hand ExpectedHand => Progress < 3 ? Hand.Left : Hand.Right;
        public Drum ExpectedDrum => (Drum)(Progress < 3 ? Progress : Count - 1 - Progress);
        public void Reset() => Progress = 0;

        public bool Accept(Hand hand, Drum drum)
        {
            if (Complete || hand != ExpectedHand || drum != ExpectedDrum) return false;
            Progress++;
            return true;
        }
    }

    public readonly struct Grip
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool Valid;

        public Grip(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
            Valid = true;
        }

        public Quaternion StickRotation(float angle) => Rotation * Quaternion.Euler(angle, 0, 0);
        public Vector3 Tip(float angle, float length) =>
            Position + StickRotation(angle) * (Vector3.forward * length);
    }
}
