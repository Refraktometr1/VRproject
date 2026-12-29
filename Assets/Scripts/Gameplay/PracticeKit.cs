using System;
using UnityEngine;

namespace TaikoRush
{
    public sealed class PracticeKit
    {
        readonly StrikeDetector detector;
        readonly float margin;
        readonly bool single;
        public readonly ReachCheck Guide = new ReachCheck();
        public Mode Mode { get; private set; }
        public DrumLayout Layout { get; private set; }
        public bool Placed { get; private set; }
        public event Action<DrumHit> Hit;

        public PracticeKit(float release, float margin, bool single = false)
        {
            detector = new StrikeDetector(release);
            this.margin = margin;
            this.single = single;
        }

        public void SetLayout(DrumLayout layout)
        {
            Invalidate();
            Layout = layout;
            Placed = true;
        }

        public void ClearLayout()
        {
            Invalidate();
            Placed = false;
        }

        public void Invalidate() => detector.Reset();

        public void Switch(Mode mode)
        {
            if (mode == Mode) return;
            Mode = mode;
            Guide.Reset();
            // A swing started in free practice cannot answer the first prompt.
            if (mode == Mode.Guided || mode == Mode.Ride || mode == Mode.Finish) Invalidate();
        }

        public bool Step(double time, Grip left, Grip right, float angle, float length)
        {
            if (!Placed || Mode == Mode.Waiting || Mode == Mode.Finish) return false;
            // A guided stroke must start and finish with both controllers tracked.
            // Discard the other hand's history too, so recovery cannot bridge a gap.
            if (Mode == Mode.Guided && (!left.Valid || !right.Valid))
            {
                Invalidate();
                return false;
            }
            var a = Sample(Hand.Left, left, time, angle, length);
            var b = Sample(Hand.Right, right, time, angle, length);
            if (b.HasValue && a.HasValue && b.Value.Time < a.Value.Time) (a, b) = (b, a);

            bool advanced = Dispatch(a, true);
            Dispatch(b, !advanced);
            return Mode == Mode.Guided && Guide.Complete;
        }

        DrumHit? Sample(Hand hand, Grip pose, double time, float angle, float length)
        {
            if (!pose.Valid || (single && hand == Hand.Left))
            {
                detector.Invalidate(hand);
                return null;
            }
            return detector.SampleTip(hand, pose.Tip(angle, length), time, Layout,
                Mode == Mode.Free ? margin : 0, single);
        }

        bool Dispatch(DrumHit? hit, bool allowProgress)
        {
            if (!hit.HasValue) return false;
            DrumHit value = hit.Value;
            Hit?.Invoke(value);
            return allowProgress && Mode == Mode.Guided && Guide.Accept(value.Hand, value.Drum);
        }
    }
}
