namespace StarCartel.Interaction
{
    /// <summary>What the pause menu shows, or that it is closed.</summary>
    public enum PausePage
    {
        Closed,
        Menu,
        Settings,
        ConfirmMainMenu,
        ConfirmQuit,
        HowToPlay,
    }

    /// <summary>Where a confirmed choice of the pause menu leaves the game for.</summary>
    public enum PauseExit
    {
        None,
        MainMenu,
        Quit,
    }

    /// <summary>
    /// The pause menu over a game: which of its pages shows, and so whether the game is paused. Esc (and the Android back
    /// button) opens it and closes it again, stepping back from Settings, How to Play or a confirmation to the menu
    /// first; the pause button opens it. The menu offers Resume, Settings, How to Play, Main Menu and, where the
    /// platform can quit, Quit, the last two asking for confirmation. The game itself is not touched: whoever shows the menu stops the game while <see cref="IsPaused"/>.
    /// </summary>
    public sealed class PauseMenu
    {
        private readonly PlatformCapabilities _platform;
        private PausePage _howToPlayBack = PausePage.Menu;

        public PauseMenu(PlatformCapabilities platform) => _platform = platform;

        /// <summary>Whether the menu offers Quit: only where the game can quit.</summary>
        public bool OffersQuit => _platform.CanQuit;

        public PausePage Page { get; private set; } = PausePage.Closed;

        /// <summary>Whether the menu shows, so nothing in the game may happen.</summary>
        public bool IsPaused => Page != PausePage.Closed;

        /// <summary>Esc or the Android back button: opens the menu, closes it, or steps back to it from a page of its own.</summary>
        public void Back() => Page = Page == PausePage.HowToPlay ? _howToPlayBack
            : Page == PausePage.Menu ? PausePage.Closed : PausePage.Menu;

        /// <summary>The pause button: opens the menu, leaving it as it is when it already shows.</summary>
        public void Open()
        {
            if (!IsPaused) Page = PausePage.Menu;
        }

        public void Resume() => Page = PausePage.Closed;

        public void OpenSettings() => FromMenu(PausePage.Settings);

        public void OpenHowToPlay()
        {
            if (Page != PausePage.Menu) return;
            _howToPlayBack = PausePage.Menu;
            Page = PausePage.HowToPlay;
        }

        /// <summary>Opens How to Play directly from an enlarged card; Back resumes the game.</summary>
        public void OpenHowToPlayFromCard()
        {
            if (Page != PausePage.Closed) return;
            _howToPlayBack = PausePage.Closed;
            Page = PausePage.HowToPlay;
        }

        /// <summary>
        /// Whether Main Menu asks first, because leaving loses a game in progress; false in a Tutorial Game, which has no
        /// progress worth a warning. Quit always asks.
        /// </summary>
        public bool WarnsBeforeLeaving { get; set; } = true;

        /// <summary>
        /// Chooses Main Menu: asks whether to leave and returns none, or when <see cref="WarnsBeforeLeaving"/> is off closes
        /// the menu and returns the exit to the main menu. Ignored unless the menu shows its first page.
        /// </summary>
        public PauseExit ChooseMainMenu()
        {
            if (Page != PausePage.Menu) return PauseExit.None;
            if (WarnsBeforeLeaving)
            {
                Page = PausePage.ConfirmMainMenu;
                return PauseExit.None;
            }
            Page = PausePage.Closed;
            return PauseExit.MainMenu;
        }

        /// <summary>Asks whether to quit the game.</summary>
        public void ChooseQuit()
        {
            if (OffersQuit) FromMenu(PausePage.ConfirmQuit);
        }

        /// <summary>Confirms leaving the game, closing the menu; says where to, or none when nothing waited on confirmation.</summary>
        public PauseExit Confirm()
        {
            var exit = Page == PausePage.ConfirmMainMenu ? PauseExit.MainMenu : Page == PausePage.ConfirmQuit ? PauseExit.Quit : PauseExit.None;
            if (exit != PauseExit.None) Page = PausePage.Closed;
            return exit;
        }

        /// <summary>Stays in the game: back from a confirmation to the menu.</summary>
        public void CancelConfirmation()
        {
            if (Page == PausePage.ConfirmMainMenu || Page == PausePage.ConfirmQuit) Page = PausePage.Menu;
        }

        private void FromMenu(PausePage page)
        {
            if (Page == PausePage.Menu) Page = page;
        }
    }
}
