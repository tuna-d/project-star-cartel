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
        public IEnumerator Hud_IsUnframedAndTheHandRestsOnThePlanetRim()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNull(renderer.TurnText.parent.GetComponent<Image>());
            Assert.IsNotNull(Object.FindFirstObjectByType<PlanetHorizon>().transform.Find("Planet rim").GetComponent<Image>().sprite);
        }

        [UnityTest]
        public IEnumerator DrawPile_ShowsAPortalWithACardCount()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.DrawPile.Find("Portal").GetComponent<Image>().sprite);
            Assert.IsTrue(renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("DRAW  ")));
        }
        [UnityTest]
        public IEnumerator VaultBubble_ShowsItsTotal_AndOpensItsCardsOnlyWhenTouched()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            renderer.ReduceMotion = true;
            renderer.Render(session.Screen, false);
            yield return null;
            var vault = renderer.VaultOf(session.Screen.Viewer);
            Assert.IsEmpty(vault.GetComponentsInChildren<CardView>(), "The closed bubble takes no card space.");
            var bubble = vault.GetComponent<VaultBubble>();
            Assert.IsNotNull(bubble);
            var label = vault.GetComponentsInChildren<TMP_Text>().Single(t => t.text.StartsWith("VAULT"));
            label.ForceMeshUpdate();
            Assert.IsFalse(label.isTextTruncated, "The crystal keeps its full total readable.");
            Assert.That(label.text, Does.Contain(Crystals.Format(session.Screen.View.VaultValue(session.Screen.Viewer))));
            bubble.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            var cards = vault.GetComponentsInChildren<CardView>();
            Assert.AreEqual(session.Screen.Vault.Count, cards.Length);
            CollectionAssert.AreEqual(session.Screen.Vault.Select(c => c.ToString()), cards.Select(c => c.name));
            renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsNotEmpty(vault.GetComponentsInChildren<CardView>(), "A redraw preserves the open drawer.");
            bubble.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsEmpty(vault.GetComponentsInChildren<CardView>(), "Touching the crystal again closes the drawer.");
            bubble.SetOpen(true);
            renderer.CancelSelectionOutside(new Vector2(-100f, -100f));
            Assert.IsEmpty(vault.GetComponentsInChildren<CardView>(), "Touching elsewhere closes the drawer.");
        }

        [UnityTest]
        public IEnumerator LockedDiscardPreview_PreservesTheHand_AndClosesForAnotherViewerOrHandoff()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.PaymentDue).CreateGame();
            var waiting = HotSeatSession.Start(game, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            Assert.IsTrue(waiting.Screen.InputLocked);
            renderer.Render(waiting.Screen, false);
            yield return null;
            var hand = renderer.HandOf(waiting.Screen.Viewer).GetComponentsInChildren<CardView>();
            var before = waiting.Screen;

            renderer.PreviewDiscardPile();
            yield return null;

            CollectionAssert.AreEqual(before.View.DiscardPile.Select(c => c.ToString()),
                renderer.OverlayArea.GetComponentsInChildren<CardView>().Select(c => c.name));
            CollectionAssert.AreEqual(hand, renderer.HandOf(waiting.Screen.Viewer).GetComponentsInChildren<CardView>(),
                "Reading the discard does not rebuild cards held by playback.");
            Assert.AreSame(before, waiting.Screen, "The preview cannot submit or unlock a game intent.");
            Assert.IsTrue(renderer.CloseDiscardPreview(), "A locked preview can be closed locally.");
            Assert.IsEmpty(renderer.OverlayArea.GetComponentsInChildren<CardView>());

            renderer.PreviewDiscardPile();
            renderer.Render(waiting.Screen, false);
            yield return null;
            Assert.IsNotEmpty(renderer.OverlayArea.GetComponentsInChildren<CardView>(), "A redraw preserves the preview.");
            var humanPayer = HotSeatSession.Start(game, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Assert.AreNotEqual(before.Viewer, humanPayer.Screen.Viewer);
            renderer.Render(humanPayer.Screen, false);
            Assert.IsFalse(renderer.CloseDiscardPreview(), "A new viewer does not inherit the preview.");

            renderer.Render(before, false);
            renderer.PreviewDiscardPile();
            var hidden = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Assert.IsTrue(hidden.Screen.ShowsHandoffScreen);
            renderer.Render(hidden.Screen, false);
            renderer.PreviewDiscardPile();
            Assert.IsFalse(renderer.CloseDiscardPreview(), "The Handoff Screen clears and rejects previews.");
        }

        [UnityTest]
        public IEnumerator HandHeading_ShowsTheHumanPlayersCount_AfterDrawPlayAndDiscard()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = new PlayerId(0);
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 40).ToArray(), new Pcg32(7));

            IEnumerator ShowCount(int expected)
            {
                var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
                renderer.Render(session.Screen, false);
                yield return null;
                var hand = renderer.HandOf(viewer);
                var label = hand.GetComponentsInChildren<TMP_Text>().Single(t => t.text == $"HAND  {expected}");
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextTruncated, "The entire hand count is visible.");
                var toggle = (RectTransform)hand.Find("AutoSort");
                Assert.AreEqual(label.rectTransform.anchoredPosition.y - label.rectTransform.rect.height / 2f,
                    toggle.anchoredPosition.y - toggle.rect.height / 2f, 1.1f, "HAND is level with Auto-sort.");
                Assert.Less(label.rectTransform.anchoredPosition.x, toggle.anchoredPosition.x);
            }

            yield return ShowCount(7);
            Assert.IsTrue(game.Execute(new PlayAction(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            yield return ShowCount(8);
            Assert.IsTrue(game.Execute(new PlayToVault(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            yield return ShowCount(7);
            Assert.IsTrue(game.Execute(new EndTurn(viewer)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(1))).Accepted);
            yield return ShowCount(9);
            Assert.IsTrue(game.Execute(new EndTurn(viewer)).Accepted);
            Assert.IsTrue(game.Execute(new DiscardCards(viewer, game.ViewFor(viewer).Hand.Take(2).Select(c => c.InstanceId).ToArray())).Accepted);
            yield return ShowCount(7);
        }

        [UnityTest]
        public IEnumerator PlanetGroupChips_ShowSystemColourPlanetsAndTax_OnOwnAndInspectedTables()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = new PlayerId(0);
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;

            TMP_Text CheckChip(Transform table, string system, Color colour, string detail)
            {
                var name = table.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "System" && t.text == system && t.transform.parent.parent == table);
                Assert.AreEqual(colour, name.color, "The Star System name uses its system colour.");
                var numbers = name.transform.parent.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Detail");
                Assert.AreEqual(detail, numbers.text, "The chip shows Planets/size · Tax, then +S for a Space Station and +C for an Orbital Colony.");
                foreach (var text in new[] { name, numbers })
                {
                    text.ForceMeshUpdate();
                    Assert.IsFalse(text.isTextTruncated, $"The chip's complete text is visible: {text.text}");
                    Assert.IsTrue(text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible));
                }
                return name;
            }

            CheckChip(renderer.TableOf(viewer), "Orion", CardPalette.SystemColour(StarSystemId.Orion), $"3/4 · {Crystals.Format(3)}");
            session.InspectPlayer(new PlayerId(1));
            renderer.Render(session.Screen, false);
            yield return null;
            var inspected = renderer.OverlayArea.Find("Inspected table/Table");
            var opponent = CheckChip(inspected, "Lyra", CardPalette.SystemColour(StarSystemId.Lyra), $"2/2 · {Crystals.Format(9)} +S +C");
            var ownAfterInspection = renderer.TableOf(viewer).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "System" && t.text == "Orion" && t.transform.parent.parent == renderer.TableOf(viewer));
            Assert.Greater(ownAfterInspection.fontSize, opponent.fontSize, "The viewer's chip text is slightly larger.");

            renderer.Render(HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true).Screen, false);
            yield return null;
            var unassigned = renderer.TableOf(viewer).Find("Unassigned");
            CollectionAssert.AreEquivalent(new[] { "Unassigned", "1 Rogue Planet" },
                unassigned.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
        }

        [UnityTest]
        public IEnumerator VaultHeadings_CountThePaymentDownAndReceiptUp_WhileEventsPlay()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var payer = new PlayerId(1);
            var creditor = new PlayerId(0);
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(),
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            session.ToggleCard(session.Screen.Vault.Single().InstanceId);
            session.ToggleCard(session.Screen.View.Tables[payer].SelectMany(g => g.Cards)
                .Single(c => c.Definition.Id == "planet.draco").InstanceId);
            Assert.IsTrue(session.Screen.CanConfirm);
            session.Confirm();
            renderer.Render(session.Screen, false);
            yield return null;

            var playback = Object.FindFirstObjectByType<EventPlayer>();
            playback.Play(session.Screen, "Space", 0f, FeedbackContext.For(session.Screen, false, AISpeed.Normal), session.PlaybackFinished);
            var heading = renderer.VaultOf(payer).GetComponentsInChildren<TMP_Text>().Single(t => t.text.StartsWith("VAULT"));
            var stats = renderer.VaultOf(creditor).GetComponentsInChildren<TMP_Text>().Single(t => t.text.StartsWith("Hand "));
            Assert.That(heading.text, Does.Contain(Crystals.Format(3)), "Payment starts from the payer's old total.");
            Assert.That(stats.text, Does.Contain($"Vault {Crystals.Format(0)}"), "Receipt starts from the creditor's old total.");
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime)
            {
                heading.ForceMeshUpdate();
                Assert.IsFalse(heading.isTextTruncated, "The changing Vault heading remains visible during payment.");
                yield return null;
            }
            Assert.IsFalse(playback.IsPlaying);
            Assert.That(heading.text, Does.Contain(Crystals.Format(0)), "Payment counts down to VAULT 0.");
            Assert.That(stats.text, Does.Contain($"Vault {Crystals.Format(3)}"), "Receipt counts up to the paid Cash Value.");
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
