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
            // The placeholders from docs/art-list.md, which final art replaces at the same path.
            Assert.AreEqual("space-background", space.sprite.texture.name);
            Assert.AreEqual("stars", table.transform.Find("Stars near").GetComponent<RawImage>().texture.name);
            Assert.AreEqual("stars", table.transform.Find("Stars far").GetComponent<RawImage>().texture.name);
        }

        [UnityTest]
        public IEnumerator FaceDownCards_UseTheSameReplaceableArt_OnDeckFlightsAndHandoff()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;
            var deck = renderer.DrawPile.GetComponentsInChildren<Image>()
                .Single(i => i.sprite != null && i.sprite.texture.name == "card-back");
            var cardBack = deck.sprite;
            Assert.AreEqual(Color.white, deck.color, "The image keeps its authored colours.");
            Assert.IsNotNull(renderer.DrawPile.Find("Deck card").GetComponent<Outline>(), "The cyan glow stays in code.");
            var flight = renderer.CreateCardBack(renderer.OverlayArea);
            Assert.AreSame(cardBack, flight.GetComponentsInChildren<Image>()
                .Single(i => i.sprite == cardBack).sprite);
            Assert.IsEmpty(flight.GetComponentsInChildren<TMP_Text>(), "No SC mark covers replacement art.");

            var hidden = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)));
            Assert.IsTrue(hidden.Screen.ShowsHandoffScreen);
            renderer.Render(hidden.Screen, false);
            yield return null;
            var confirm = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Single(b => b.name == "Confirm" && b.transform.parent.name == "Handoff");
            Assert.IsTrue(confirm.transform.parent.GetComponentsInChildren<Image>().Any(i => i.sprite == cardBack),
                "The Handoff Screen shows only the shared card back, never a hidden face.");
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
        public IEnumerator HudBand_SitsBehindTheHudText_InFrontOfSkyTraffic_AndSizedToIt()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var band = renderer.TurnText.parent.Find(HudBand.Name).GetComponent<Image>();
            Assert.AreEqual(0, band.transform.GetSiblingIndex(), "Drawn before, so behind, the HUD text.");
            Assert.AreEqual(HudBand.Opacity, band.color.a, 0.01f);
            Assert.IsFalse(band.raycastTarget);
            var sky = Object.FindFirstObjectByType<SkyTraffic>().GetComponentInParent<Canvas>(true);
            Assert.Less(sky.sortingOrder, renderer.GetComponent<Canvas>().sortingOrder, "Sky Traffic stays behind the HUD and its band.");
            foreach (var text in new[] { renderer.TurnText, (RectTransform)renderer.SystemsCount.transform })
                Assert.IsTrue(Bounds(band.rectTransform).Contains(Bounds(text).min) && Bounds(band.rectTransform).Contains(Bounds(text).max),
                    $"The band covers {text.name}.");
        }

        [UnityTest]
        public IEnumerator StatusLine_NeverMeetsSystems_AndTheBandCoversBothLines([Values(false, true)] bool portrait,
            [Values(TextSize.Percent100, TextSize.Percent130)] TextSize size)
        {
            var sizeBefore = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = size;
            GameLaunch.ApplyTextSettings();
            try
            {
                yield return Open();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var layout = renderer.GetComponent<DeviceLayout>();
                var canvas = renderer.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var width = portrait ? 720 : 1920;
                var height = portrait ? 1280 : 1080;
                layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                    new Vector2Int(width, height), new Rect(0f, 0f, width, height));
                var screenRect = (RectTransform)canvas.transform;
                screenRect.sizeDelta = new Vector2(width, height);
                screenRect.localScale = Vector3.one;
                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
                session.SelectCard(session.Screen.View.Hand.First(c => c.Definition.ActionType == ActionType.SystemInvasion).InstanceId);
                session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label.StartsWith("Invade")));
                renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                // The status line's text is laid out (its mesh is built on the canvas update) before its box is measured.
                yield return PlayModeWait.Until(() => renderer.PromptText.text.Length > 0 && renderer.PromptText.textInfo.characterCount > 0,
                    "the status line to be laid out");

                var prompt = renderer.PromptText;
                Assert.IsNotEmpty(prompt.text);
                var systems = Bounds((RectTransform)renderer.SystemsCount.transform);
                var status = Bounds(prompt.rectTransform);
                Assert.LessOrEqual(status.xMax, systems.xMin, "The status line ends before SYSTEMS.");
                var band = Bounds(renderer.TurnText.parent.Find(HudBand.Name).GetComponent<RectTransform>());
                Assert.IsTrue(band.Contains(status.min) && band.Contains(status.max), "The band reaches round the whole status line, wrapped or not.");
                Assert.GreaterOrEqual(prompt.rectTransform.rect.height + 0.5f, prompt.GetPreferredValues(prompt.text, prompt.rectTransform.rect.width, float.PositiveInfinity).y,
                    "A long status line wraps inside its box instead of running past it.");
            }
            finally
            {
                GameLaunch.Settings.TextSize = sizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator WhileTheSystemInvasionConfirmBarIsOpen_TheStatusLineShowsTheShortForm()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition.ActionType == ActionType.SystemInvasion).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label.StartsWith("Invade")));
            // The only Complete System an opponent holds is picked at once, so the confirm bar opens with the menu entry.
            Assert.IsNotNull(session.Screen.Confirmation, "The only Complete System to invade is picked at once.");

            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.PromptText.text == "Confirm the System Invasion", "the short form of the status line");

            Assert.AreEqual("Confirm the System Invasion", renderer.PromptText.text);
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        [UnityTest]
        public IEnumerator NearStars_Twinkle_ButStayStillUnderReduceMotion()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var stars = Object.FindFirstObjectByType<PlanetHorizon>().transform.Find("Stars near").GetComponent<CanvasGroup>();
            renderer.ReduceMotion = false;
            var dimmest = 1f;
            for (var waited = 0f; waited < 3.5f; waited += Time.unscaledDeltaTime)
            {
                dimmest = Mathf.Min(dimmest, stars.alpha);
                yield return null;
            }
            Assert.Less(dimmest, 0.8f, "The near layer twinkles.");
            renderer.ReduceMotion = true;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(1f, stars.alpha, 0.001f, "Reduce Motion stops the twinkle.");
            var held = stars.alpha;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(held, stars.alpha, 0.001f);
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
            var label = vault.Find("Vault total").GetComponent<TMP_Text>();
            Assert.That(label.text, Does.Not.Contain("VAULT"), "Only the value sits inside the Vault door.");
            var dial = vault.Find("Vault crystal/Dial");
            Assert.IsNotNull(dial, "The tick ring turns as the dial.");
            Assert.IsNotEmpty(dial.GetComponentsInChildren<Image>().Where(i => i.name == "Tick"), "The dial carries the tick ring.");
            Assert.IsNotNull(vault.Find("Vault crystal/Door"), "The painted door sits still inside the tick ring.");
            Assert.IsNull(dial.Find("Door"), "The door does not turn with the dial.");
            label.ForceMeshUpdate();
            Assert.IsFalse(label.isTextTruncated, "The crystal keeps its full total readable.");
            Assert.AreEqual(session.Screen.View.VaultValue(session.Screen.Viewer).ToString(), label.text);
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
            renderer.CloseBubblesOutside(new Vector2(-100f, -100f));
            Assert.IsEmpty(vault.GetComponentsInChildren<CardView>(), "Touching elsewhere closes the drawer.");
        }

        [UnityTest]
        public IEnumerator LockedPlayedPilePreview_PreservesTheHand_AndClosesForAnotherViewerOrHandoff()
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

            renderer.PreviewPlayedPile();
            yield return null;

            CollectionAssert.AreEqual(before.View.PlayedPile.Select(c => c.ToString()),
                renderer.OverlayArea.GetComponentsInChildren<CardView>().Select(c => c.name));
            CollectionAssert.AreEqual(hand, renderer.HandOf(waiting.Screen.Viewer).GetComponentsInChildren<CardView>(),
                "Reading the Played Pile does not rebuild cards held by playback.");
            Assert.AreSame(before, waiting.Screen, "The preview cannot submit or unlock a game intent.");
            Assert.IsTrue(renderer.ClosePlayedPilePreview(), "A locked preview can be closed locally.");
            Assert.IsEmpty(renderer.OverlayArea.GetComponentsInChildren<CardView>());

            renderer.PreviewPlayedPile();
            renderer.Render(waiting.Screen, false);
            yield return null;
            Assert.IsNotEmpty(renderer.OverlayArea.GetComponentsInChildren<CardView>(), "A redraw preserves the preview.");
            var humanPayer = HotSeatSession.Start(game, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Assert.AreNotEqual(before.Viewer, humanPayer.Screen.Viewer);
            renderer.Render(humanPayer.Screen, false);
            Assert.IsFalse(renderer.ClosePlayedPilePreview(), "A new viewer does not inherit the preview.");

            renderer.Render(before, false);
            renderer.PreviewPlayedPile();
            var hidden = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Assert.IsTrue(hidden.Screen.ShowsHandoffScreen);
            renderer.Render(hidden.Screen, false);
            renderer.PreviewPlayedPile();
            Assert.IsFalse(renderer.ClosePlayedPilePreview(), "The Handoff Screen clears and rejects previews.");
        }

        [UnityTest]
        public IEnumerator Hand_FollowsAnOverlappingArc_InBothLayouts_AndFitsTheWholeDeck()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            renderer.HandSways = false; // the sway moves each card by a fraction of a pixel, which the arc measurements must not see
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1080, 2340) })
            {
                layout.Simulate(DevicePlatform.Web, 720f, size, new Rect(0, 0, size.x, size.y));
                layout.Refresh();
                Canvas.ForceUpdateCanvases();
                var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), openHands: true);
                renderer.Render(session.Screen, false);
                yield return null;
                var hand = renderer.HandOf(session.Screen.Viewer);
                var cards = hand.GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform).ToArray();
                Assert.Greater(Mathf.DeltaAngle(cards.Last().localEulerAngles.z, cards.First().localEulerAngles.z), 5f);
                Assert.Greater(cards[cards.Length / 2].anchoredPosition.y, cards[0].anchoredPosition.y, "The centre rises along the horizon.");
                Assert.Less(cards[1].anchoredPosition.x - cards[0].anchoredPosition.x, cards[0].rect.width, "Neighbours overlap.");
                var smallHandSpacing = cards[1].anchoredPosition.x - cards[0].anchoredPosition.x;
                var fullDeck = DeckFactory.CreateDeck().Select((definition, id) => new Card(id, definition)).ToArray();
                Assert.AreEqual(106, fullDeck.Length, "Use the real playable deck bound, not the end-turn limit.");
                renderer.Render(WithHand(session.Screen, fullDeck), false);
                yield return null;
                Assert.IsEmpty(hand.GetComponentsInChildren<ScrollRect>(), "The whole fan fits without scrolling.");
                var fullHand = hand.GetComponentsInChildren<CardView>();
                Assert.Less(((RectTransform)fullHand[1].transform).anchoredPosition.x - ((RectTransform)fullHand[0].transform).anchoredPosition.x,
                    smallHandSpacing, "A growing hand tightens its spacing.");
                Assert.AreEqual(106, fullHand.Length);
                foreach (var card in fullHand)
                {
                    var juice = card.GetComponent<CardJuice>();
                    juice.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                    yield return new WaitForSecondsRealtime(0.35f);
                    var corners = new Vector3[4];
                    ((RectTransform)card.transform).GetWorldCorners(corners);
                    foreach (var corner in corners)
                    {
                        var local = layout.SafeArea.InverseTransformPoint(corner);
                        Assert.That(local.x, Is.InRange(layout.SafeArea.rect.xMin - 1f, layout.SafeArea.rect.xMax + 1f));
                        Assert.That(local.y, Is.InRange(layout.SafeArea.rect.yMin - 1f, layout.SafeArea.rect.yMax + 1f));
                    }
                    juice.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                }
            }
        }

        [UnityTest]
        public IEnumerator Hand_ShowsItsPipCountWithoutExtraPanelLabels_AfterDrawPlayAndDiscard()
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
                Assert.AreEqual(expected, hand.GetComponentsInChildren<CardView>().Length);
                var strip = hand.Find("Hand pip strip");
                Assert.IsNotNull(strip, "The pip strip follows the hand through draws, plays and discards.");
                var stripLabels = strip.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
                CollectionAssert.Contains(stripLabels, "HAND");
                CollectionAssert.Contains(stripLabels, $"{expected}/7");
                Assert.IsFalse(hand.GetComponentsInChildren<TMP_Text>()
                    .Where(t => !t.transform.IsChildOf(strip))
                    .Any(t => t.text.Contains("HAND") || t.text.Contains("AUTO-SORT")),
                    "No extra panel headings or AUTO-SORT label crowd the cards outside the pip strip.");
                var toggle = (RectTransform)hand.Find("AutoSort");
                Assert.GreaterOrEqual(toggle.rect.width, 48f);
                Assert.GreaterOrEqual(toggle.rect.height, 48f);
            }

            yield return ShowCount(7);
            Assert.IsTrue(game.Execute(new PlayAction(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            yield return ShowCount(8);
            Assert.IsTrue(game.Execute(new PlayToVault(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            yield return ShowCount(7);
            Assert.IsTrue(game.Execute(new EndTurn(viewer)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(1))).Accepted);
            yield return ShowCount(9);
            Assert.IsTrue(game.Execute(new EndTurn(viewer, forced: true)).Accepted);
            Assert.IsTrue(game.Execute(new DiscardCards(viewer, game.ViewFor(viewer).Hand.Take(2).Select(c => c.InstanceId).ToArray())).Accepted);
            yield return ShowCount(7);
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
            var heading = renderer.VaultOf(payer).Find("Vault total").GetComponent<TMP_Text>();
            var stats = renderer.CommPodOf(creditor).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Vault");
            Assert.AreEqual("3", heading.text, "Payment starts from the payer's old total.");
            Assert.That(stats.text, Does.Contain($"Vault {Crystals.Format(0)}"), "Receipt starts from the creditor's old total.");
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime)
            {
                heading.ForceMeshUpdate();
                Assert.IsFalse(heading.isTextTruncated, "The changing Vault heading remains visible during payment.");
                yield return null;
            }
            Assert.IsFalse(playback.IsPlaying);
            Assert.AreEqual("0", heading.text, "Payment counts down to VAULT 0.");
            Assert.That(stats.text, Does.Contain($"Vault {Crystals.Format(3)}"), "Receipt counts up to the paid Cash Value.");
        }

        private static ScreenModel WithHand(ScreenModel screen, System.Collections.Generic.IReadOnlyList<Card> hand) =>
            new ScreenModel(
                viewer: screen.Viewer,
                view: screen.View,
                playerNames: screen.PlayerNames,
                difficulties: screen.Difficulties,
                opponents: screen.Opponents,
                vault: screen.Vault,
                hand: hand,
                autoSort: screen.AutoSort,
                selectableCards: screen.SelectableCards,
                selectedCard: screen.SelectedCard,
                playOptions: screen.PlayOptions,
                selectableSystems: screen.SelectableSystems,
                canSelectUnassigned: screen.CanSelectUnassigned,
                selectablePlayers: screen.SelectablePlayers,
                confirmation: screen.Confirmation,
                chosenCards: screen.ChosenCards,
                highlightedCards: screen.HighlightedCards,
                targetedCards: screen.TargetedCards,
                targetText: screen.TargetText,
                playedPile: screen.PlayedPile,
                moveLog: screen.MoveLog,
                canEndTurn: screen.CanEndTurn,
                canConfirm: screen.CanConfirm,
                canAcceptAction: screen.CanAcceptAction,
                canRaiseShields: screen.CanRaiseShields,
                shieldPrompt: screen.ShieldPrompt,
                canCancel: screen.CanCancel,
                prompt: screen.Prompt,
                panel: screen.Panel,
                panelText: screen.PanelText,
                shieldsWindowTimeLeft: screen.ShieldsWindowTimeLeft,
                turnTimeLeft: screen.TurnTimeLeft,
                eventsToPlay: new GameEvent[0],
                playback: PlaybackSpeed.Normal,
                showsHandoffScreen: screen.ShowsHandoffScreen,
                inputLocked: screen.InputLocked,
                rejection: screen.Rejection,
                winnerScreen: screen.WinnerScreen,
                waitingOnAI: screen.WaitingOnAI,
                aiStepDue: screen.AIStepDue,
                aiThinking: screen.AIThinking,
                hands: screen.Hands,
                dropZones: screen.DropZones,
                floor: screen.Floor,
                ledgersToPlay: screen.LedgersToPlay,
                ledger: screen.Ledger);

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
