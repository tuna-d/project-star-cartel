using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The game screen draws real surfaces: a starfield table, glass panels and the designed card back on the draw pile.</summary>
    public class GameScreenSurfacesTests : PlayModeInputFixture
    {
        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator Table_IsASpaceBackdropWithStars_NotAFlatFill()
        {
            yield return Open();
            var table = Object.FindObjectsByType<TableSurface>(FindObjectsSortMode.None).Single();
            var space = table.transform.Find("Space").GetComponent<Image>();
            Assert.AreSame(Surfaces.Table, space.sprite);
            Assert.AreSame(Surfaces.Stars, table.transform.Find("Stars near").GetComponent<RawImage>().texture);
            Assert.AreSame(Surfaces.Stars, table.transform.Find("Stars far").GetComponent<RawImage>().texture);
        }

        [UnityTest]
        public IEnumerator Panels_AreGlass()
        {
            yield return Open();
            var middle = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).First(i => i.name == "Middle");
            Assert.AreSame(Surfaces.Glass, middle.sprite);
            Assert.AreEqual(Image.Type.Sliced, middle.type);
        }

        [UnityTest]
        public IEnumerator DrawPile_ShowsTheDesignedCardBack()
        {
            yield return Open();
            var backs = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Where(i => i.name == "Card back").ToArray();
            Assert.IsNotEmpty(backs);
            Assert.IsTrue(backs.All(b => b.sprite == Surfaces.CardBack));
        }

        private static IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
        }
    }
}
