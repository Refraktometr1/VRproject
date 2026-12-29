using UnityEngine;

namespace TaikoRush
{
    // Boat coordinates relative to the island. Four tangent circular arcs
    // give constant speed without rotating the rig or integrating frame deltas.
    public static class RiverPath
    {
        public const float Speed = 2f;
        public const float Midpoint = PetalCurrent.Choice + 13;
        const float Quarter = 5f;
        const float Angle = .55f;
        const float Radius = Speed * Quarter / Angle;
        static readonly float LengthZ = Radius * Mathf.Sin(Angle);
        public static readonly float Width = 2 * Radius * (1 - Mathf.Cos(Angle));

        public static Vector3 Position(double songTime, Route route)
        {
            float t = (float)(songTime - Midpoint);
            if (route == Route.Straight) return Vector3.forward * (t * Speed);
            float u = Mathf.Abs(t);
            float sign = Mathf.Sign(t);
            if (u >= 2 * Quarter)
                return Vector3.forward * (sign * (2 * LengthZ + (u - 2 * Quarter) * Speed));

            float theta = Mathf.Min(u, 2 * Quarter - u) * Angle / Quarter;
            float z = Radius * Mathf.Sin(theta);
            float x = Radius * (1 - Mathf.Cos(theta));
            if (u < Quarter) x = Width - x;
            else z = 2 * LengthZ - z;
            return new Vector3(route == Route.Shrine ? x : -x, 0, sign * z);
        }

        public static float BankOffset(float z)
        {
            float u = Mathf.Abs(z);
            if (u >= 2 * LengthZ) return 0;
            float d = Mathf.Min(u, 2 * LengthZ - u);
            float x = Radius - Mathf.Sqrt(Radius * Radius - d * d);
            return u < LengthZ ? Width - x : x;
        }
    }
}
