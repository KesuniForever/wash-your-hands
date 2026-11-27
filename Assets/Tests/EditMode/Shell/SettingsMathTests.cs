using NUnit.Framework;

namespace WashYourHands.Shell.Tests
{
    /// <summary>Tests for the settings maths (design/ux/main-menu-settings.md §5.5).</summary>
    public class SettingsMathTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void SliderToDb_Full_IsZeroDb()
        {
            Assert.That(SettingsMath.SliderToDb(100f), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void SliderToDb_Half_IsMinusSixDb()
        {
            Assert.That(SettingsMath.SliderToDb(50f), Is.EqualTo(-6.0206f).Within(Tolerance));
        }

        [Test]
        public void SliderToDb_Zero_IsSilentAndOff()
        {
            Assert.That(SettingsMath.SliderToDb(0f), Is.EqualTo(-80f));
            Assert.That(SettingsMath.IsOff(0), Is.True);
            Assert.That(SettingsMath.IsOff(5), Is.False);
        }

        [Test]
        public void SliderToLinear_FollowsTheDbCurve()
        {
            Assert.That(SettingsMath.SliderToLinear(80f), Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(SettingsMath.SliderToLinear(0f), Is.EqualTo(0f));
            Assert.That(SettingsMath.SliderToLinear(100f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void SliderToEv_MapsZeroFiftyHundred()
        {
            Assert.That(SettingsMath.SliderToEv(0, 0, 100, 1f), Is.EqualTo(-1f).Within(Tolerance));
            Assert.That(SettingsMath.SliderToEv(50, 0, 100, 1f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(SettingsMath.SliderToEv(100, 0, 100, 1f), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(SettingsMath.SliderToEv(75, 0, 100, 1f), Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void SliderToEv_OutOfRange_Clamps()
        {
            Assert.That(SettingsMath.SliderToEv(140, 0, 100, 1f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void EvToSlider_RoundTrips()
        {
            Assert.That(SettingsMath.EvToSlider(0f, 0, 100, 5, 1f), Is.EqualTo(50));
            Assert.That(SettingsMath.EvToSlider(-1f, 0, 100, 5, 1f), Is.EqualTo(0));
            Assert.That(SettingsMath.EvToSlider(0.3f, 0, 100, 5, 1f), Is.EqualTo(65));
        }

        [Test]
        public void Snap_RoundsToNearestStepAndClamps()
        {
            Assert.That(SettingsMath.Snap(52, 0, 100, 5), Is.EqualTo(50));
            Assert.That(SettingsMath.Snap(53, 0, 100, 5), Is.EqualTo(55));
            Assert.That(SettingsMath.Snap(-10, 0, 100, 5), Is.EqualTo(0));
            Assert.That(SettingsMath.Snap(130, 65, 100, 5), Is.EqualTo(100));
            Assert.That(SettingsMath.Snap(40, 65, 100, 5), Is.EqualTo(65));
        }

        [Test]
        public void StepBy_MovesOneStepAndStopsAtTheEnds()
        {
            Assert.That(SettingsMath.StepBy(50, 1, 0, 100, 5), Is.EqualTo(55));
            Assert.That(SettingsMath.StepBy(50, -1, 0, 100, 5), Is.EqualTo(45));
            Assert.That(SettingsMath.StepBy(100, 1, 0, 100, 5), Is.EqualTo(100));
            Assert.That(SettingsMath.StepBy(1, -1, 1, 30, 1), Is.EqualTo(1));
        }

        [Test]
        public void FromFraction_SnapsTrackClicks()
        {
            Assert.That(SettingsMath.FromFraction(0.51f, 0, 100, 5), Is.EqualTo(50));
            Assert.That(SettingsMath.FromFraction(1.5f, 0, 100, 5), Is.EqualTo(100));
            Assert.That(SettingsMath.FromFraction(-0.2f, 1, 30, 1), Is.EqualTo(1));
        }

        [Test]
        public void SliderRange_DelegatesToTheMaths()
        {
            var range = new SliderRange(65, 100, 5);
            Assert.That(range.Snap(77), Is.EqualTo(75));
            Assert.That(range.StepBy(75, -1), Is.EqualTo(70));
            Assert.That(range.Fraction(65), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void CameraShakeMultiplier_OnReducedOff()
        {
            Assert.That(SettingsMath.CameraShakeMultiplier(CameraShakeMode.On, 0.4f), Is.EqualTo(1f));
            Assert.That(SettingsMath.CameraShakeMultiplier(CameraShakeMode.Reduced, 0.4f), Is.EqualTo(0.4f).Within(Tolerance));
            Assert.That(SettingsMath.CameraShakeMultiplier(CameraShakeMode.Off, 0.4f), Is.EqualTo(0f));
        }

        [Test]
        public void SubtitleSizePx_SmallMediumLarge()
        {
            Assert.That(SettingsMath.SubtitleSizePx(SubtitleSize.Small, 32, 40, 48), Is.EqualTo(32));
            Assert.That(SettingsMath.SubtitleSizePx(SubtitleSize.Medium, 32, 40, 48), Is.EqualTo(40));
            Assert.That(SettingsMath.SubtitleSizePx(SubtitleSize.Large, 32, 40, 48), Is.EqualTo(48));
        }

        [Test]
        public void SensitivityMultiplier_IsValueOverTen()
        {
            Assert.That(SettingsMath.SensitivityMultiplier(10, 10f), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(SettingsMath.SensitivityMultiplier(1, 10f), Is.EqualTo(0.1f).Within(Tolerance));
            Assert.That(SettingsMath.SensitivityMultiplier(30, 10f), Is.EqualTo(3f).Within(Tolerance));
        }

        [Test]
        public void OpacityFromPercent_KeepsTheFloor()
        {
            Assert.That(SettingsMath.OpacityFromPercent(75, 65), Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(SettingsMath.OpacityFromPercent(60, 65), Is.EqualTo(0.65f).Within(Tolerance));
        }

        [Test]
        public void SwatchLevel_ScalesByTwoToTheEv()
        {
            Assert.That(SettingsMath.SwatchLevel(12f, 0f), Is.EqualTo(12f).Within(Tolerance));
            Assert.That(SettingsMath.SwatchLevel(12f, 1f), Is.EqualTo(24f).Within(Tolerance));
            Assert.That(SettingsMath.SwatchLevel(24f, -1f), Is.EqualTo(12f).Within(Tolerance));
        }

        [Test]
        public void SecondsLeft_RoundsUpAndNeverGoesNegative()
        {
            Assert.That(SettingsMath.SecondsLeft(0.0, 15.0), Is.EqualTo(15));
            Assert.That(SettingsMath.SecondsLeft(0.2, 15.0), Is.EqualTo(15));
            Assert.That(SettingsMath.SecondsLeft(14.5, 15.0), Is.EqualTo(1));
            Assert.That(SettingsMath.SecondsLeft(20.0, 15.0), Is.EqualTo(0));
        }

        [Test]
        public void Cycle_WrapsBothWays()
        {
            Assert.That(SettingsMath.Cycle(2, 1, 3), Is.EqualTo(0));
            Assert.That(SettingsMath.Cycle(0, -1, 3), Is.EqualTo(2));
        }
    }
}
