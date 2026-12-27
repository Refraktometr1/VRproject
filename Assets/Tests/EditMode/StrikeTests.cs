using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static UnityEngine.Vector3;

namespace TaikoRush.Tests
{
    public sealed class StrikeTests
    {
        readonly DrumLayout row = new DrumLayout(zero, Quaternion.identity, .365f, .145f);
        StrikeDetector detector;
        double time;

        [SetUp]
        public void Reset()
        {
            detector = new StrikeDetector(.035f);
            time = 0;
        }

        DrumHit? Move(float y, float x = 0, float margin = 0) =>
            detector.SampleTip(Hand.Right, new Vector3(x, y, 0), time += .01, row, margin);

        [Test]
        public void E1_SweepHoldWithdrawAndRepeat()
        {
            var kit = new PracticeKit(.035f, .018f, true);
            kit.SetLayout(row);
            kit.Switch(Mode.Calibration);
            var hits = new List<DrumHit>();
            kit.Hit += hits.Add;
            var counts = new List<int>();
            foreach (float y in new[] { .1f, -.05f, -.05f, .1f, -.05f })
            {
                var grip = new Grip(up * y - forward * .32f, Quaternion.identity);
                kit.Step(time += .01, grip, grip, 0, .32f);
                counts.Add(hits.Count);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 1, 2 }, counts);
            Assert.AreEqual(Hand.Right, hits[0].Hand);
            Assert.AreEqual(Drum.Center, hits[1].Drum);
            Assert.AreNotEqual(hits[0].Id, hits[1].Id);
        }

        [Test]
        public void E2_InterpolatesTimeAndIgnoresUpwardAndSidewaysMovement()
        {
            Move(.04f);
            var hit = Move(-.06f).Value;
            Assert.AreEqual(.014, hit.Time, .000001);
            Assert.AreEqual(10, hit.Speed, .0001);
            Assert.AreEqual(0, hit.Point.y, .00001);
            Assert.IsNull(Move(-.01f, .365f));
            Assert.IsNull(Move(.005f));
            Assert.IsNull(Move(-.01f));
            Assert.IsNull(Move(.1f));
            Assert.IsNotNull(Move(0));
            Assert.IsNull(Move(0));
        }

        [Test]
        public void E3_RotatingGripCanStrikeButTrackingRecoveryCannot()
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.SetLayout(row);
            kit.Switch(Mode.Free);
            var p = new Vector3(0, .05f, -.28f);
            var high = new Grip(p, Quaternion.identity);
            var low = new Grip(p, Quaternion.Euler(30, 0, 0));
            int hits = 0;
            kit.Hit += _ => hits++;
            foreach (Grip grip in new[] { high, low, high, default, low })
                kit.Step(time += .01, default, grip, 0, .32f);
            Assert.AreEqual(1, hits);
            kit.Step(time += .01, default, high, 0, .32f);
            kit.Step(time += .01, default, low, 0, .32f);
            Assert.AreEqual(2, hits);
        }

        [TestCase(0f, true, true)]
        [TestCase(.009f, true, false)]
        [TestCase(.018f, true, false)]
        [TestCase(.019f, false, false)]
        public void E4_PracticeMarginHasAnInclusiveEdge(float extra, bool practice, bool precise)
        {
            float x = .145f + extra;
            Move(.1f, x);
            Assert.AreEqual(practice, Move(-.1f, x, .018f).HasValue);
            Move(.1f, x);
            Assert.AreEqual(precise, Move(-.1f, x).HasValue);
        }

        [TestCase(.14f, Drum.Center)]
        [TestCase(.19f, Drum.Right)]
        [TestCase(.1825f, Drum.Center)]
        public void E5_OverlapSelectsOneNearestDrum(float x, Drum expected)
        {
            Move(.05f, x);
            Assert.AreEqual(expected, Move(-.01f, x, .09f).Value.Drum);
            Assert.IsNull(Move(-.02f, x, .09f));
        }

        [TestCase(0)]
        [TestCase(.365f)]
        public void E6_HandsAreIndependentEvenOnTheSameDrum(float x)
        {
            var kit = new PracticeKit(.035f, .018f);
            kit.SetLayout(row);
            kit.Switch(Mode.Free);
            var hits = new List<DrumHit>();
            kit.Hit += hits.Add;
            Grip At(float dx, float y) => new Grip(new Vector3(dx, y, 0), Quaternion.identity);
            kit.Step(.01, At(-x, .1f), At(x, .05f), 0, 0);
            kit.Step(.02, At(-x, -.05f), At(x, -.1f), 0, 0);
            Assert.AreEqual(2, hits.Count);
            Assert.AreEqual(Hand.Right, hits[0].Hand);
            Assert.AreEqual(Hand.Left, hits[1].Hand);
            kit.Step(.03, At(-x, -.05f), At(x, .1f), 0, 0);
            kit.Step(.04, At(-x, -.05f), At(x, -.1f), 0, 0);
            Assert.AreEqual(3, hits.Count);
        }

        [Test]
        public void E7_RequireStableTrackingAndClampSpacing()
        {
            var calibration = new CalibrationService(.4f, .04f, .34536f);
            Grip head = new Grip(up * 1.65f, Quaternion.Euler(0, 90, 0));
            Grip hand = new Grip(new Vector3(.31f, 1.17f, 0), Quaternion.identity);
            Assert.IsFalse(calibration.Capture(head, default, hand, 0, .145f, out _));
            Assert.IsFalse(calibration.Capture(head, hand, hand, .5, .145f, out _));
            var moved = new Grip(hand.Position + right * .08f, Quaternion.identity);
            Assert.IsFalse(calibration.Capture(head, moved, hand, 1, .145f, out _));
            Assert.IsTrue(calibration.Capture(head, moved, hand, 1.5, .145f, out var layout));
            Assert.AreEqual(.58f, layout.Center.x, .001);
            Assert.AreEqual(1.04f, layout.Center.y, .001);
            var adjusted = calibration.Adjust(layout, new Vector3(-1, .1f, .12f));
            Assert.AreEqual(.35036f, adjusted.Spacing, .00001f);
            Assert.AreEqual(.70f, adjusted.Center.x, .001);
            Assert.AreEqual(1.14f, adjusted.Center.y, .001);
            calibration.Reset();
            Assert.IsFalse(calibration.Capture(head, hand, hand, 2, .145f, out _));
        }

        [Test]
        public void E8_OnlyTheRequestedPairAdvancesTheGuide()
        {
            var check = new ReachCheck();
            Assert.IsFalse(check.Accept(Hand.Right, Drum.Left));
            Assert.IsFalse(check.Accept(Hand.Left, Drum.Right));
            var pairs = new HashSet<(Hand, Drum)>();
            for (int i = 0; i < 6; i++)
            {
                Hand hand = check.ExpectedHand;
                Drum drum = check.ExpectedDrum;
                Assert.IsTrue(pairs.Add((hand, drum)));
                Assert.IsTrue(check.Accept(hand, drum));
                Assert.IsFalse(check.Accept(hand, drum));
            }
            Assert.IsTrue(check.Complete);
            check.Reset();
            Assert.AreEqual(0, check.Progress);
        }

        [TestCase(.10f)]
        [TestCase(.145f)]
        [TestCase(.18f)]
        public void E9_ScaledDrumShellClearsItsNeighborAndTargetMatchesHitRadius(float radius)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TaikoRush/Drum.prefab");
            float width = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            var target = prefab.transform.Find("Reach target");
            var mesh = target.GetComponent<MeshFilter>().sharedMesh;
            var calibration = new CalibrationService(0, .04f, width);
            var head = new Grip(up * 1.6f, Quaternion.identity);
            var hand = new Grip(up + .3f * forward, Quaternion.identity);
            calibration.Capture(head, hand, hand, 0, radius, out _);
            Assert.IsTrue(calibration.Capture(head, hand, hand, .01, radius, out var captured));
            var tight = calibration.Adjust(captured, left);
            Assert.GreaterOrEqual(captured.Spacing, tight.Spacing);
            Assert.AreEqual(width * tight.Scale + .005f, tight.Spacing, .00001f);

            float edge = 0;
            foreach (var vertex in mesh.vertices)
            {
                var point = target.localPosition + target.localRotation * Scale(vertex, target.localScale);
                edge = Mathf.Max(edge, new Vector2(point.x, point.z).magnitude * tight.Scale);
            }
            Assert.AreEqual(radius, edge, .000001f);
            DrumHit? Swing(float x)
            {
                var point = tight.Center + right * x;
                detector.SampleTip(Hand.Left, point + up * .1f, time += .01, tight, 0);
                return detector.SampleTip(Hand.Left, point - up * .1f, time += .01, tight, 0);
            }
            Assert.AreEqual(Drum.Center, Swing(edge).Value.Drum);
            Assert.IsNull(Swing(edge + .001f));
        }
    }
}
