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
            Assert.AreEqual(ScreenLayout.Portrait, LayoutRule.Choose(DevicePlatform.Mobile, 400f, 2340, 1080).Layout);
        }

        [TestCase(1920, 1080)]
        [TestCase(600, 1200)]
        [TestCase(500, 500)]
        public void Desktop_IsAlwaysLandscape_WithNoLock(int width, int height)
        {
            var choice = LayoutRule.Choose(DevicePlatform.Desktop, 1080f, width, height);

            Assert.AreEqual(ScreenLayout.Landscape, choice.Layout);
            Assert.AreEqual(OrientationLock.None, choice.Lock);
        }

        [TestCase(600, 1200, ScreenLayout.Portrait)]
        [TestCase(1920, 1080, ScreenLayout.Landscape)]
        [TestCase(800, 800, ScreenLayout.Landscape)]
        public void Web_FollowsTheWindowShape_WithNoLock(int width, int height, ScreenLayout expected)
        {
            var choice = LayoutRule.Choose(DevicePlatform.Web, 400f, width, height);

            Assert.AreEqual(expected, choice.Layout);
            Assert.AreEqual(OrientationLock.None, choice.Lock);
        }

        [TestCase(600f, 1200f, ScreenLayout.Portrait)]
        [TestCase(1920f, 1080f, ScreenLayout.Landscape)]
        [TestCase(800f, 800f, ScreenLayout.Landscape)]
        public void ForShape_IsPortraitOnlyWhileTallerThanWide(float width, float height, ScreenLayout expected) =>
            Assert.AreEqual(expected, LayoutRule.ForShape(width, height));
    }
}
