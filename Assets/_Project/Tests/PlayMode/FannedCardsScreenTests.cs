using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// Cards drawn overlapping (the winner screen's Complete Systems, the Vault, the Played Pile, the Table) show their name
    /// plate at the top, where it is not covered; a small card of a Comm Pod is drawn by the same card rules.
    /// </summary>
    public class FannedCardsScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        private static ScreenModel WinnerScreenModel()
        {
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            return HotSeatSession.Start(won, openHands: true).Screen;
        }

        [UnityTest]
        public IEnumerator TheWinnerScreensCompleteSystems_ShowEveryCardsNamePlateOnTop_AndLeaveRoomForTheBadgeUnderIt()
        {
            yield return Open();
            _renderer.Render(WinnerScreenModel(), false);
            yield return null;

            var labels = _renderer.OverlayArea.GetComponentsInChildren<TMP_Text>();
            Assert.IsFalse(labels.Any(t => t.text.Contains("+S") || t.text.Contains("+C")));
            var station = _renderer.OverlayArea.GetComponentsInChildren<Image>().Single(i => i.name == "Space Station icon");
            Assert.IsNotNull(station.sprite, "The winner's Space Station uses its existing card icon.");

            var cards = _renderer.OverlayArea.GetComponentsInChildren<CardView>().ToList();
            Assert.Greater(cards.Count, 1);
            foreach (var card in cards) Assert.IsTrue(card.PlateOnTop, card.name);

            // Each card lies far enough below the one before to show its plate and the badge under it.
            var scale = cards[0].transform.localScale.y;
            foreach (var column in cards.GroupBy(c => Mathf.Round(((RectTransform)c.transform).anchoredPosition.x)))
            {
                var tops = column.Select(c => -((RectTransform)c.transform).anchoredPosition.y).OrderBy(y => y).ToList();
                for (var i = 1; i < tops.Count; i++)
                    Assert.GreaterOrEqual(tops[i] - tops[i - 1], CardView.PlateOnTopReveal * scale - 0.01f, "the next card does not cover the badge");
            }
        }

        [UnityTest]
        public IEnumerator TheVault_ShowsEveryCardsNamePlateOnTop()
        {
            yield return Open();
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.IsNotEmpty(session.Screen.Vault);

            _renderer.Render(session.Screen, false);
            yield return null;

            _renderer.VaultOf(session.Screen.Viewer).GetComponent<VaultBubble>().SetOpen(true);
            yield return new WaitForSecondsRealtime(0.2f);
            var cards = _renderer.VaultOf(session.Screen.Viewer).GetComponentsInChildren<CardView>().ToList();
            Assert.AreEqual(session.Screen.Vault.Count, cards.Count);
            foreach (var card in cards) Assert.IsTrue(card.PlateOnTop, card.name);
        }

        [UnityTest]
        public IEnumerator ThePlayedPilesOverlappingGrid_ShowsEveryCardsNamePlateOnTop()
        {
            yield return Open();
            var game = Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame();
            var player = new PlayerId(0);
            var discard = game.ViewFor(player).Hand.Take(2).Select(c => c.InstanceId).ToList();
            Assert.IsTrue(game.Execute(new DiscardCards(player, discard)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.InspectPlayedPile();
            Assert.IsNotEmpty(session.Screen.PlayedPile);

            _renderer.Render(session.Screen, false);
            yield return null;

            var panel = _renderer.OverlayArea.Cast<Transform>().Single(t => t.name == "Played Pile");
            var cards = panel.GetComponentsInChildren<CardView>().ToList();
            Assert.AreEqual(session.Screen.PlayedPile.Count, cards.Count);
            foreach (var card in cards) Assert.IsTrue(card.PlateOnTop, card.name);
        }

        [UnityTest]
        public IEnumerator TheGameSummary_FitsANarrowScreen_AndKeepsItsColumnsInsideTheTable()
        {
            yield return Open();
            var overlay = _renderer.OverlayArea;
            var full = overlay.rect.width;
            overlay.offsetMax = new Vector2(overlay.offsetMax.x - (full - 900f), overlay.offsetMax.y);
            Canvas.ForceUpdateCanvases();
            Assert.Less(overlay.rect.width, 1000f, "the screen is narrower than the table's 1000");

            _renderer.Render(WinnerScreenModel(), false);
            yield return null;

            var table = (RectTransform)_renderer.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Game Summary");
            Assert.LessOrEqual(table.rect.width, overlay.rect.width + 0.01f, "the table fits the screen");
            Assert.GreaterOrEqual(table.anchoredPosition.x, -0.01f, "from the left edge on");
            foreach (var row in table.Cast<RectTransform>())
            {
                Assert.AreEqual(table.rect.width, row.rect.width, 0.01f, row.name);
                foreach (var cell in row.GetComponentsInChildren<TMP_Text>())
                {
                    var rect = (RectTransform)cell.transform;
                    Assert.LessOrEqual(rect.offsetMin.x + rect.rect.width, row.rect.width + 0.01f, cell.text + " ends inside the row");
                }
            }
        }

        [UnityTest]
        public IEnumerator ASmallMoneyCardOfAnOpponentsPanel_IsACrystalChip_WithNoPlateAndItsValueInTheValueColour()
        {
            yield return Open();
            var money = new Card(9001, new CardDefinition("money.5", CardKind.Money, 5));
            var miniCard = typeof(ScreenRenderer).GetMethod("MiniCard", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(miniCard);
            var parent = new GameObject("Mini parent", typeof(RectTransform)).transform;
            parent.SetParent(_renderer.OverlayArea, false);

            var rect = (RectTransform)miniCard.Invoke(_renderer, new object[] { parent, money, default(CardPlacement), null });

            var colour = CardPalette.ValueColour(5);
            Assert.AreEqual(colour, rect.GetComponent<Image>().color, "framed in the value colour");
            Assert.AreEqual(CardPalette.Background, rect.Find("Face").GetComponent<Image>().color, "on the chip's dark face");
            Assert.IsNull(rect.Find("Face/Plate"), "a Crystal chip has no plate");
            Assert.IsNull(rect.Find("Face/Rainbow"));
            var value = rect.Find("Face/Name").GetComponent<TMP_Text>();
            Assert.AreEqual("5", value.text);
            Assert.AreEqual(colour, value.color);
            Object.Destroy(parent.gameObject);
        }

        [UnityTest]
        public IEnumerator ASmallPlanetCardOfAnOpponentsPanel_UsesTheFullCardsPlateColoursAndInk()
        {
            yield return Open();
            var dual = new Card(9002, new CardDefinition("dual.draco-andromeda", CardKind.DualPlanet, 4, new[] { StarSystemId.Draco, StarSystemId.Andromeda }));
            var miniCard = typeof(ScreenRenderer).GetMethod("MiniCard", BindingFlags.Instance | BindingFlags.NonPublic);
            var parent = new GameObject("Mini parent", typeof(RectTransform)).transform;
            parent.SetParent(_renderer.OverlayArea, false);

            var rect = (RectTransform)miniCard.Invoke(_renderer, new object[] { parent, dual, default(CardPlacement), null });

            var look = CardFace.For(dual.Definition, CardVisualDefaults.For(dual.Definition).Colours);
            var plates = rect.Find("Face").Cast<Transform>().Where(t => t.name == "Plate").Select(t => t.GetComponent<Image>().color).ToArray();
            CollectionAssert.AreEqual(look.PlateSegments.ToArray(), plates, "one segment per Star System");
            var names = rect.Find("Face").Cast<Transform>().Where(t => t.name == "Name").Select(t => t.GetComponent<TMP_Text>().color).ToArray();
            CollectionAssert.AreEqual(new[] { look.NameInk(0, false), look.NameInk(1, false) }, names);
            Object.Destroy(parent.gameObject);
        }
    }
}
