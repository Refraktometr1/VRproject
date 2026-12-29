using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TaikoRush.Tests
{
    public sealed class RiverRideTests
    {
        [Test]
        public void BothTestsUseTheSameWindowOfTheFinalRecording()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/TaikoRush/PetalCurrent.wav");
            Assert.That(clip.samples, Is.EqualTo(120 * clip.frequency).Within(clip.frequency * .001));
            var full = new RiverRide(RideType.Song);
            var fork = new RiverRide(RideType.ForkTest);
            var straight = new RiverRide(RideType.StraightTest);
            Assert.AreSame(fork.Notes, straight.Notes);
            Assert.AreEqual(30, fork.Notes.Count);
            Assert.AreEqual(120, full.Notes.Count);
            Assert.AreEqual(2, full.Notes[0].Time);
            Assert.AreEqual(116, full.Notes[119].Time);
            CollectionAssert.AreEqual(new[] { 56d, 58d }, full.Notes.Where(n => !n.Drum.HasValue).Select(n => n.Time));
            foreach (var note in fork.Notes)
            {
                var source = full.Notes.Single(n => n.Time == note.Time + fork.Offset);
                Assert.AreEqual(source.Drum, note.Drum);
            }
            for (int i = 1; i < full.Notes.Count; i++)
                Assert.GreaterOrEqual(full.Notes[i].Time - full.Notes[i - 1].Time, .5);
        }

        static RiverRide Replay(RideType type, Drum side, string pattern)
        {
            var ride = new RiverRide(type);
            for (int i = 0; i < ride.Notes.Count; i++)
            {
                var note = ride.Notes[i];
                bool choose = note.Time == ride.ChoiceTime;
                bool miss = pattern == "Miss" && !choose || pattern == "Mixed" && i % 3 == 2;
                bool good = pattern == "Good" || pattern == "Mixed" && i % 3 == 1;
                if (!miss)
                {
                    double time = note.Time + (good ? .12 : 0);
                    ride.Strike(note.Drum ?? side, time);
                    ride.Strike(note.Drum ?? side, time + .01); // duplicate hand
                }
                ride.Tick(note.Time + .24);
                Assert.AreEqual(i + 1, ride.Results);
            }
            ride.Tick(ride.Duration - .001);
            Assert.False(ride.Finished);
            ride.Tick(ride.Duration + .017);
            Assert.True(ride.Finished);
            return ride;
        }

        [TestCase("Perfect", 12000, 120, 100)]
        [TestCase("Good", 7200, 120, 100)]
        [TestCase("Miss", 100, 0, 0)]
        [TestCase("Mixed", 6400, 0, 0)]
        public void FullSongHasEqualOutcomes(string pattern, int score, int combo, int spirit)
        {
            foreach (Drum side in new[] { Drum.Left, Drum.Right })
            {
                var ride = Replay(RideType.Song, side, pattern);
                Assert.AreEqual(side == Drum.Left ? Route.Garden : Route.Shrine, ride.Course);
                Assert.False(ride.Defaulted);
                Assert.AreEqual(120, ride.Elapsed);
                Assert.AreEqual(120, ride.Results);
                Assert.AreEqual(score, ride.Score);
                Assert.AreEqual(combo, ride.Combo);
                Assert.AreEqual(spirit, ride.Spirit);
                Assert.AreEqual(pattern == "Mixed" ? 2 : pattern == "Miss" ? 1 : 120, ride.BestCombo);
                Assert.AreEqual(pattern == "Mixed" ? 40 : pattern == "Miss" ? 119 : 0, ride.Misses);
                TestContext.WriteLine($"{ride.Course} {pattern} {ride.Score} / combo {ride.Combo} / spirit {ride.Spirit} / {ride.Elapsed}s");
            }
        }

        [TestCase(RideType.ForkTest)]
        [TestCase(RideType.StraightTest)]
        public void IdenticalTimingOnLeftCenterLeftAndRightCenterRight(RideType type)
        {
            foreach (Drum side in new[] { Drum.Left, Drum.Right })
            {
                var ride = Replay(type, side, "Perfect");
                Assert.AreEqual(type == RideType.StraightTest ? Route.Straight :
                    side == Drum.Left ? Route.Garden : Route.Shrine, ride.Course);
                Assert.AreEqual(3000, ride.Score);
                Assert.AreEqual(30, ride.Combo);
                Assert.AreEqual(100, ride.Spirit);
                Assert.AreEqual(32, ride.Elapsed);
            }
        }

        [TestCase(Drum.Left, Route.Garden, false)]
        [TestCase(Drum.Right, Route.Shrine, false)]
        [TestCase(Drum.Left, Route.Garden, true)]
        [TestCase(Drum.Right, Route.Shrine, true)]
        public void CourseSurvivesMissOrOppositeStroke(Drum side, Route route, bool opposite)
        {
            var ride = new RiverRide(RideType.ForkTest);
            ride.Strike(side, 8.12);
            ride.Tick(8.2);
            Assert.AreEqual(route, ride.Course);
            ride.Strike(Drum.Center, 9);
            if (opposite) ride.Strike(side == Drum.Right ? Drum.Left : Drum.Right, 10);
            ride.Tick(10.3);
            Assert.AreEqual(Grade.Miss, ride.LastGrade);
            Assert.AreEqual(160, ride.Score);
            Assert.AreEqual(0, ride.Combo);
            Assert.AreEqual(0, ride.Spirit);
            Assert.AreEqual(route, ride.Course);
            ride.Tick(32);
            Assert.AreEqual(route, ride.Course);
        }

        [TestCase(-.161, Grade.Miss)]
        [TestCase(-.16, Grade.Good)]
        [TestCase(-.075, Grade.Perfect)]
        [TestCase(.075, Grade.Perfect)]
        [TestCase(.076, Grade.Good)]
        [TestCase(.16, Grade.Good)]
        [TestCase(.161, Grade.Miss)]
        public void ASecondHandAndAWrongDrumCannotEarnExtraPoints(double offset, Grade expected)
        {
            var ride = new RiverRide(RideType.Song);
            ride.Strike(Drum.Right, 1.83);
            ride.Strike(Drum.Center, 2 + offset);
            ride.Strike(Drum.Center, 2 + offset);
            ride.Tick(2.3);
            Assert.AreEqual(1, ride.Results);
            Assert.AreEqual(expected, ride.LastGrade);
        }

        [TestCase(false, Drum.Left)]
        [TestCase(false, Drum.Right)]
        [TestCase(true, Drum.Left)]
        [TestCase(true, Drum.Right)]
        public void MissOrChordLeavesASecondChance(bool chord, Drum first)
        {
            var ride = new RiverRide(RideType.ForkTest);
            if (chord)
            {
                ride.Strike(first, 8);
                ride.Tick(8.01);
                ride.Strike(first == Drum.Left ? Drum.Right : Drum.Left, 8.02);
            }
            ride.Strike(Drum.Center, 9);
            Assert.AreEqual(Route.Undecided, ride.Course);
            ride.Strike(Drum.Right, 10.16);
            ride.Tick(10.21);
            Assert.AreEqual(chord ? 260 : 160, ride.Score);
            Assert.AreEqual(Route.Shrine, ride.Course);
            Assert.False(ride.Defaulted);
        }

        [TestCase(.04267, .03449, Route.Undecided)]
        [TestCase(.04267, .04000, Route.Undecided)]
        [TestCase(.03449, .04267, Route.Garden)]
        public void ControllerIntervalDeterminesTheChordAcrossAudioUpdates(double audioGap, double inputGap, Route expected)
        {
            var ride = new RiverRide(RideType.ForkTest);
            ride.Strike(Drum.Left, 8, 100);
            ride.Tick(8 + audioGap, 100.03);
            Assert.AreEqual(Route.Undecided, ride.Course);
            ride.Strike(Drum.Right, 8 + audioGap, 100 + inputGap);
            ride.Tick(8.3, 100.3);
            Assert.AreEqual(expected, ride.Course);
            Assert.AreEqual(1, ride.Perfects);
            Assert.AreEqual(100, ride.Score);
        }

        [TestCase(7.83, 7.85)]
        [TestCase(7.81, 7.85)]
        [TestCase(8.15, 8.17)]
        public void ChordAcrossEitherEdgeScoresOnceAndLeavesTheChoiceOpen(double first, double second)
        {
            foreach (Drum side in new[] { Drum.Left, Drum.Right })
            {
                var ride = new RiverRide(RideType.ForkTest);
                ride.Strike(side, first);
                ride.Strike(side == Drum.Left ? Drum.Right : Drum.Left, second);
                ride.Tick(8.3);
                Assert.AreEqual(Route.Undecided, ride.Course);
                Assert.IsNull(ride.SelectedSide);
                Assert.AreEqual(1, ride.Goods);
                Assert.AreEqual(60, ride.Score);
                ride.Strike(Drum.Right, 10);
                ride.Tick(10.3);
                Assert.AreEqual(Route.Shrine, ride.Course);
            }
        }

        [TestCase(Drum.Left, 7.809)]
        [TestCase(Drum.Right, 7.83)]
        [TestCase(Drum.Center, 7.83)]
        public void OnlyARecentOppositeStrikeCanCancelAChoice(Drum first, double time)
        {
            var ride = new RiverRide(RideType.ForkTest);
            ride.Strike(first, time);
            ride.Strike(Drum.Right, 7.85);
            ride.Tick(8.3);
            Assert.AreEqual(Route.Shrine, ride.Course);
            Assert.AreEqual(60, ride.Score);
        }

        [Test]
        public void AutomaticRouteWaitsForTheLastControllerInterval()
        {
            var ride = new RiverRide(RideType.ForkTest);
            ride.Strike(Drum.Right, 10.16, 100);
            ride.Tick(10.21, 100.03);
            Assert.AreEqual(Route.Undecided, ride.Course);
            ride.Tick(10.22, 100.05);
            Assert.AreEqual(Route.Shrine, ride.Course);
            Assert.False(ride.Defaulted);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NoUnambiguousSideUsesGardenWithoutExtraPoints(bool chord)
        {
            var ride = new RiverRide(RideType.Song);
            if (chord)
                foreach (int time in new[] { 56, 58 })
                {
                    ride.Strike(Drum.Right, time);
                    ride.Strike(Drum.Left, time);
                }
            ride.Tick(120);
            Assert.AreEqual(120, ride.Results);
            Assert.AreEqual(chord ? 200 : 0, ride.Score);
            Assert.AreEqual(Route.Garden, ride.Course);
            Assert.True(ride.Defaulted);
        }

        [Test]
        public void BothBranchesAreLevelAndTravelExactlyTwoMetresPerSecond()
        {
            var previous = RiverPath.Position(0, Route.Garden);
            for (int i = 1; i <= 1200; i++)
            {
                double t = i * .1;
                var a = RiverPath.Position(t, Route.Garden);
                var b = RiverPath.Position(t, Route.Shrine);
                Assert.AreEqual(a.z, b.z);
                Assert.AreEqual(a.x, -b.x);
                Assert.AreEqual(0, a.y);
                Assert.AreEqual(0, b.y);
                Assert.AreEqual(.2, Vector3.Distance(a, previous), .00004);
                Assert.AreEqual(-a.x, RiverPath.BankOffset(a.z), .00004);
                previous = a;
            }
            Assert.Greater(RiverPath.Position(69, Route.Shrine).x, 5);
            Assert.AreEqual(RiverPath.Position(120, Route.Garden), RiverPath.Position(120, Route.Shrine));
        }

        [Test]
        public void PlaytestKeepsThePlayersIntentSeparateFromActualRoute()
        {
            var survey = new Playtest(Replay(RideType.Song, Drum.Right, "Perfect"));
            foreach (bool? answer in new bool?[] { true, false, null, true, false })
                Assert.False(survey.Answer(answer));
            Assert.True(survey.Answer(true));
            Assert.AreEqual("Garden", survey.intendedRoute);
            Assert.AreEqual("Shrine", survey.routeTaken);
            Assert.AreEqual("No", survey.followedRings);
            Assert.AreEqual("Unsure", survey.understoodChoice);
            Assert.AreEqual("Yes", survey.enjoyedDrumming);
            Assert.AreEqual("No", survey.wantedAnotherRun);
            Assert.AreEqual("Yes", survey.comfortable);
        }
    }
}
