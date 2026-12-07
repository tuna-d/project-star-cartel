using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    public class LayoutRuleTests
    {
        [TestCase(360f)]
        [TestCase(411f)]
        [TestCase(599.9f)]
        public void MobileUnder600Dp_IsAPhone_PortraitAndLockedToPortrait(float shorterSideDp)
        {
            var choice = LayoutRule.Choose(DevicePlatform.Mobile, shorterSideDp, 1080, 2340);

            Assert.AreEqual(ScreenLayout.Portrait, choice.Layout);
            Assert.AreEqual(OrientationLock.Portrait, choice.Lock);
        }

        [TestCase(600f)]
        [TestCase(800f)]
        public void MobileAt600DpOrMore_IsATablet_LandscapeAndLockedToLandscape(float shorterSideDp)
        {
            var choice = LayoutRule.Choose(DevicePlatform.Mobile, shorterSideDp, 2560, 1600);

            Assert.AreEqual(ScreenLayout.Landscape, choice.Layout);
            Assert.AreEqual(OrientationLock.Landscape, choice.Lock);
        }

        [Test]
        public void APhoneKeepsItsLayoutWhateverTheWindowShape()
        {
            var choice = LayoutRule.Choose(DevicePlatform.Mobile, 400f, 2340, 1080);
            Assert.AreEqual(ScreenLayout.Portrait, choice.Layout);
            Assert.AreEqual(OrientationLock.Portrait, choice.Lock);
        }

        [Test]
        public void ATabletKeepsItsLayoutWhateverTheWindowShape()
        {
            var choice = LayoutRule.Choose(DevicePlatform.Mobile, 800f, 1600, 2560);
            Assert.AreEqual(ScreenLayout.Landscape, choice.Layout);
            Assert.AreEqual(OrientationLock.Landscape, choice.Lock);
        }

        [TestCase(552, 900, ScreenLayout.Portrait)]
        [TestCase(483, 900, ScreenLayout.Portrait)]
        [TestCase(900, 1000, ScreenLayout.Landscape)]
        [TestCase(1600, 900, ScreenLayout.Landscape)]
        [TestCase(1920, 1080, ScreenLayout.Landscape)]
        [TestCase(800, 800, ScreenLayout.Landscape)]
        [TestCase(600, 899, ScreenLayout.Landscape)]
        [TestCase(600, 900, ScreenLayout.Portrait)]
        [TestCase(600, 901, ScreenLayout.Portrait)]
        public void DesktopAndWeb_ArePortraitAtOneAndAHalfTimesAsTallAsWide_WithNoLock(int width, int height, ScreenLayout expected)
        {
            foreach (var platform in new[] { DevicePlatform.Desktop, DevicePlatform.Web })
            {
                var choice = LayoutRule.Choose(platform, 400f, width, height);
                Assert.AreEqual(expected, choice.Layout, platform.ToString());
                Assert.AreEqual(OrientationLock.None, choice.Lock, platform.ToString());
            }
        }

        [TestCase(600f, 1200f, ScreenLayout.Portrait)]
        [TestCase(1920f, 1080f, ScreenLayout.Landscape)]
        [TestCase(800f, 800f, ScreenLayout.Landscape)]
        [TestCase(800f, 1000f, ScreenLayout.Portrait)]
        public void ForShape_IsPortraitOnlyWhileTallerThanWide(float width, float height, ScreenLayout expected) =>
            Assert.AreEqual(expected, LayoutRule.ForShape(width, height));

        [TestCase(552, 900)]
        [TestCase(483, 900)]
        [TestCase(900, 1000)]
        [TestCase(1600, 900)]
        [TestCase(800, 800)]
        [TestCase(600, 899)]
        [TestCase(600, 900)]
        [TestCase(600, 901)]
        [TestCase(720, 1080)]
        [TestCase(720, 1079)]
        public void ForGameShape_AgreesWithTheLayoutAComputerChooses_OnEveryWindowShape(int width, int height)
        {
            var chosen = LayoutRule.Choose(DevicePlatform.Desktop, 400f, width, height).Layout;

            Assert.AreEqual(chosen, LayoutRule.ForGameShape(width, height));
        }

        [Test]
        public void TheGameIsPortraitFromTheNamedAspect_NotFromBeingTallerThanWide()
        {
            const float width = 1000f;
            Assert.AreEqual(ScreenLayout.Landscape, LayoutRule.ForGameShape(width, width * LayoutRule.PortraitMinAspect - 1f));
            Assert.AreEqual(ScreenLayout.Portrait, LayoutRule.ForGameShape(width, width * LayoutRule.PortraitMinAspect));
        }
    }
}