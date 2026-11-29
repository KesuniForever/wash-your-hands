using NUnit.Framework;
using UnityEngine;

namespace WashYourHands.World.Tests
{
    /// <summary>Tests for props held in a hand: the attendant's broom and the handover pen in the intro (Khelda, 28 Nov 2026).</summary>
    public class PropHoldTests
    {
        private const float Eps = 1e-4f;

        // Broom: from the pivot, the handle reaches 0.45 m up to its top end; a fist keeps 0.05 m below it.
        private const float TopReach = 0.45f;
        private const float Margin = 0.05f;
        private const float MaxSlide = 0.45f;

        [Test]
        public void BroomSlide_GroundReachable_KeepsTheGroundSlide()
        {
            Assert.That(PropHold.BroomSlide(-0.1f, 0.15f, TopReach, Margin, MaxSlide), Is.EqualTo(-0.1f).Within(Eps));
        }

        [Test]
        public void BroomSlide_TopFistPastTheTopEnd_TheHandsWin()
        {
            // 28 Nov: the left fist sat 0.37 m above the old handle's top end. The slide that keeps it on the handle is 0.15 - 0.40.
            Assert.That(PropHold.BroomSlide(-0.4f, 0.15f, TopReach, Margin, MaxSlide), Is.EqualTo(-0.25f).Within(Eps));
        }

        [Test]
        public void BroomSlide_AboveTheMost_StopsThere()
        {
            Assert.That(PropHold.BroomSlide(0.8f, 0f, TopReach, Margin, MaxSlide), Is.EqualTo(MaxSlide).Within(Eps));
        }

        [Test]
        public void BroomSlide_HandsNeedMoreThanTheMost_TheHandsWin()
        {
            Assert.That(PropHold.BroomSlide(-1f, 1f, TopReach, Margin, MaxSlide), Is.EqualTo(0.6f).Within(Eps));
        }

        // Pen: 14 cm long with its pivot in the middle; the fingers pinch it 2 cm from the tip.
        // The test hand holds a ring of thumb and index 1 cm across, flat (in x and z) around RingCentre;
        // the web of the hand is on its -z edge and the pinch on its +z edge.
        private const float HalfLength = 0.07f;
        private const float GripFromTip = 0.02f;
        private static readonly Vector3 RingCentre = new Vector3(1f, 2f, 3f);
        private static readonly Vector3 Pinch = RingCentre + new Vector3(0f, 0f, 0.01f);
        private static readonly Vector3 Web = RingCentre + new Vector3(0f, 0f, -0.01f);
        private static readonly float Diagonal = Mathf.Sqrt(0.5f);

        private static Vector3[] FlatRing(bool reversed)
        {
            var ring = new Vector3[6];
            for (int i = 0; i < ring.Length; i++)
            {
                float a = i / (float)ring.Length * Mathf.PI * 2f;
                ring[reversed ? ring.Length - 1 - i : i] = RingCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.01f;
            }

            return ring;
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Eps), $"expected {expected:F4}, got {actual:F4}");
        }

        [Test]
        public void PenInRing_GripPointSitsAtThePinch()
        {
            PropHold.PenInRing(FlatRing(false), Pinch, Web, Vector3.down, GripFromTip, HalfLength, out Vector3 centre, out Vector3 tip);
            Vector3 tipEnd = centre + tip * HalfLength;
            AssertNear(Pinch, tipEnd - tip * GripFromTip);
        }

        [Test]
        public void PenInRing_LeansHalfwayBetweenTheRingAxisAndTheWebToPinchLine()
        {
            // Through the ring alone the pen would stand straight down; along the web-to-pinch line alone it
            // would lie flat through the palm. Halfway, it rises over the web.
            PropHold.PenInRing(FlatRing(false), Pinch, Web, Vector3.down, GripFromTip, HalfLength, out _, out Vector3 tip);
            AssertNear(new Vector3(0f, -Diagonal, Diagonal), tip);
        }

        [Test]
        public void PenInRing_RingWoundTheOtherWay_SameTip()
        {
            PropHold.PenInRing(FlatRing(true), Pinch, Web, Vector3.down, GripFromTip, HalfLength, out _, out Vector3 tip);
            AssertNear(new Vector3(0f, -Diagonal, Diagonal), tip);
        }

        [Test]
        public void PenInRing_HintUp_TipRises()
        {
            PropHold.PenInRing(FlatRing(false), Pinch, Web, Vector3.up, GripFromTip, HalfLength, out _, out Vector3 tip);
            AssertNear(new Vector3(0f, Diagonal, Diagonal), tip);
        }

        [Test]
        public void PenInRing_RingWithoutArea_TheHintStandsInForItsAxis()
        {
            var line = new[] { RingCentre, RingCentre + Vector3.right * 0.01f, RingCentre + Vector3.right * 0.02f };
            PropHold.PenInRing(line, Pinch, Web, Vector3.down * 3f, GripFromTip, HalfLength, out _, out Vector3 tip);
            AssertNear(new Vector3(0f, -Diagonal, Diagonal), tip);
        }

        [Test]
        public void PenInRing_PinchOnTheWeb_FollowsTheRingAxis()
        {
            PropHold.PenInRing(FlatRing(false), Pinch, Pinch, Vector3.down, GripFromTip, HalfLength, out _, out Vector3 tip);
            AssertNear(Vector3.down, tip);
        }
    }
}
