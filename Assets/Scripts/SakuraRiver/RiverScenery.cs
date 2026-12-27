using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Object;

namespace TaikoRush
{
    // Move the landscape in calibrated deck space. Head, hands and hit planes
    // always stay in the same tracking space, even while crossing the fork.
    sealed class RiverScenery
    {
        readonly RiverView view;
        readonly Transform landscape, fork, straight, petals;
        readonly Material ink;
        readonly List<Mesh> generated = new List<Mesh>();
        readonly Transform[,] beats = new Transform[3, 3];
        readonly Transform[] ripples = new Transform[3];
        readonly double[] splashes = new double[3];
        Vector3 origin;
        Quaternion facing;

        public RiverScenery(RiverView view)
        {
            this.view = view;
            ink = view.water.GetComponent<MeshRenderer>().sharedMaterial;
            landscape = Group("River course", view.transform);
            fork = Group("Two channels", landscape);
            straight = Group("Straight channel", landscape);
            foreach (var bank in new[] { view.west, view.east })
            {
                for (int i = -4; i <= 3; i++)
                {
                    var piece = Tile(bank, i == 0 ? straight : landscape, new Vector3(0, 0, 45 * i));
                    if (i % 2 != 0) piece.localScale = new Vector3(1, 1, -1);
                }
                var bend = Tile(bank, fork, Vector3.zero).GetComponent<MeshFilter>();
                var mesh = Keep(Instantiate(bend.sharedMesh));
                var points = mesh.vertices;
                float side = bank == view.west ? -1 : 1;
                for (int i = 0; i < points.Length; i++)
                    points[i].x += side * RiverPath.BankOffset(points[i].z);
                mesh.vertices = points;
                mesh.RecalculateBounds();
                bend.sharedMesh = mesh;
            }

            // The original reflection marks occupy the inner 40 m of an 80 m
            // sheet. Shorten only its base so successive tiles meet edge to edge.
            var surface = Keep(Instantiate(view.water.GetComponent<MeshFilter>().sharedMesh));
            var water = surface.vertices;
            float bottom = surface.bounds.min.y;
            for (int i = 0; i < water.Length; ++i)
                if (water[i].y <= bottom + .001f) water[i].z *= .5f;
            surface.vertices = water;
            surface.RecalculateBounds();
            for (int i = -5; i <= 4; i++)
                Draw(surface, landscape).localPosition = Vector3.forward * (40 * i);

            Draw(Keep(RiverGeometry.Island()), fork);
            var gateCenter = view.gate.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            Tile(view.gate, fork, new Vector3(RiverPath.Width, 0, -gateCenter.z));
            Draw(Keep(RiverGeometry.Petals(false)), fork).localPosition = Vector3.left * RiverPath.Width;
            petals = Draw(Keep(RiverGeometry.Petals(true)), fork);
            var beat = Keep(RiverGeometry.Ring(false));
            var wake = Keep(RiverGeometry.Ring(true));
            for (int drum = 0; drum < 3; drum++)
            {
                for (int slot = 0; slot < 3; slot++)
                    beats[slot, drum] = Draw(beat, view.drums[drum]);
                ripples[drum] = Draw(wake, landscape);
            }
            ClearEffects();
            landscape.gameObject.SetActive(false);
        }

        Mesh Keep(Mesh mesh)
        {
            generated.Add(mesh);
            return mesh;
        }

        static Transform Group(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        Transform Draw(Mesh mesh, Transform parent)
        {
            var obj = Group(mesh.name, parent);
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj;
        }

        Transform Tile(Transform source, Transform parent, Vector3 position)
        {
            var tile = Draw(source.GetComponent<MeshFilter>().sharedMesh, parent);
            tile.localPosition = position;
            return tile;
        }

        public void SetCourse(RiverRide ride)
        {
            ClearEffects();
            bool playing = ride != null;
            view.west.gameObject.SetActive(!playing);
            view.east.gameObject.SetActive(!playing);
            view.gate.gameObject.SetActive(!playing);
            view.water.gameObject.SetActive(!playing);
            landscape.gameObject.SetActive(playing);
            if (!playing) return;
            origin = view.deck.position;
            facing = view.deck.rotation;
            straight.gameObject.SetActive(!ride.Fork);
            fork.gameObject.SetActive(ride.Fork);
            Show(ride);
        }

        void ClearEffects()
        {
            foreach (Transform ring in beats) ring.gameObject.SetActive(false);
            foreach (var ripple in ripples) ripple.gameObject.SetActive(false);
            for (int i = 0; i < splashes.Length; i++) splashes[i] = -1;
        }

        public void Show(RiverRide ride)
        {
            double time = ride.Elapsed;
            Vector3 boat = RiverPath.Position(time + ride.Offset, ride.Course);
            landscape.SetPositionAndRotation(origin - facing * boat, facing);
            petals.localPosition = new Vector3(-RiverPath.Width + .25f * Mathf.Sin((float)time),
                .18f * Mathf.Cos((float)time * 1.7f), 0);
            if (ride.LastGrade == Grade.Good || ride.LastGrade == Grade.Perfect)
            {
                int lane = (int)ride.LastDrum;
                if (ride.LastResultTime > splashes[lane])
                {
                    splashes[lane] = ride.LastResultTime;
                    var atHit = RiverPath.Position(ride.LastResultTime + ride.Offset, ride.Course);
                    ripples[lane].localPosition = atHit + new Vector3((lane - 1) * 2, -.19f, 5.65f);
                }
            }
            for (int drum = 0; drum < 3; drum++)
            {
                float age = (float)(time - splashes[drum]);
                bool active = age < .72f;
                Toggle(ripples[drum], active);
                if (active) ripples[drum].localScale = Vector3.one * (.14f + age * (1.4f + ride.Spirit * .012f));
                for (int slot = 0; slot < 3; slot++)
                {
                    int index = ride.Results + slot;
                    const float lead = 1.2f;
                    float until = index < ride.Notes.Count ? (float)(ride.Notes[index].Time - time) : 10;
                    var ring = beats[slot, drum];
                    bool visible = until <= lead && ride.Accepts(index, (Drum)drum);
                    Toggle(ring, visible);
                    if (!visible) continue;
                    float t = Mathf.Clamp01(until / lead);
                    ring.localPosition = Vector3.up * (.009f + .235f * t);
                    ring.localScale = Vector3.one * DrumLayout.ModelRadius * (1 + .18f * t);
                }
            }
        }

        static void Toggle(Transform obj, bool active)
        {
            if (obj.gameObject.activeSelf != active) obj.gameObject.SetActive(active);
        }

        public void Dispose()
        {
            foreach (Mesh mesh in generated) Destroy(mesh);
        }
    }
}
