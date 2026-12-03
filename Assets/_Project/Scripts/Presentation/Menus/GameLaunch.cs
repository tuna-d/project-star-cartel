using System;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Carries the <see cref="GameSetup"/> from the MainMenu scene to the Game scene, and moves between the two; holds the
    /// player's <see cref="Interaction.Settings"/>, applying their display settings when the game starts.
    /// </summary>
    public static class GameLaunch
    {
        public const string SplashScene = "Splash";
        public const string MainMenuScene = "MainMenu";
        public const string GameScene = "Game";

        private static readonly ISettingsStore SettingsStore = new PlayerPrefsSettingsStore();
        private static Settings _settings;

        /// <summary>The last real match setup, or null before one was played; the menu opens with it.</summary>
        public static GameSetup Setup { get; internal set; }

        private static GameSetup _tutorialSetup;

        internal static GameSetup TakeGameSetup()
        {
            var setup = _tutorialSetup ?? Setup;
            _tutorialSetup = null;
            return setup;
        }

        private static PlatformCapabilities? _capabilities;

        /// <summary>What the platform lets the player do, decided once from the platform the game runs on.</summary>
        public static PlatformCapabilities Capabilities
        {
            get => _capabilities ??= Application.platform == RuntimePlatform.WebGLPlayer ? PlatformCapabilities.Web
                : Application.isMobilePlatform ? PlatformCapabilities.Mobile : PlatformCapabilities.Windows;
            internal set => _capabilities = value;
        }

        private static IThinkingSignal _thinkingSignal;

        /// <summary>Tells the page an AI Player is thinking in the browser; does nothing anywhere else.</summary>
        public static IThinkingSignal ThinkingSignal
        {
            get => _thinkingSignal ??= Application.platform == RuntimePlatform.WebGLPlayer
                ? (IThinkingSignal)new WebThinkingSignal() : new NoThinkingSignal();
            internal set => _thinkingSignal = value;
        }

        /// <summary>The player's settings, loaded from PlayerPrefs the first time they are asked for.</summary>
        public static Settings Settings => _settings ??= Settings.Load(SettingsStore);

        /// <summary>Writes the player's settings out to PlayerPrefs, after the Settings screen changed them.</summary>
        public static void SaveSettings() => Settings.Save(SettingsStore);

        /// <summary>Makes the card illustrations drift and glint, or hold still, as Reduce Motion says.</summary>
        public static void ApplyMotionSettings() => CardIllustration.MotionEnabled = !Settings.ReduceMotion;

        /// <summary>Draws interface texts at the Text Size the settings say; screens drawn before notice the change through <see cref="Tokens.Type.ScaleVersion"/>.</summary>
        public static void ApplyTextSettings() => Tokens.Type.SetUserScale(Settings.TextScale);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyDisplaySettings()
        {
            ApplyMotionSettings();
            ApplyTextSettings();
            // The editor's Game view keeps its own size. A browser refuses fullscreen without a user gesture, so there it
            // changes only when the player chooses it in Settings; start-up applies only where a resolution can be chosen.
            if (!Application.isEditor && Capabilities.CanChooseResolution) DisplaySettings.Apply(Settings, Capabilities);
        }

        /// <summary>A seed for a game shuffled anew.</summary>
        public static ulong RandomSeed() => (ulong)DateTime.Now.Ticks;

        /// <summary>Opens the Game scene with <paramref name="setup"/> at once, remembering its first Human Player's name.</summary>
        public static void StartGame(GameSetup setup)
        {
            Remember(setup);
            SceneManager.LoadScene(GameScene);
        }

        private static void Remember(GameSetup setup)
        {
            _tutorialSetup = setup.IsTutorialGame ? setup : null;
            if (!setup.IsTutorialGame) Setup = setup;
            Settings.RememberPlayerName(setup);
            Settings.Save(SettingsStore);
        }

        /// <summary>Opens the Game scene with <paramref name="setup"/> as <see cref="StartGame"/> does, fading the main menu out and the game in.</summary>
        public static void FadeToGame(GameSetup setup)
        {
            Remember(setup);
            ScreenFade.Load(GameScene);
        }

        /// <summary>Leaves the game for the main menu, fading one out and the other in.</summary>
        public static void ToMainMenu() => ScreenFade.Load(MainMenuScene);
    }
}
