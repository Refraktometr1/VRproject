using UnityEngine;

namespace TaikoRush
{
    public sealed class RiverView : MonoBehaviour
    {
        public Transform row;
        public Transform[] drums;
        public Transform[] sticks;
        public Transform[] targets;
        public Transform[] impacts;
        public AudioSource[] sounds;
        public Transform sign;
        public TextMesh heading;
        public TextMesh detail;

        const int RingsPerDrum = 4;
        readonly int[] nextRing = new int[3];
        Transform[] rings;
        float[] flashes;
        readonly Transform[] stands = new Transform[3];
        bool single;
        public float ModelWidth => drums[(int)Drum.Center].GetComponent<MeshFilter>().sharedMesh.bounds.size.x;

        public void Setup(PracticeSettings settings)
        {
            single = settings.singleDrum;
            if (rings == null)
            {
                // The prefab supplies the first ring. Allocate the rest before any strikes.
                rings = new Transform[impacts.Length * RingsPerDrum];
                flashes = new float[rings.Length];
                for (int i = 0; i < rings.Length; i++)
                {
                    var source = impacts[i % impacts.Length];
                    rings[i] = i < impacts.Length ? source : Instantiate(source, source.parent);
                }
            }
            for (int i = 0; i < drums.Length; i++) stands[i] = drums[i].Find("Drum stand");
            sign.localScale = Vector3.one * 1.22f;
            foreach (var stick in sticks)
            {
                stick.localScale = new Vector3(1, 1, settings.stickLength / .32f);
                stick.gameObject.SetActive(false);
            }
            HideKit();
        }

        public void HideKit()
        {
            row.gameObject.SetActive(false);
            foreach (var target in targets) target.gameObject.SetActive(false);
            foreach (var ring in rings) ring.gameObject.SetActive(false);
        }

        public void Place(DrumLayout layout)
        {
            row.SetPositionAndRotation(layout.Center, layout.Facing);
            row.gameObject.SetActive(true);
            for (int i = 0; i < drums.Length; i++)
            {
                drums[i].gameObject.SetActive(!single || i == (int)Drum.Center);
                drums[i].localPosition = Vector3.right * ((i - 1) * layout.Spacing);
                float scale = layout.Scale;
                drums[i].localScale = Vector3.one * scale;
                // Stretch the post down to the deck while keeping its top under the shell.
                const float top = .292f, post = .318f;
                float stretch = Mathf.Max(.01f, (layout.Center.y / scale - top) / post);
                stands[i].localScale = new Vector3(1, stretch, 1);
                stands[i].localPosition = Vector3.up * ((stretch - 1) * top);
            }
            PositionSign(layout.Center + Vector3.up * .32f, layout.Facing, .98f);
        }

        void PositionSign(Vector3 origin, Quaternion facing, float distance)
        {
            sign.SetPositionAndRotation(origin + facing * Vector3.forward * distance, facing);
        }

        public void ShowPrompt(Grip head, Grip left, Grip right, bool singleDrum)
        {
            if (head.Valid)
            {
                var forward = Vector3.ProjectOnPlane(head.Rotation * Vector3.forward, Vector3.up);
                if (forward.sqrMagnitude > .16f)
                    PositionSign(head.Position - Vector3.up * .12f, Quaternion.LookRotation(forward), 1.6f);
            }
            string message = !head.Valid ? "Waiting for headset tracking" :
                !right.Valid ? "Wake the right Touch controller" :
                !left.Valid && !singleDrum ? "Wake the left Touch controller" :
                "Look ahead and hold the sticks still at waist height";
            Text("TAIKO RUSH   /   SAKURA RIVER", message);
        }

        public void ShowActivity(PracticeKit kit, bool ready, bool completed)
        {
            bool guided = kit.Mode == Mode.Guided;
            for (int i = 0; i < targets.Length; i++)
            {
                bool selected = ready && guided && (int)kit.Guide.ExpectedDrum == i;
                if (targets[i].gameObject.activeSelf != selected) targets[i].gameObject.SetActive(selected);
            }

            if (!ready) Text("CHECK TRACKING", "Bring your controllers back into view");
            else if (kit.Mode == Mode.Calibration && single)
                Text("FIRST STRIKE     /     A  Confirm     Y  Reset", "Try the center drum with your right hand");
            else if (kit.Mode == Mode.Calibration)
                Text("FIT YOUR KIT     /     A  Confirm     Y  Reset",
                    "Left stick   Height / spacing     Right stick   Distance / angle\nTry all drums before confirming");
            else if (guided)
            {
                int step = kit.Guide.Progress;
                Text(GuideTitles[step], "Strike the gold ring with the indicated hand     /     B   Cancel");
            }
            else Text(completed ? "REACH CHECK    /    6 OF 6" : "SAKURA RIVER    /    FREE PRACTICE",
                single ? "B   Adjust kit" : "X   Check reach       /       B   Adjust kit");
        }

        static readonly string[] GuideTitles = {
            "1 / 6     LEFT HAND     +     LEFT DRUM", "2 / 6     LEFT HAND     +     CENTER",
            "3 / 6     LEFT HAND     +     RIGHT DRUM", "4 / 6     RIGHT HAND     +     RIGHT DRUM",
            "5 / 6     RIGHT HAND     +     CENTER", "6 / 6     RIGHT HAND     +     LEFT DRUM"
        };

        void Text(string title, string message)
        {
            if (heading.text != title) heading.text = title;
            if (detail.text != message) detail.text = message;
        }

        public void Stick(Hand hand, Grip grip, float angle)
        {
            var stick = sticks[(int)hand];
            if (stick.gameObject.activeSelf != grip.Valid) stick.gameObject.SetActive(grip.Valid);
            if (grip.Valid) stick.SetPositionAndRotation(grip.Position, grip.StickRotation(angle));
        }

        public void Respond(DrumHit hit, float strength)
        {
            int i = (int)hit.Drum;
            var sound = sounds[i];
            sound.PlayOneShot(sound.clip, strength);
            int slot = i + nextRing[i] * impacts.Length;
            nextRing[i] = (nextRing[i] + 1) % RingsPerDrum;
            var impact = rings[slot];
            Vector3 relative = drums[i].InverseTransformPoint(hit.Point);
            impact.localPosition = Vector3.ClampMagnitude(relative, DrumLayout.ModelRadius) + .006f * Vector3.up;
            impact.localScale = Vector3.one * .35f;
            impact.gameObject.SetActive(true);
            flashes[slot] = Time.unscaledTime;
        }

        void Update()
        {
            if (rings == null) return;
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i];
                if (!ring.gameObject.activeSelf) continue;
                float t = (Time.unscaledTime - flashes[i]) / .16f;
                if (t >= 1) ring.gameObject.SetActive(false);
                else ring.localScale = Vector3.one * (.35f + t * 1.3f);
            }
        }
    }
}
