using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The pause menu: Esc (or the Android back button) and the pause button open it, Esc closes it, and leaving the game
    /// for the main menu or quitting asks for confirmation first.
    /// </summary>
    public class PauseMenuTests
    {
        [Test]
        public void HowToPlay_FromAnEnlargedCard_PausesAndBackReturnsStraightToTheGame()
        {
            var menu = new PauseMenu();
            menu.OpenHowToPlayFromCard();
            Assert.AreEqual(PausePage.HowToPlay, menu.Page);
            Assert.IsTrue(menu.IsPaused);
            menu.Back();
            Assert.AreEqual(PausePage.Closed, menu.Page);
            Assert.IsFalse(menu.IsPaused);

            menu.Open();
            menu.OpenHowToPlay();
            menu.Back();
            Assert.AreEqual(PausePage.Menu, menu.Page, "A later opening from the menu returns to the menu.");
        }
        [Test]
        public void AtFirst_TheGameIsNotPaused()
        {
            var menu = new PauseMenu();

            Assert.AreEqual(PausePage.Closed, menu.Page);
            Assert.IsFalse(menu.IsPaused);
        }

        [Test]
        public void Back_OpensTheMenu_AndBackAgainClosesIt()
        {
            var menu = new PauseMenu();

            menu.Back();
            Assert.AreEqual(PausePage.Menu, menu.Page);
            Assert.IsTrue(menu.IsPaused);

            menu.Back();
            Assert.AreEqual(PausePage.Closed, menu.Page);
            Assert.IsFalse(menu.IsPaused);
        }

        [Test]
        public void ThePauseButton_OpensTheMenu_AndLeavesAnOpenMenuAsItIs()
        {
            var menu = new PauseMenu();

            menu.Open();
            Assert.AreEqual(PausePage.Menu, menu.Page);

            menu.OpenSettings();
            menu.Open();
            Assert.AreEqual(PausePage.Settings, menu.Page);
        }

        [Test]
        public void Resume_ClosesTheMenu()
        {
            var menu = new PauseMenu();
            menu.Open();

            menu.Resume();

            Assert.IsFalse(menu.IsPaused);
        }

        [Test]
        public void Settings_OpenFromTheMenu_AndBackReturnsToIt()
        {
            var menu = new PauseMenu();
            menu.Open();

            menu.OpenSettings();
            Assert.AreEqual(PausePage.Settings, menu.Page);
            Assert.IsTrue(menu.IsPaused);

            menu.Back();
            Assert.AreEqual(PausePage.Menu, menu.Page);
        }

        [Test]
        public void HowToPlay_OpensFromTheMenu_AndBackReturnsToItBeforeResuming()
        {
            var menu = new PauseMenu();
            menu.Open();

            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.HowToPlay, menu.Page);
            Assert.IsTrue(menu.IsPaused);

            menu.Back();
            Assert.AreEqual(PausePage.Menu, menu.Page);
            Assert.IsTrue(menu.IsPaused);

            menu.Back();
            Assert.IsFalse(menu.IsPaused);
        }

        [Test]
        public void HowToPlay_DoesNothing_WhileClosedOrOnAnotherPage()
        {
            var menu = new PauseMenu();
            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.Closed, menu.Page);

            menu.Open();
            menu.OpenSettings();
            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.Settings, menu.Page);

            menu.Back();
            menu.ChooseMainMenu();
            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.ConfirmMainMenu, menu.Page);

            menu.Back();
            menu.ChooseQuit();
            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.ConfirmQuit, menu.Page);

            menu.Back();
            menu.OpenHowToPlay();
            menu.OpenSettings();
            menu.ChooseMainMenu();
            menu.ChooseQuit();
            menu.OpenHowToPlay();
            Assert.AreEqual(PausePage.HowToPlay, menu.Page);
        }

        [Test]
        public void MainMenu_AsksForConfirmation_BeforeLeaving()
        {
            var menu = new PauseMenu();
            menu.Open();

            menu.ChooseMainMenu();

            Assert.AreEqual(PausePage.ConfirmMainMenu, menu.Page);
            Assert.IsTrue(menu.IsPaused, "The game stays paused while the player decides.");
            Assert.AreEqual(PauseExit.MainMenu, menu.Confirm());
            Assert.IsFalse(menu.IsPaused);
        }

        [Test]
        public void Quit_AsksForConfirmation_BeforeQuitting()
        {
            var menu = new PauseMenu();
            menu.Open();

            menu.ChooseQuit();

            Assert.AreEqual(PausePage.ConfirmQuit, menu.Page);
            Assert.AreEqual(PauseExit.Quit, menu.Confirm());
        }

        [Test]
        public void Cancelling_AConfirmation_ReturnsToTheMenu()
        {
            var menu = new PauseMenu();
            menu.Open();
            menu.ChooseQuit();

            menu.CancelConfirmation();

            Assert.AreEqual(PausePage.Menu, menu.Page);
        }

        [Test]
        public void Back_FromAConfirmation_ReturnsToTheMenu()
        {
            var menu = new PauseMenu();
            menu.Open();
            menu.ChooseMainMenu();

            menu.Back();

            Assert.AreEqual(PausePage.Menu, menu.Page);
        }

        [Test]
        public void Confirm_WithNothingToConfirm_LeavesNothing()
        {
            var menu = new PauseMenu();
            menu.Open();

            Assert.AreEqual(PauseExit.None, menu.Confirm());
            Assert.AreEqual(PausePage.Menu, menu.Page);
        }

        [Test]
        public void TheMenusChoices_DoNothing_WhileItIsClosed()
        {
            var menu = new PauseMenu();

            menu.OpenSettings();
            menu.ChooseMainMenu();
            menu.ChooseQuit();

            Assert.AreEqual(PausePage.Closed, menu.Page);
            Assert.AreEqual(PauseExit.None, menu.Confirm());
        }
    }
}
