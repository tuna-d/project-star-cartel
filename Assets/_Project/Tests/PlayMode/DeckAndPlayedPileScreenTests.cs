using System.Collections;
using System.Linq;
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
    /// <summary>The deck and the Played Pile of the game screen, drawn from the real Game scene.</summary>
    public class DeckAndPlayedPileScreenTests : PlayModeInputFixture
    {
        private static readonly string[] Names = { "Ada", "Grace" };

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private static IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, Names, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            // The tests draw their own screens.
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            yield return null;
        }

        private static ScreenRenderer Renderer() => Object.FindFirstObjectByType<ScreenRenderer>();

        private static TMP_Text TextIn(RectTransform area, string name) => area.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);

        [UnityTest]
        public IEnumerator TheDeck_ShowsItsCount_AndStaysCyanWhileTheDrawPileIsHealthy()
        {
            yield return Open();
            var renderer = Renderer();
            var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), Names, openHands: true);

            renderer.Render(session.Screen, false);
            yield return null;

            var drawn = session.Screen.View.DrawPileSize;
            Assert.IsNotNull(renderer.DrawPile.Find("Deck card"));
            Assert.IsTrue(renderer.DrawPile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "DECK"));
            Assert.AreEqual($"{drawn} cards", TextIn(renderer.DrawPile, "Deck count").text);
            Assert.AreEqual(Tokens.Colors.TextMuted, TextIn(renderer.DrawPile, "Deck count").color);
            Assert.AreEqual(4, renderer.DrawPile.Cast<Transform>().Count(t => t.name == "Deck edge"), "A full draw pile has the thickest edge.");
        }

        [UnityTest]
        public IEnumerator TheDeckCount_TurnsAmberBelowTwelveCards_AndItsEdgeThins()
        {
            yield return Open();
            var renderer = Renderer();
            // 22 cards leave 10 in the draw pile when the first turn starts; 24 leave 12.
            foreach (var (cards, amber) in new[] { (22, true), (24, false) })
            {
                var deck = Enumerable.Range(0, cards).Select(i => new CardDefinition($"filler.{i}", CardKind.Money, 1)).ToArray();
                var session = HotSeatSession.Start(Game.Create(2, deck, new Pcg32(1)), Names, openHands: true);
                renderer.Render(session.Screen, false);
                yield return null;

                var count = TextIn(renderer.DrawPile, "Deck count");
                Assert.AreEqual($"{cards - 12} cards", count.text);
                Assert.AreEqual(amber ? Tokens.Colors.Warning : Tokens.Colors.TextMuted, count.color,
                    $"{cards - 12} cards left in the draw pile.");
            }
            Assert.AreEqual(2, renderer.DrawPile.Cast<Transform>().Count(t => t.name == "Deck edge"), "A small draw pile has fewer edge layers.");
        }

        [UnityTest]
        public IEnumerator AnEmptyPlayedPile_IsADashedOutline_ThatStillOpens()
        {
            yield return Open();
            var renderer = Renderer();
            var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), Names, openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;

            Assert.IsTrue(renderer.PlayedPile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "PLAYED"));
            Assert.IsNotNull(renderer.PlayedPile.Find("Empty played pile"));
            Assert.IsEmpty(renderer.PlayedPile.GetComponentsInChildren<CardView>());
            Assert.IsNull(renderer.PlayedPile.Find("Owner tag"));
            Assert.AreEqual("0 cards", TextIn(renderer.PlayedPile, "Played pile count").text);
            var opened = false;
            renderer.PlayedPileInspected += () => opened = true;
            renderer.PlayedPile.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsTrue(opened, "The empty outline still opens the pile.");
        }

        [UnityTest]
        public IEnumerator ThePlayedPile_ShowsItsTopCardWithATagNamingWhoPlayedIt()
        {
            yield return Open();
            var renderer = Renderer();
            var deck = Enumerable.Repeat(DeckFactory.CreateDeck().First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = deck[2] = deck[4] = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var session = HotSeatSession.Start(Game.Create(2, deck, new Pcg32(1)), Names, openHands: true);
            var played = session.Screen.Hand.First(c => c.Definition.Id == "action.warp-jump");
            session.DropCard(played.InstanceId, DropZone.PlayedPile);
            session.PlaybackFinished();

            renderer.Render(session.Screen, false);
            yield return null;

            var top = renderer.PlayedPile.GetComponentsInChildren<CardView>().Single();
            Assert.AreEqual(session.Screen.View.PlayedPile.Last().ToString(), top.name, "The top card shows face up.");
            Assert.AreEqual(2, renderer.PlayedPile.Cast<Transform>().Count(t => t.name == "Played pile edge"));
            var tag = renderer.PlayedPile.Find("Owner tag");
            Assert.IsNotNull(tag);
            Assert.AreEqual("ADA", tag.GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(ScreenRenderer.CommPodColour(new PlayerId(0)), tag.GetComponent<Image>().color, "The tag wears Ada's seat colour.");
            var pileSize = session.Screen.View.PlayedPileSize;
            Assert.AreEqual(pileSize == 1 ? "1 card" : $"{pileSize} cards", TextIn(renderer.PlayedPile, "Played pile count").text);
        }

        [UnityTest]
        public IEnumerator ClickingThePlayedPile_OpensEveryCard()
        {
            yield return Open();
            var renderer = Renderer();
            var deck = Enumerable.Repeat(DeckFactory.CreateDeck().First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = deck[2] = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var session = HotSeatSession.Start(Game.Create(2, deck, new Pcg32(1)), Names, openHands: true);
            foreach (var warp in session.Screen.Hand.Where(c => c.Definition.Id == "action.warp-jump").Select(c => c.InstanceId).ToArray())
            {
                session.DropCard(warp, DropZone.PlayedPile);
                session.PlaybackFinished();
            }
            renderer.Render(session.Screen, false);
            yield return null;
            var opened = false;
            renderer.PlayedPileInspected += () => opened = true;

            renderer.PlayedPile.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsTrue(opened);
            session.InspectPlayedPile();
            renderer.Render(session.Screen, false);
            yield return null;

            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Played Pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(2, overlay.GetComponentsInChildren<CardView>().Length, "The whole pile opens.");
            Assert.IsTrue(overlay.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "PLAYED PILE · 2 · TOP CARD LAST"));
        }

        [UnityTest]
        public IEnumerator InPortrait_TheDeckAndPlayedPileSitInARowAboveTheHand_WithTheVaultAndEndTurn()
        {
            yield return Open();
            var renderer = Renderer();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var size = new Vector2Int(1080, 2340);
            layout.Simulate(DevicePlatform.Web, 720f, size, new Rect(0, 0, size.x, size.y));
            layout.Refresh();
            Canvas.ForceUpdateCanvases();
            var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), Names, openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();

            var safe = layout.SafeArea;
            var hand = InSafeArea(renderer.HandOf(session.Screen.Viewer), safe);
            var deck = InSafeArea(renderer.DrawPile, safe);
            var playedPile = InSafeArea(renderer.PlayedPile, safe);
            var vault = InSafeArea(renderer.VaultOf(session.Screen.Viewer), safe);
            var endTurn = InSafeArea((RectTransform)renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn").transform, safe);
            foreach (var (name, rect) in new[] { ("deck", deck), ("Played Pile", playedPile), ("Vault", vault), ("End Turn", endTurn) })
            {
                Assert.GreaterOrEqual(rect.yMin, hand.yMax - 1f, $"The {name} sits above the hand.");
                // The test window is as wide as a phone but not as tall, so only the width is checked against the safe area.
                Assert.IsTrue(rect.xMin >= safe.rect.xMin && rect.xMax <= safe.rect.xMax, $"The {name} {rect} is inside the safe width of {safe.rect}.");
            }
            Assert.IsFalse(deck.Overlaps(playedPile));
            Assert.IsFalse(playedPile.Overlaps(vault));
            Assert.IsFalse(vault.Overlaps(endTurn));
            Assert.Less(Mathf.Abs(deck.center.y - endTurn.center.y), 120f, "They share one row.");
        }

        private static Rect InSafeArea(RectTransform target, RectTransform safeArea)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var min = (Vector2)safeArea.InverseTransformPoint(corners[0]);
            var max = (Vector2)safeArea.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
