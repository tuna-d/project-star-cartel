using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StarCartel.Tests
{
    public class MusicScreenTests : PlayModeInputFixture
    {
        [Test]
        public void ThePlaylistAndMusicCreditsIncludeAllSuppliedTracksAndSunoPro()
        {
            var table = Resources.Load<AudioCueTable>("AudioCueTable");
            var titles = new[] { "A Minor Pulse — Bassline Mix", "Bass Groove", "Syncopated Bass", "Warm Analog Pads", "Warm Bouncy Bass" };
            CollectionAssert.AreEqual(titles, table.Playlist(MusicTrack.GameLoop).Select(clip => clip.name));
            var credits = Resources.Load<CreditsData>("Credits");
            CollectionAssert.IsSubsetOf(titles.Concat(new[] { "MenuTheme", "VictoryJingle", "Suno Pro" }), credits.entries.Select(entry => entry.item));
            Assert.IsTrue(credits.entries.Where(entry => entry.section == "Music").All(entry => entry.authorOrSource.Contains("Suno Pro") && entry.licence.Contains("https://suno.com/terms")));
        }

        [UnityTest]
        public IEnumerator MenuGameAndReturnRequestTheirMusicWithoutReplacingTheService()
        {
            var service = AudioService.Create(Resources.Load<AudioCueTable>("AudioCueTable"), new Settings(), unlocked: true);
            Object.DontDestroyOnLoad(service.gameObject);
            var previousSetup = GameLaunch.Setup;
            var previousFade = Object.FindFirstObjectByType<ScreenFade>();
            try
            {
                Assert.IsNotNull(service.GetComponent<AudioListener>(), "Music needs a persistent listener across scenes.");
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return null;
                yield return null;
                Assert.IsNotNull(service.PlayingMusic);
                Assert.AreEqual("MenuTheme", service.PlayingMusic.name);
                Assert.AreEqual("Music", service.GetComponentsInChildren<AudioSource>().Single(source => source.clip == service.PlayingMusic).outputAudioMixerGroup.name);
                GameLaunch.StartGame(new GameSetup(2, seed: 7UL));
                yield return null;
                yield return null;
                Assert.AreSame(service, AudioService.Instance);
                Assert.AreEqual("A Minor Pulse — Bassline Mix", service.PlayingMusic.name);
                GameLaunch.ToMainMenu();
                yield return new WaitForSecondsRealtime(1.5f);
                Assert.AreSame(service, AudioService.Instance);
                Assert.AreEqual("MenuTheme", service.PlayingMusic.name);
            }
            finally
            {
                GameLaunch.Setup = previousSetup;
                Object.Destroy(service.gameObject);
                var fade = Object.FindFirstObjectByType<ScreenFade>();
                if (fade != null && fade != previousFade) Object.Destroy(fade.gameObject);
            }
        }
    }
}
