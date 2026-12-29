using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Vector3;

namespace TaikoRush
{
    // Small batches of vertex-coloured geometry using the deck's unlit XR shader.
    static class RiverGeometry
    {
        sealed class Batch
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Color32> colors = new List<Color32>();
            readonly List<int> indices = new List<int>();

            public void Face(Vector3 a, Vector3 b, Vector3 c, int tint)
            {
                Color32 color = new Color32((byte)(tint >> 16), (byte)(tint >> 8), (byte)tint, 255);
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                return mesh;
            }
        }

        static Vector3 Circle(float turns)
        {
            float angle = 2 * Mathf.PI * turns;
            return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        }

        public static Mesh Ring(bool water)
        {
            var batch = new Batch();
            for (int i = 0; i < 64; i++)
            {
                Vector3 a = Circle(i / 64f), b = Circle((i + 1) / 64f);
                void Band(float inside, float outside, int color)
                {
                    batch.Face(a * inside, a * outside, b * outside, color);
                    batch.Face(a * inside, b * inside, b * outside, color);
                }
                if (water)
                {
                    if (i % 16 != 0) Band(.94f, 1, 0xadfff5);
                    if (i % 8 < 6) Band(.72f, .75f, 0xffe4ad);
                }
                else
                {
                    Band(.84f, .88f, 0x283048);
                    Band(.88f, .97f, i % 16 < 3 ? 0xfffaf0 : 0x25eddb);
                    Band(.97f, 1, 0x283048);
                }
            }
            return batch.Build(water ? "Bow ripples" : "Beat ring");
        }

        public static Mesh Island()
        {
            var batch = new Batch();
            for (int i = 0; i < 32; i++)
            {
                Vector3 Edge(int n)
                {
                    var p = Circle(n / 32f);
                    return new Vector3(1.95f * p.x, .3f + .13f * Mathf.Cos(5 * n * Mathf.PI / 16), 8.6f * p.z);
                }
                Vector3 a = Edge(i), b = Edge(i + 1);
                Vector3 c = a * 1.14f - up, d = b * 1.14f - up;
                batch.Face(a, b, up * .94f, i % 3 == 0 ? 0x88b694 : 0x72a586);
                batch.Face(a, b, c, 0x51697b);
                batch.Face(b, c, d, 0x667d87);
            }
            return batch.Build("Moss island");
        }

        public static Mesh Petals(bool airborne)
        {
            var batch = new Batch();
            var random = new System.Random(426);
            float Unit() => (float)random.NextDouble();
            void Petal(Vector3 center, Vector3 axis, Vector3 across, int color)
            {
                Vector3 tip = center + axis;
                Vector3 left = center + axis * .66f - across;
                Vector3 right = left + 2 * across;
                batch.Face(center, left, tip, color);
                batch.Face(center, right, tip, color);
            }

            // A chain of five-petal blossoms above the garden entrance.
            if (!airborne)
                for (int i = -6; i <= 6; i++)
                {
                    Vector3 p = new Vector3(i * .47f, 4.75f - i * i * .052f, -2 + Unit() * .35f);
                    float size = i % 2 == 0 ? .66f : .41f;
                    for (int j = 0; j < 5; j++)
                    {
                        var axis = Quaternion.AngleAxis(j * 72 + i * 13, forward) * up * size;
                        Petal(p, axis, Cross(axis, forward) * .45f, j % 2 == 0 ? 0xff91b3 : 0xffc3d4);
                        Petal(p - forward * .015f, axis * .39f, Cross(axis, forward) * .16f, 0xffe6b1);
                    }
                }
            for (int i = 0; i < 280; i++)
            {
                float x = (Unit() - .5f) * 6;
                float z = (Unit() - .5f) * 16;
                float y = airborne ? .25f + Unit() * 4.8f : -.207f;
                if (airborne && Mathf.Abs(x) < 1.6f && y < 2.5f) continue;
                var p = new Vector3(x, y, z);
                var axis = Circle(Unit()) * (.08f + Unit() * .13f);
                var across = Cross(axis, up) * .48f;
                if (airborne) axis.y = Unit() * .13f;
                Petal(p, axis, across, i % 2 == 0 ? 0xff87af : 0xffebdc);
            }
            return batch.Build(airborne ? "Petal shower" : "Garden flowers");
        }
    }
}
