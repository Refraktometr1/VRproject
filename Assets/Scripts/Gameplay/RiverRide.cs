using System;
using System.Collections.Generic;

namespace TaikoRush
{
    public enum RideType { Song, ForkTest, StraightTest }
    public enum Route { Undecided, Garden, Shrine, Straight }
    public enum Grade { None, Perfect, Good, Miss }

    public readonly struct Note
    {
        public readonly double Time;
        public readonly Drum? Drum; // null offers the two side drums as ONE scored note.

        public Note(double time, Drum? drum)
        {
            Time = time;
            Drum = drum;
        }
    }

    public static class PetalCurrent
    {
        public const int ExcerptStart = 48;
        public const int Choice = 56;
        public const int Duration = 120;
        public const int ExcerptDuration = 32;
        public static readonly IReadOnlyList<Note> Song = Chart(0, Duration);
        public static readonly IReadOnlyList<Note> Excerpt = Chart(ExcerptStart, ExcerptDuration);

        // The recording's half-time accents fall on whole seconds, with a final
        // downbeat at 116. Each row begins on the printed second of the master.
        static IReadOnlyList<Note> Chart(int start, int duration)
        {
            const string lanes =
                "CCLCCRCC" + // 2
                "LCRCLCRC" + // 10
                "CLLCCRRC" + // 18
                "LCRCRCLC" + // 26
                "LRCCRLCC" + // 34
                "LCLCRCRC" + // 42
                "CCLRCC?C" + // 50
                "?CCLCRCC" + // 58
                "RCLCLCRC" + // 66
                "LLCCRRCC" + // 74
                "LCRLRCLC" + // 82
                "CRCLCLRC" + // 90
                "RCLRCRLC" + // 98
                "LCRCRCLC" + // 106
                "LRC";       // 114
            var notes = new List<Note>();
            for (int i = 0; i < lanes.Length; i++)
            {
                int t = i + 2;
                if (t < start + 2 || t > start + duration - 2) continue;
                Drum? lane = lanes[i] switch
                {
                    'L' => Drum.Left, 'C' => Drum.Center, 'R' => Drum.Right,
                    '?' => null, _ => throw new InvalidOperationException()
                };
                notes.Add(new Note(t - start, lane));
                if (t == 15 || t == 31 || t == 63 || t == 79 || t == 111)
                    notes.Add(new Note(t + .5 - start, Drum.Center));
            }
            return notes.AsReadOnly();
        }
    }

    // One instance per run. All times are seconds since scheduled audio start,
    // including the interpolated controller crossings supplied before each Tick.
    public sealed class RiverRide
    {
        public const double PerfectWindow = .075, GoodWindow = .16;
        const double Together = .04;
        public readonly RideType Type;
        public readonly IReadOnlyList<Note> Notes;
        public int Offset => Type == RideType.Song ? 0 : PetalCurrent.ExcerptStart;
        public int Duration => Type == RideType.Song ? PetalCurrent.Duration : PetalCurrent.ExcerptDuration;
        public int ChoiceTime => PetalCurrent.Choice - Offset;
        public bool Fork => Type != RideType.StraightTest;
        public Route Course { get; private set; }
        public bool Defaulted { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Spirit { get; private set; }
        public int Perfects { get; private set; }
        public int Goods { get; private set; }
        public int Misses { get; private set; }
        public int Results => Perfects + Goods + Misses;
        public double Elapsed { get; private set; }
        public bool Finished => Elapsed >= Duration;
        public Grade LastGrade { get; private set; }
        public Drum LastDrum { get; private set; }
        public double LastResultTime { get; private set; }
        public Drum? SelectedSide { get; private set; }
        Drum? pending;
        double pendingAt;

        public RiverRide(RideType type)
        {
            Type = type;
            Notes = type == RideType.Song ? PetalCurrent.Song : PetalCurrent.Excerpt;
            Course = Fork ? Route.Undecided : Route.Straight;
        }

        public bool Accepts(int index, Drum drum)
        {
            var expected = Notes[index].Drum ?? SelectedSide;
            return expected.HasValue ? drum == expected : drum != Drum.Center;
        }

        public void Strike(Drum drum, double time)
        {
            if (time < 0 || Finished) return;
            Advance(time);
            if (pending.HasValue)
            {
                // Resolve a chord without depending on controller enumeration order.
                // Keep the point result and let the last side beat decide instead.
                if (drum != Drum.Center && drum != pending) pending = null;
                return;
            }
            if (Results >= Notes.Count || !Accepts(Results, drum)) return;
            Note note = Notes[Results];
            double error = Math.Abs(time - note.Time);
            if (error > GoodWindow + 1e-8) return;
            if (!note.Drum.HasValue && !SelectedSide.HasValue)
            {
                pending = drum;
                pendingAt = time;
            }
            LastDrum = drum;
            Award(error <= PerfectWindow + 1e-8 ? Grade.Perfect : Grade.Good, time);
        }

        public void Tick(double time)
        {
            Advance(time);
            Elapsed = Math.Min(Duration, Math.Max(Elapsed, time));
        }

        void Advance(double time)
        {
            if (pending.HasValue && time > pendingAt + Together)
            {
                SelectedSide = pending;
                if (Fork) Course = pending == Drum.Left ? Route.Garden : Route.Shrine;
                pending = null;
            }
            while (Results < Notes.Count && time > Notes[Results].Time + GoodWindow + 1e-8)
                Award(Grade.Miss, Notes[Results].Time + GoodWindow);

            if (Course == Route.Undecided && time > ChoiceTime + 2 + GoodWindow + Together)
            {
                Course = Route.Garden;
                Defaulted = true;
            }
        }

        void Award(Grade grade, double time)
        {
            LastGrade = grade;
            LastResultTime = time;
            if (grade == Grade.Miss)
            {
                Misses++;
                Combo = 0;
                Spirit = Math.Max(0, Spirit - 8);
                return;
            }
            bool perfect = grade == Grade.Perfect;
            if (perfect) Perfects++;
            else Goods++;
            Score += perfect ? 100 : 60;
            Spirit = Math.Min(100, Spirit + (perfect ? 4 : 2));
            BestCombo = Math.Max(BestCombo, ++Combo);
        }
    }
}
