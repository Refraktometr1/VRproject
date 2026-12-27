using UnityEngine;

namespace TaikoRush
{
    public sealed class CalibrationService
    {
        readonly float stableSeconds;
        readonly float movement;
        readonly float modelWidth;
        readonly bool single;
        double since = -1;
        Vector3 headStart, leftStart, rightStart, handSum, headSum, forwardSum;
        Quaternion headRotation;
        int samples;

        public CalibrationService(float stableSeconds, float movement, float modelWidth, bool single = false)
        {
            this.stableSeconds = stableSeconds;
            this.movement = movement;
            this.modelWidth = modelWidth;
            this.single = single;
        }

        public void Reset() => since = -1;

        public bool Capture(Grip head, Grip left, Grip right, double now, float radius, out DrumLayout layout)
        {
            layout = default;
            if (single) left = right;
            Vector3 forward = Vector3.ProjectOnPlane(head.Rotation * Vector3.forward, Vector3.up);
            if (!head.Valid || !left.Valid || !right.Valid || forward.sqrMagnitude < .16f)
            {
                Reset();
                return false;
            }
            if (since < 0 || (head.Position - headStart).magnitude > movement ||
                (left.Position - leftStart).magnitude > movement ||
                (right.Position - rightStart).magnitude > movement ||
                Quaternion.Angle(head.Rotation, headRotation) > 8)
            {
                since = now;
                headStart = head.Position;
                headRotation = head.Rotation;
                leftStart = left.Position;
                rightStart = right.Position;
                samples = 0;
                handSum = headSum = forwardSum = Vector3.zero;
            }
            samples++;
            headSum += head.Position;
            handSum += (left.Position + right.Position) * .5f;
            forwardSum += forward.normalized;
            if (now - since < stableSeconds || samples < 2) return false;

            var facing = Quaternion.LookRotation(forwardSum.normalized, Vector3.up);
            Vector3 origin = headSum / samples;
            Vector3 hands = handSum / samples;
            float depth = Mathf.Clamp(Vector3.Dot(hands - origin, facing * Vector3.forward) + .23f, .38f, .72f);
            Vector3 center = origin + facing * Vector3.forward * depth;
            center.y = Mathf.Clamp(hands.y - .13f, .43f, Mathf.Max(.48f, origin.y - .25f));
            layout = new DrumLayout(center, facing, Mathf.Max(.365f, MinimumSpacing(radius)), radius);
            Reset();
            return true;
        }

        // Allow 5 mm of clearance between the widest points of the scaled shells.
        public float MinimumSpacing(float radius) => modelWidth * (radius / DrumLayout.ModelRadius) + .005f;

        public DrumLayout Adjust(in DrumLayout row, Vector3 offset)
        {
            var center = row.Center + row.Facing * new Vector3(0, offset.y, offset.z);
            center.y = Mathf.Max(.34f, center.y);
            return new DrumLayout(center, row.Facing,
                Mathf.Max(MinimumSpacing(row.Radius), row.Spacing + offset.x), row.Radius);
        }
    }
}
