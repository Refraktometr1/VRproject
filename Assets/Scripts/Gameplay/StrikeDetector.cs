using System;
using UnityEngine;

namespace TaikoRush
{
    public readonly struct DrumLayout
    {
        public const float ModelRadius = .145f;
        public float Scale => Radius / ModelRadius;
        public readonly Vector3 Center;
        public readonly Quaternion Facing;
        public readonly float Spacing;
        public readonly float Radius;

        public DrumLayout(Vector3 center, Quaternion facing, float spacing, float radius)
        {
            Center = center;
            Facing = facing;
            Spacing = spacing;
            Radius = radius;
        }

        public Vector3 Head(Drum drum) =>
            Center + Facing * Vector3.right * (((int)drum - 1) * Spacing);
    }

    public readonly struct DrumHit
    {
        public readonly Hand Hand;
        public readonly Drum Drum;
        public readonly double Time;
        public readonly Vector3 Point;
        public readonly float Speed;
        public readonly int Id;

        internal DrumHit(Hand hand, Drum drum, double time, Vector3 point, float speed, int id)
        {
            Hand = hand;
            Drum = drum;
            Time = time;
            Point = point;
            Speed = speed;
            Id = id;
        }
    }

    // The heads share one horizontal plane. Each stick has its own release latch.
    public sealed class StrikeDetector
    {
        struct Sample
        {
            public bool Armed;
            public Vector3 Tip;
            public double Time;
        }

        readonly Sample[] last = new Sample[2];
        readonly float release;
        int sequence;

        public StrikeDetector(float release) => this.release = Mathf.Max(0.001f, release);

        public void Invalidate(Hand hand) => last[(int)hand] = default;
        public void Reset() => Array.Clear(last, 0, last.Length);

        public DrumHit? SampleTip(Hand hand, Vector3 tip, double time, in DrumLayout layout,
            float margin, bool centerOnly = false)
        {
            ref Sample current = ref last[(int)hand];
            Sample previous = current;
            float height = tip.y - layout.Center.y;
            current.Tip = tip;
            current.Time = time;
            if (height >= release) current.Armed = true;
            if (height > 0 || !previous.Armed) return null;

            current.Armed = false;
            float above = previous.Tip.y - layout.Center.y;
            if (above <= 0 || time <= previous.Time) return null;
            float t = above / (above - height);
            Vector3 crossing = Vector3.Lerp(previous.Tip, tip, t);
            double duration = time - previous.Time;

            // Equal radii make the nearest center a real head before a margin-only hit.
            // Iterate in drum ID order to break exact ties consistently.
            float extent = layout.Radius + Mathf.Max(0, margin);
            float best = float.PositiveInfinity;
            Drum selected = Drum.Center;
            for (int i = 0; i < 3; i++)
            {
                if (centerOnly && i != (int)Drum.Center) continue;
                float distance = (layout.Head((Drum)i) - crossing).sqrMagnitude;
                if (distance >= best) continue;
                selected = (Drum)i;
                best = distance;
            }

            if (best > extent * extent + 1e-7f) return null;
            return new DrumHit(hand, selected, previous.Time + t * duration,
                crossing, (float)((above - height) / duration), ++sequence);
        }
    }
}
