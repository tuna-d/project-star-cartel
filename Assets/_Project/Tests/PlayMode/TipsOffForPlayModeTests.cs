using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary>
    /// Turns Tips off for every PlayMode test, which would otherwise find a Tip over the screen or not depending on which Tips the
    /// Editor's PlayerPrefs have already seen; the tests of the Tips switch them on themselves. The player's own setting is put
    /// back afterwards.
    /// </summary>
    [SetUpFixture]
    public class TipsOffForPlayModeTests
    {
        private bool _tipsOn;
        private Tip[] _seen;

        [OneTimeSetUp]
        public void TurnTipsOff()
        {
            var tips = GameLaunch.Settings.Tips;
            _tipsOn = tips.On;
            _seen = tips.Seen.ToArray();
            tips.On = false;
        }

        [OneTimeTearDown]
        public void PutTipsBack()
        {
            var tips = GameLaunch.Settings.Tips;
            tips.On = _tipsOn;
            tips.Reset();
            foreach (var tip in _seen) tips.MarkSeen(tip);
            GameLaunch.SaveSettings();
        }
    }
}
