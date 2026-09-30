using System;
using StarCartel.Interaction;
using UnityEngine.SceneManagement;

namespace StarCartel.Presentation
{
    /// <summary>Carries the <see cref="GameSetup"/> from the MainMenu scene to the Game scene, and moves between the two.</summary>
    public static class GameLaunch
    {
        public const string MainMenuScene = "MainMenu";
        public const string GameScene = "Game";

        /// <summary>The setup of the game last started from the main menu, or null before one was; the menu opens with it.</summary>
        public static GameSetup Setup { get; private set; }

        /// <summary>A seed for a game shuffled anew.</summary>
        public static ulong RandomSeed() => (ulong)DateTime.Now.Ticks;

        public static void StartGame(GameSetup setup)
        {
            Setup = setup;
            SceneManager.LoadScene(GameScene);
        }

        public static void ToMainMenu() => SceneManager.LoadScene(MainMenuScene);
    }
}
