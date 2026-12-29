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
        public Transform deck, water, west, east, gate;
        public AudioClip song;
        RiverScenery scenery;
        AudioSource music;
        int lastHudFrame = -1;

        const int RingsPerDrum = 4;
        readonly int[] nextRing = new int[3];
        Transform[] rings;
        float[] flashes;
        readonly Transform[] stands = new Transform[3];
        bool single;
#if UNITY_EDITOR
        public bool KeyboardMode { get; set; }
#else
        const bool KeyboardMode = false;
#endif
        string ExitHint => KeyboardMode ? "Esc   Exit" : "B   Exit";
        public float ModelWidth => drums[(int)Drum.Center].GetComponent<MeshFilter>().sharedMesh.bounds.size.x;

        public void Setup(PracticeSettings settings)
        {
            single = settings.singleDrum;
            if (song && !music)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.spatialBlend = 0;
                music.clip = song;
                scenery = new RiverScenery(this);
            }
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
            if (deck)
            {
                Vector3 center = layout.Center - layout.Facing * Vector3.forward * .58f;
                center.y = 0;
                deck.SetPositionAndRotation(center, layout.Facing);
                water.SetPositionAndRotation(center, layout.Facing);
                west.SetPositionAndRotation(center, layout.Facing);
                east.SetPositionAndRotation(center, layout.Facing);
                gate.SetPositionAndRotation(center, layout.Facing);
            }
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
            string message = KeyboardMode ? "Preparing keyboard controls" :
                !head.Valid ? "Waiting for headset tracking" :
                !right.Valid ? "Wake the right Touch controller" :
                !left.Valid && !singleDrum ? "Wake the left Touch controller" :
                "Look ahead and hold the sticks still at waist height";
            Text("TAIKO RUSH   /   SAKURA RIVER", message);
        }

        public void ShowActivity(PracticeKit kit, bool ready, bool completed, RideType selection = RideType.Song)
        {
            bool guided = kit.Mode == Mode.Guided;
            for (int i = 0; i < targets.Length; i++)
            {
                bool selected = ready && guided && (int)kit.Guide.ExpectedDrum == i;
                if (targets[i].gameObject.activeSelf != selected) targets[i].gameObject.SetActive(selected);
            }

            if (KeyboardMode)
                Text(RideTitles[(int)selection], "A   Left      S   Center      D   Right\nEnter   Start      Tab   Change ride");
            else if (!ready) Text("CHECK TRACKING", "Bring your controllers back into view");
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
            else if (single) Text("FREE PRACTICE", "B   Adjust kit");
            else Text(completed ? "REACH CHECK    /    6 OF 6" : RideTitles[(int)selection],
                "A   Start     /     Y   Change ride     /     X   Reach check     /     B   Fit kit\nStrike as the jade rings land");
        }

        static readonly string[] RideTitles = {
            "PETAL CURRENT     /     2:00", "FORK TEST     /     0:32", "STRAIGHT TEST     /     0:32"
        };

        public double BeginRide(RiverRide ride)
        {
            StopRide();
            scenery.SetCourse(ride);
            music.volume = .78f;
            music.timeSamples = ride.Offset * song.frequency;
            double start = AudioSettings.dspTime + .3;
            music.PlayScheduled(start);
            music.SetScheduledEndTime(start + ride.Duration);
            return start;
        }

        public void StopRide()
        {
            if (music) music.Stop();
            scenery?.SetCourse(null);
            foreach (var sound in sounds) sound.Stop();
            foreach (var ring in rings) ring.gameObject.SetActive(false);
            foreach (var target in targets) target.gameObject.SetActive(false);
            lastHudFrame = -1;
        }

        public void ShowRide(RiverRide ride, bool tracked)
        {
            scenery.Show(ride);
            double time = ride.Elapsed;
            if (ride.Type != RideType.Song && time > ride.Duration - 1)
                music.volume = .78f * (float)(ride.Duration - time);
            for (int i = 0; i < targets.Length; i++)
            {
                bool due = ride.Results < ride.Notes.Count &&
                    ride.Notes[ride.Results].Time - time <= RiverRide.PerfectWindow &&
                    ride.Accepts(ride.Results, (Drum)i);
                if (targets[i].gameObject.activeSelf != due) targets[i].gameObject.SetActive(due);
            }
            // Avoid rebuilding TextMesh strings at headset refresh rate.
            int frame = (int)(time * 15);
            if (lastHudFrame == frame) return;
            lastHudFrame = frame;
            string grade = ride.Results > 0 && time - ride.LastResultTime < .48 ? ride.LastGrade.ToString() : "";
            string line = $"{ride.Score} pts     Combo {ride.Combo}     Spirit {ride.Spirit}     {grade}";
            string message;
            if (!tracked) message = "Check tracking    /    B   Exit";
            else if (time < 3) message = KeyboardMode ? "A   Left      S   Center      D   Right      Esc   Exit" :
                "Strike as each jade ring lands    /    B   Exit";
            else if (time >= ride.ChoiceTime - 4 && time < ride.ChoiceTime + 3)
            {
                if (!ride.Fork) message = "Either side   /   Center   /   Same side";
                else if (ride.SelectedSide.HasValue)
                    message = ride.Course == Route.Garden ? "Garden locked    /    Left   Center   Left" :
                        "Shrine locked    /    Right   Center   Right";
                else message = "LEFT   Garden      /      RIGHT   Shrine\nChoose a side, hit center, repeat the side";
            }
            else
            {
                string place = ride.Course == Route.Undecided ? "Sakura River" :
                    ride.Defaulted ? "Garden (auto)" : ride.Course.ToString();
                message = $"{place}     /     {(int)time / 60}:{(int)time % 60:00} of {ride.Duration / 60}:{ride.Duration % 60:00}     /     {ExitHint}";
            }
            Text(line, message);
        }

        public void ShowFinish(RiverRide ride, string feedback)
        {
            string next = ride.Course == Route.Garden ? "Try Shrine" :
                ride.Course == Route.Shrine ? "Try Garden" : "Try the fork";
            string route = ride.Defaulted ? "Garden (auto)" : ride.Course.ToString();
            string actions = KeyboardMode ? "Enter   Replay    /    Esc   Menu" : $"A   Replay    /    {feedback}    /    B   Menu";
            Text($"{route}  /  {ride.Score} pts  /  Best {ride.BestCombo}  /  Spirit {ride.Spirit}",
                $"{ride.Perfects} Perfect    {ride.Goods} Good    {ride.Misses} Miss    /    {ride.Duration}s\n" +
                $"{actions}    /    {next}");
        }

        public void ShowQuestion(Playtest survey) => Text(survey.Question, survey.Options);

        void OnDestroy() => scenery?.Dispose();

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
