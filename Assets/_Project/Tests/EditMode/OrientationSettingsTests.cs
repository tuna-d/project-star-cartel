using NUnit.Framework;
using UnityEditor;

namespace StarCartel.Tests
{
    /// <summary>The game screen locks a phone or tablet to the orientation the layout rule gives; the project must not auto-rotate against that.</summary>
    public class OrientationSettingsTests
    {
        [Test]
        public void TheProject_DoesNotAutoRotateToAnyOrientation()
        {
            Assert.AreNotEqual(UIOrientation.AutoRotation, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortraitUpsideDown);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeRight);
        }

        [Test]
        public void TheMenus_StartInLandscape_WhichTheyAreDrawnFor()
        {
            Assert.AreEqual(UIOrientation.LandscapeLeft, PlayerSettings.defaultInterfaceOrientation);
        }
    }
}
