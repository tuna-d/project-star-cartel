using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary>
    /// Turns Tips off for every PlayMode test, which would otherwise find a Tip over the screen or not depending on which Tips the
    /// Editor's PlayerPrefs have already seen, and marks the Tutorial Game as offered, whose first-launch offer would otherwise
    /// cover the main menu; the tests of the Tips and of the offer switch them on themselves. The player's own settings are put
    /// back afterwards. The Action Summary also starts off so it does not cover other controls during tests.
    /// </summary>
    [SetUpFixture]
    public class TipsOffForPlayModeTests
    {
        private bool _tipsOn;
        private bool _actionSummaryOn;
        private Tip[] _seen;
        private bool _tutorialOffered;

        [OneTimeSetUp]
        public void TurnTipsOff()
        {
            var tips = GameLaunch.Settings.Tips;
            _tipsOn = tips.On;
            _seen = tips.Seen.ToArray();
            tips.On = false;
            _actionSummaryOn = GameLaunch.Settings.ActionSummaryOn;
            GameLaunch.Settings.ActionSummaryOn = false;
            _tutorialOffered = GameLaunch.Settings.TutorialOffered;
            GameLaunch.Settings.TutorialOffered = true;
        }

        [OneTimeTearDown]
        public void PutTipsBack()
        {
            var tips = GameLaunch.Settings.Tips;
            tips.On = _tipsOn;
            GameLaunch.Settings.ActionSummaryOn = _actionSummaryOn;
            tips.Reset();
            foreach (var tip in _seen) tips.MarkSeen(tip);
            GameLaunch.Settings.TutorialOffered = _tutorialOffered;
            GameLaunch.SaveSettings();
        }
    }
}
