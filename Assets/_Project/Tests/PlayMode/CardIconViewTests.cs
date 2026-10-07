using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    public class CardIconViewTests : PlayModeInputFixture
    {
        [UnityTest]
        public IEnumerator SystemInvasion_SimplifiesItsTrailsWhenShrunk_AndRestoresThemWhenEnlarged()
        {
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            var zoom = Object.FindFirstObjectByType<CardZoom>();
            var canvas = zoom.GetComponentInParent<Canvas>().rootCanvas;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var originalScale = canvas.scaleFactor;
            var scalerEnabled = scaler.enabled;
            scaler.enabled = false;
            canvas.scaleFactor = 1f;
            var definition = DeckFactory.CreateDeck().First(d => d.Id == "action.system-invasion");
            var card = zoom.Create(zoom.transform, definition);
            try
            {
                yield return null;
                var icon = card.GetComponentsInChildren<Image>().Single(i => i.name == "Icon");
                Assert.AreEqual("SystemInvasion", icon.sprite.name, "Enlarged card");

                card.transform.localScale = Vector3.one * 0.3f;
                yield return null;
                yield return null;
                Assert.AreEqual("SystemInvasionSmall", icon.sprite.name, "Small card");

                card.transform.localScale = Vector3.one;
                yield return null;
                yield return null;
                Assert.AreEqual("SystemInvasion", icon.sprite.name, "Enlarged again");
            }
            finally
            {
                Object.Destroy(card.gameObject);
                scaler.enabled = scalerEnabled;
                canvas.scaleFactor = originalScale;
            }
        }
    }
}
