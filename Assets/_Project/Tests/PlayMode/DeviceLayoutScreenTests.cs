using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The game screen picks the layout for the device and keeps every control inside the safe area. The device is
    /// simulated: the canvas is drawn to a texture of the device's window size, and the layout is told the platform,
    /// the screen's size in dp and the safe area.
    /// </summary>
    public class DeviceLayoutScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private TextSize? _textSizeBefore;
        private ScreenRenderer _renderer;

        [UnityTest]
        public IEnumerator LargerCardType_FitsEveryCard_InBothLayouts()
        {
            _typeOverflows.Clear();
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var card = _renderer.GetComponentsInChildren<CardView>().First();
                var zoom = Object.FindFirstObjectByType<CardZoom>();
                foreach (var definition in DeckFactory.CreateDeck().GroupBy(d => d.Id).Select(g => g.First()))
                {
                    card.Show(definition, null);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var rule = card.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Rule");
                    Assert.AreEqual(20.4f, rule.fontSizeMax, 0.001f, "Card rule type grows by 20%.");
                    Assert.IsFalse(rule.enableAutoSizing, "Card rules keep the larger type instead of shrinking.");
                    Assert.AreEqual(20.4f, rule.fontSize, 0.001f);
                    AssertTextFits(card.transform);
                    zoom.Open(definition, default);
                    yield return null;
                    var enlarged = zoom.GetComponentInChildren<CardView>();
                    var enlargedRule = enlarged.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Rule");
                    Assert.AreEqual(31.2f, enlargedRule.fontSizeMax, 0.001f, "Zoomed rules grow by 20% too.");
                    Assert.IsFalse(enlargedRule.enableAutoSizing);
                    Assert.AreEqual(31.2f, enlargedRule.fontSize, 0.001f);
                    AssertTextFits(enlarged.transform);
                    zoom.CloseImmediately();
                }
            }
            Assert.IsEmpty(string.Join("\n", _typeOverflows.Distinct()));
        }

        [UnityTest]
        public IEnumerator LargerInterfaceType_FitsTheGameAndPause_InBothLayouts()
        {
            _typeOverflows.Clear();
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                AssertTextFits(_renderer.transform);
                var pause = Object.FindFirstObjectByType<PauseScreen>();
                pause.Open();
                yield return new WaitForSecondsRealtime(0.3f);
                AssertTextFits(pause.transform);
                pause.Back();
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Assert.IsEmpty(string.Join("\n", _typeOverflows.Distinct()));
        }

        private readonly List<string> _typeOverflows = new List<string>();

        [UnityTest]
        public IEnumerator SystemsCount_ShowsItsWholeText_InBothLayouts()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var text = _renderer.SystemsCount;
                text.ForceMeshUpdate();
                Assert.IsFalse(text.isTextTruncated, $"Systems count is complete (portrait {portrait}).");
                Assert.LessOrEqual(text.GetPreferredValues().x, text.rectTransform.rect.width,
                    "The full Systems count has room at the larger font size.");
            }
        }

        [UnityTest]
        public IEnumerator TaxChips_ClearTheHandAndSpeedHint_InBothLayouts()
        {
            yield return Open(2);
            yield return AssertTaxChipsClearTheHandAndSpeedHint(() => HoloFloorScreenTests.FourPlanetGroups());
        }

        [UnityTest]
        public IEnumerator TaxChips_ClearTheHandAndSpeedHint_OnACrowdedFloor_InBothLayouts()
        {
            yield return Open(2);
            yield return AssertTaxChipsClearTheHandAndSpeedHint(() => HoloFloorScreenTests.SevenPlanetGroups());
        }

        private IEnumerator AssertTaxChipsClearTheHandAndSpeedHint(System.Func<Scenario> scenario)
        {
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                _renderer.Render(HotSeatSession.Start(scenario().CreateGame(), openHands: true).Screen, false);
                Canvas.ForceUpdateCanvases();
                var hand = _renderer.HandOf(_renderer.Viewer);
                var handTop = hand.GetComponentsInChildren<CardView>().Max(c => LocalBounds((RectTransform)c.transform, _layout.SafeArea).yMax);
                handTop = Mathf.Max(handTop, LocalBounds((RectTransform)hand.Find("Hand pip strip"), _layout.SafeArea).yMax);
                var chips = _renderer.FloorColumns.Select(c => c.Find("Group Header/Tax")).OfType<RectTransform>().ToArray();
                Assert.IsNotEmpty(chips);
                foreach (var chip in chips)
                {
                    var bounds = LocalBounds(chip, _layout.SafeArea);
                    Assert.Greater(bounds.yMin, handTop);
                    foreach (var hint in _renderer.GetComponentsInChildren<TMP_Text>().Where(t => t.text.Contains("Hold SPACE")))
                        Assert.IsFalse(bounds.Overlaps(LocalBounds(hint.rectTransform, _layout.SafeArea)));
                }
            }
        }

        [UnityTest]
        public IEnumerator AISpeedHint_ClearsTheFloorAndControls_AboveEndTurn_InBothLayouts()
        {
            yield return Open(2);
            foreach (var portrait in new[] { false, true })
            {
                if (portrait)
                    yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0, 0, 1080, 2340));
                else
                    yield return SimulateDevice(DevicePlatform.Desktop, 800f, 1920, 1080, new Rect(0, 0, 1920, 1080));
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var game = HoloFloorScreenTests.SevenPlanetGroups().CreateGame();
                game.Execute(new EndTurn(new PlayerId(0)));
                var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
                session.PlaybackFinished();
                _renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                var hint = _renderer.GetComponentsInChildren<RectTransform>().Single(t => t.name == ScreenRenderer.SpeedUpHintName);
                var bounds = LocalBounds(hint, _layout.SafeArea);
                var key = _renderer.GetComponentInChildren<ThrusterKey>().GetComponent<RectTransform>();
                var keyBounds = LocalBounds(key, _layout.SafeArea);
                Assert.AreEqual(keyBounds.xMax, bounds.xMax, 0.5f);
                Assert.AreEqual(Tokens.Space.S, bounds.yMin - keyBounds.yMax, 0.5f);
                Assert.Greater(bounds.yMin, LocalBounds((RectTransform)key.Find("Turn timer"), _layout.SafeArea).yMax);
                var hand = _renderer.HandOf(_renderer.Viewer);
                var obstacles = hand.GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform)
                    .Concat(new[] { (RectTransform)hand.Find("Hand pip strip") })
                    .Concat(_renderer.VaultOf(_renderer.Viewer).GetComponentsInChildren<Graphic>()
                        .Where(g => g.color.a > 0f && (!(g is TMP_Text text) || !string.IsNullOrEmpty(text.text)))
                        .Select(g => g.rectTransform))
                    .Concat(_renderer.FloorColumns)
                    .Concat(_renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<RectTransform>())
                        .Where(t => t.name == "Tax" || t.name == "Reflection"))
                    .Concat(_renderer.GetComponentsInChildren<Button>().Where(b => b.name == "AutoSort" || b.LabelText() == "LOG")
                        .Select(b => (RectTransform)b.transform));
                foreach (var obstacle in obstacles)
                    Assert.IsFalse(bounds.Overlaps(LocalBounds(obstacle, _layout.SafeArea)), $"Hint clears {obstacle.name} (portrait {portrait}).");
            }
        }

        [UnityTest]
        public IEnumerator PortraitPileCaptions_StayAboveTheHand()
        {
            yield return Open();
            yield return OverlayLayout(true);
            var hand = _renderer.HandOf(_renderer.Viewer);
            var handTop = hand.GetComponentsInChildren<CardView>()
                .Max(card => LocalBounds((RectTransform)card.transform, _layout.SafeArea).yMax);
            handTop = Mathf.Max(handTop, LocalBounds((RectTransform)hand.Find("Hand pip strip"), _layout.SafeArea).yMax);
            var captions = _renderer.GetComponentsInChildren<TMP_Text>()
                .Where(t => t.transform.parent.name == "Draw pile" || t.transform.parent.name == "Played Pile").ToArray();
            Assert.IsNotEmpty(captions);
            foreach (var caption in captions)
                Assert.Greater(LocalBounds(caption.rectTransform, _layout.SafeArea).yMin, handTop,
                    $"{caption.transform.parent.name}/{caption.name} stays above the hand.");
        }

        private void AssertTextFits(Transform root)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var text in root.GetComponentsInChildren<TMP_Text>())
            {
                if (!text.isActiveAndEnabled || text.GetComponentInParent<TMP_InputField>() != null) continue;
                text.ForceMeshUpdate();
                if (text.isTextOverflowing)
                    _typeOverflows.Add($"{text.transform.parent.name}/{text.name}: {text.text} (font {text.fontSize}, rect {text.rectTransform.rect.size}, preferred {text.GetPreferredValues()})");
            }
        }

        private IEnumerator OverlayLayout(bool portrait)
        {
            if (portrait)
                yield return SimulateDevice(DevicePlatform.Web, 360f, 720, 1280, new Rect(24f, 40f, 672f, 1200f));
            else
                yield return SimulateDevice(DevicePlatform.Desktop, 800f, 1920, 1080, new Rect(24f, 20f, 1872f, 1040f));
        }

        private void AssertOverlayFits()
        {
            foreach (RectTransform child in _renderer.OverlayArea)
                if (child.gameObject.activeInHierarchy) AssertInsideTheSafeArea(child);
            foreach (var button in _renderer.OverlayArea.GetComponentsInChildren<Button>())
                if (button.isActiveAndEnabled) AssertInsideTheSafeArea((RectTransform)button.transform);
        }

        private Button OverlayButton(string label) => _renderer.OverlayArea.GetComponentsInChildren<Button>()
            .Single(b => b.isActiveAndEnabled && b.LabelText() == label);

        /// <summary>The button labelled <paramref name="label"/> in the footer of the Payment Sheet.</summary>
        private Button SheetButton(string label) => _renderer.Sheet.Root.GetComponentsInChildren<Button>()
            .Single(b => b.isActiveAndEnabled && b.LabelText() == label);

        /// <summary>The Payment Sheet and its controls lie inside the safe area.</summary>
        private void AssertSheetFits()
        {
            Assert.IsNotNull(_renderer.Sheet, "The Payment Sheet is open.");
            AssertInsideTheSafeArea(_renderer.Sheet.Root);
            foreach (var button in _renderer.Sheet.Root.GetComponentsInChildren<Button>())
                if (button.isActiveAndEnabled) AssertInsideTheSafeArea((RectTransform)button.transform);
        }

        /// <summary>The cards the Payment Sheet shows picked: they glow and carry a check where they lie.</summary>
        private CardView[] PickedOnTheSheet() => _renderer.Sheet.Root.GetComponentsInChildren<CardView>()
            .Where(c => c.transform.Find("Chosen check") != null).ToArray();

        [UnityTest]
        public IEnumerator ATaxLevysStarSystemChoice_FitsBothLayouts_WithNoButtonTextCut()
        {
            _typeOverflows.Clear();
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                foreach (var levy in new[] { "tax.regional.draco-andromeda", "tax.universal" })
                {
                    var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
                    var card = session.Screen.Hand.First(c => c.Definition.Id == levy);
                    session.SelectCard(card.InstanceId);
                    session.ChoosePlay(0);
                    Assert.IsNotEmpty(session.Screen.SystemTaxOffers, levy);
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    AssertOverlayFits();
                    AssertTextFits(_renderer.OverlayArea);
                }
            }
            Assert.IsEmpty(string.Join("\n", _typeOverflows.Distinct()));
        }

        [UnityTest]
        public IEnumerator TargetChoicesAndConfirmations_FitBothLayouts_AndReportTheChosenTargets()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var systems = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
                var dual = systems.Screen.Hand.First(c => c.Definition.Kind == CardKind.DualPlanet);
                systems.DropCard(dual.InstanceId, DropZone.Table);
                Assert.Greater(systems.Screen.SelectableSystems.Count, 1);
                _renderer.Render(systems.Screen, false);
                yield return null;
                AssertOverlayFits();
                var system = systems.Screen.SelectableSystems.First();
                _renderer.SystemChosen += systems.SelectSystem;
                OverlayButton(StarSystems.Get(system).Name.ToUpperInvariant()).onClick.Invoke();
                _renderer.SystemChosen -= systems.SelectSystem;
                Assert.IsNull(systems.Screen.SelectedCard, "Choosing the Star System completes the dropped Planet's placement.");
                Assert.IsFalse(systems.Screen.Hand.Any(c => c.InstanceId == dual.InstanceId));
                Assert.IsTrue(systems.Screen.View.Tables[new PlayerId(0)].Any(g => g.System == system && g.Cards.Any(c => c.InstanceId == dual.InstanceId)));
                _renderer.Render(systems.Screen, false);
                yield return null;
                AssertOverlayFits();

                var players = HotSeatSession.Start(Scenarios.Find(Scenarios.ActionsToPlay).CreateGame(), openHands: true);
                players.DropCard(players.Screen.Hand.First(c => c.Definition.Id == "action.bounty").InstanceId, DropZone.PlayedPile);
                Assert.IsNotEmpty(players.Screen.SelectablePlayers);
                _renderer.Render(players.Screen, false);
                yield return null;
                AssertOverlayFits();
                var player = players.Screen.SelectablePlayers.First();
                _renderer.PlayerChosen += players.SelectPlayer;
                OverlayButton(players.Screen.NameOf(player).ToUpperInvariant()).onClick.Invoke();
                _renderer.PlayerChosen -= players.SelectPlayer;
                Assert.IsNotNull(players.Screen.Confirmation);
                _renderer.Render(players.Screen, false);
                yield return null;
                AssertOverlayFits();

                var cards = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
                cards.DropCard(cards.Screen.Hand.First(c => c.Definition.Id == "action.spy-satellite").InstanceId, DropZone.PlayedPile);
                Assert.IsNotEmpty(cards.Screen.HighlightedCards);
                _renderer.Render(cards.Screen, false);
                yield return null;
                AssertOverlayFits();
                var targetId = cards.Screen.HighlightedCards.First();
                var owner = cards.Screen.View.Tables.First(pair => pair.Value.Any(g => g.Cards.Any(c => c.InstanceId == targetId))).Key;
                Assert.IsNull(_renderer.CommPodDrawerOf(owner), "No drawer opens by itself for the choice.");
                _renderer.ToggleCommPod(owner);
                var drawer = _renderer.CommPodDrawerOf(owner);
                Assert.IsNotNull(drawer, "Zooming the Comm Pod holding the target shows its Planets for the choice.");
                var card = drawer.GetComponentsInChildren<CardPointer>().Single(p => p.name.EndsWith($"#{targetId}"));
                Assert.IsTrue(card.isActiveAndEnabled, "The target is visible in the opened Comm Pod.");
                _renderer.CardClicked += cards.ClickCard;
                card.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                _renderer.CardClicked -= cards.ClickCard;
                Assert.IsNotNull(cards.Screen.Confirmation);
                _renderer.Render(cards.Screen, false);
                yield return null;
                AssertOverlayFits();
            }
        }

        [UnityTest]
        public IEnumerator OpponentTurn_KeepsTheHandBrightAndDisablesEndTurn_EvenWhileWaitingForAI()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreNotEqual(session.Screen.Viewer, session.Screen.View.ActivePlayer);
            Assert.IsTrue(session.Screen.InputLocked, "The screen is waiting for the AI Player.");
            _renderer.Render(session.Screen, false);
            yield return null;
            var hand = _renderer.HandOf(session.Screen.Viewer);
            Assert.AreEqual(1f, hand.TryGetComponent<CanvasGroup>(out var waiting) ? waiting.alpha : 1f,
                "The whole hand stays bright on an opponent's turn.");
            Assert.IsFalse(_renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn").interactable);
            var ownTurn = HotSeatSession.Start(2, 7UL, openHands: true);
            _renderer.Render(ownTurn.Screen, false);
            yield return null;
            Assert.AreEqual(1f, hand.TryGetComponent<CanvasGroup>(out var bright) ? bright.alpha : 1f,
                "The hand stays bright on the viewer's turn too.");
        }

        [UnityTest]
        public IEnumerator PaymentAndDiscard_FitBothLayouts_AndConfirmOnlyAfterEnoughCardsAreChosen()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                foreach (var scenario in new[] { Scenarios.PaymentDue, Scenarios.OverTheHandLimit })
                {
                    var session = HotSeatSession.Start(Scenarios.Find(scenario).CreateGame(), openHands: true);
                    var payment = scenario == Scenarios.PaymentDue;
                    var choosingPlayer = session.Screen.Viewer;
                    Assert.AreEqual(payment ? DecisionPanel.Payment : DecisionPanel.Discard, session.Screen.Panel);
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    AssertOverlayFits();
                    Button Confirm(string label) => payment ? SheetButton(label) : OverlayButton(label);
                    Assert.IsFalse(Confirm(payment ? "PAY" : "DISCARD").interactable);
                    if (payment)
                    {
                        AssertSheetFits();
                        var sheet = _renderer.Sheet;
                        Assert.IsNotNull(sheet, "The viewer pays on the Payment Sheet.");
                        Assert.AreEqual($"{0} / {Crystals.Format(5)}", sheet.Meter.text, "The meter says what is picked of what is owed.");
                        Assert.IsFalse(SheetButton("UNDO").interactable);
                        var vault = sheet.VaultColumn.GetComponentsInChildren<CardView>();
                        Assert.IsNotEmpty(vault, "The Vault cards lie on the sheet to pick from.");
                        Assert.IsNotEmpty(sheet.PlanetGrid.GetComponentsInChildren<CardView>(),
                            "The Planets can be picked on the sheet.");
                        _renderer.CardClicked += session.ClickCard;
                        vault.First().GetComponent<CardPointer>().OnPointerClick(
                            new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                        Assert.AreEqual(1, session.Screen.ChosenCards.Count, "Tapping a Vault card chooses it.");
                        _renderer.Render(session.Screen, false);
                        yield return null;
                        Assert.AreEqual(1, PickedOnTheSheet().Length, "The chosen card glows and is checked where it lies on the sheet.");
                        // A second card, so Undo has more than one to return.
                        _renderer.Sheet.Root.GetComponentsInChildren<CardView>()
                            .First(c => !c.name.EndsWith("#" + session.Screen.ChosenCards[0]) && c.GetComponent<CardPointer>() != null)
                            .GetComponent<CardPointer>().OnPointerClick(
                            new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                        Assert.AreEqual(2, session.Screen.ChosenCards.Count, "Tapping another Vault card chooses it too.");
                        _renderer.Render(session.Screen, false);
                        yield return null;
                        _renderer.Undone += session.UnchooseAll;
                        SheetButton("UNDO").onClick.Invoke();
                        _renderer.Undone -= session.UnchooseAll;
                        _renderer.CardClicked -= session.ClickCard;
                        Assert.IsEmpty(session.Screen.ChosenCards, "UNDO returns every chosen card.");
                        _renderer.Render(session.Screen, false);
                        yield return null;
                    }
                    var discardCard = payment ? null : session.Screen.Hand.First();
                    if (discardCard != null) session.ClickCard(discardCard.InstanceId);
                    foreach (var id in session.Screen.SelectableCards.Where(id => !session.Screen.ChosenCards.Contains(id)).ToArray())
                    {
                        if (session.Screen.CanConfirm) break;
                        session.ClickCard(id);
                    }
                    Assert.IsTrue(session.Screen.CanConfirm);
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    AssertOverlayFits();
                    Assert.IsTrue(Confirm(payment ? "PAY" : "DISCARD").interactable);
                    if (payment)
                    {
                        AssertSheetFits();
                        var chosenValue = session.Screen.Vault.Concat(session.Screen.View.Tables[choosingPlayer].SelectMany(g => g.Cards))
                            .Where(c => session.Screen.ChosenCards.Contains(c.InstanceId)).Sum(c => c.Definition.CashValue);
                        Assert.AreEqual($"{chosenValue} / {Crystals.Format(5)}", _renderer.Sheet.Meter.text);
                        Assert.IsTrue(SheetButton("UNDO").interactable);
                    }
                    if (discardCard != null)
                    {
                        var bar = (RectTransform)_renderer.OverlayArea.Find("Bar");
                        var name = _renderer.OverlayArea.GetComponentsInChildren<TMP_Text>()
                            .Single(t => t.name == "Discard selection");
                        StringAssert.Contains(CardVisualDefaults.For(discardCard.Definition).DisplayName, name.text);
                        Assert.GreaterOrEqual(LocalBounds(name.rectTransform, _layout.SafeArea).yMin,
                            LocalBounds(bar, _layout.SafeArea).yMax);
                    }
                    var confirmed = false;
                    System.Action confirm = () => { confirmed = true; session.Confirm(); };
                    _renderer.Confirmed += confirm;
                    Confirm(payment ? "PAY" : "DISCARD").onClick.Invoke();
                    _renderer.Confirmed -= confirm;
                    Assert.IsTrue(confirmed);
                    session.PlaybackFinished();
                    Assert.AreNotEqual(payment ? DecisionPanel.Payment : DecisionPanel.Discard, session.Screen.Panel);
                    if (!payment)
                    {
                        Assert.AreNotEqual(choosingPlayer, session.Screen.Viewer, "Finishing the discard advances to the next player.");
                        Assert.AreEqual(CoreInfo.MaxHandSizeAtTurnEnd, session.Screen.View.OpponentHandSizes[choosingPlayer]);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator TheHandoffScreen_ShowsThePublicLedger_AboveTheNameOfThePlayerToTakeTheScreen([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return OverlayLayout(portrait);
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(),
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsNotNull(session.Screen.Ledger);

            _renderer.Render(session.Screen, false);
            yield return null;

            var panel = _renderer.GetComponentsInChildren<RectTransform>()
                .Single(r => r.name == "Payment Ledger" && r.GetComponent<CanvasGroup>() != null);
            AssertInsideTheSafeArea(panel);
            var name = _renderer.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Name" && t.transform.parent.name == "Handoff");
            Assert.IsFalse(Overlap(panel, name.rectTransform), "The ledger does not cover the name of the player to take the screen.");
            Assert.IsNull(_renderer.Ledger, "The ledger of the game screen stays away while the game is hidden.");
            Assert.IsEmpty(panel.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled),
                "Nobody pays from the Handoff Screen.");
            Assert.IsNull(OnScreenText.WhyUnreadable(panel.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Title"),
                (RectTransform)Object.FindFirstObjectByType<DeviceLayout>().transform), "The ledger's title is readable.");
        }

        private static bool Overlap(RectTransform a, RectTransform b)
        {
            var corners = new Vector3[4];
            a.GetWorldCorners(corners);
            var first = Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
            b.GetWorldCorners(corners);
            var second = Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
            return first.Overlaps(second);
        }

        [UnityTest]
        public IEnumerator ThePaymentAmountAndPaidProgress_AreReadableOnScreen_InBothLayouts_AndFollowTheChosenCards()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var screen = (RectTransform)_layout.transform;
                string Read(string name, string expected)
                {
                    var text = _renderer.Sheet.Root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);
                    if (expected != null) Assert.AreEqual(expected, text.text);
                    return OnScreenText.WhyUnreadable(text, screen);
                }
                Assert.IsNull(Read("Headline", null), "Control: who charges how much is readable.");
                Assert.IsNull(Read("Meter", $"{0} / {Crystals.Format(5)}"), $"The meter is readable (portrait {portrait}).");

                foreach (var id in session.Screen.SelectableCards.ToArray())
                {
                    session.ClickCard(id);
                    if (session.Screen.CanConfirm) break;
                }
                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var chosen = session.Screen.Vault.Concat(session.Screen.View.Tables[session.Screen.Viewer].SelectMany(g => g.Cards))
                    .Where(c => session.Screen.ChosenCards.Contains(c.InstanceId)).Sum(c => c.Definition.CashValue);
                Assert.IsNull(Read("Meter", $"{chosen} / {Crystals.Format(5)}"), $"The meter is readable after choosing (portrait {portrait}).");
            }
        }

        [UnityTest]
        public IEnumerator EveryCommPod_ShowsTheOpponentsVaultValueReadably_InBothLayouts()
        {
            yield return Open(3);
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var screen = (RectTransform)_layout.transform;
                var viewer = session.Screen.Viewer;
                var seen = 0;
                foreach (var player in session.Screen.View.Tables.Keys.Where(p => p != viewer))
                {
                    var pod = _renderer.CommPodOf(player);
                    if (pod == null) continue;
                    var text = pod.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Vault");
                    Assert.AreEqual($"Vault {Crystals.Format(session.Screen.View.VaultValue(player))}", text.text);
                    Assert.IsNull(OnScreenText.WhyUnreadable(text, screen), $"{player}'s Vault value is readable (portrait {portrait}).");
                    var name = pod.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Name");
                    Assert.LessOrEqual(name.fontSize, 22f, $"{player}'s name keeps the pod's heading size (portrait {portrait}).");
                    Assert.LessOrEqual(name.rectTransform.rect.height, 30f, $"{player}'s name stays on its line (portrait {portrait}).");
                    seen++;
                }
                Assert.Greater(seen, 0, "At least one Comm Pod is drawn.");
            }
        }

        [UnityTest]
        public IEnumerator PauseAndHandoff_KeepTheirControlsInsideBothLayouts_AndResumeTheGame()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var pause = Object.FindFirstObjectByType<PauseScreen>();
                pause.Open();
                yield return null;
                Assert.IsTrue(pause.IsPaused);
                AssertEveryControlInsideTheSafeArea();
                AssertCoversTheWholeScreen("Backdrop");
                pause.Back();
                Assert.IsFalse(pause.IsPaused);

                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame());
                Assert.IsTrue(session.Screen.ShowsHandoffScreen);
                _renderer.Render(session.Screen, false);
                yield return null;
                AssertEveryControlInsideTheSafeArea();
                AssertCoversTheWholeScreen("Handoff cover");
                var handoff = _renderer.GetComponentsInChildren<Button>()
                    .Single(b => b.name == "Confirm" && b.isActiveAndEnabled && b.transform.parent.name == "Handoff").transform.parent;
                Assert.IsNull(handoff.GetComponent<Image>(), "No flat panel behind the Handoff glass.");
                Assert.AreSame(Surfaces.LedgerGlass, handoff.Find("Glass").GetComponent<Image>().sprite);
                Assert.IsNotNull(handoff.Find("Glass rim"));
                Assert.IsNotNull(handoff.Find("Glass sheen"));
                Assert.IsNotNull(handoff.Find("Glass top edge"));
                Assert.IsEmpty(_renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardView>(),
                    "The previous hand is hidden until the new Human Player confirms.");
                var confirmed = false;
                System.Action confirm = () => { confirmed = true; session.ConfirmHandoff(); };
                _renderer.HandoffConfirmed += confirm;
                var button = _layout.GetComponentsInChildren<Button>().Single(b => b.name == "Confirm" && b.isActiveAndEnabled);
                button.onClick.Invoke();
                _renderer.HandoffConfirmed -= confirm;
                Assert.IsTrue(confirmed);
                Assert.IsFalse(session.Screen.ShowsHandoffScreen);
                _renderer.Render(session.Screen, false);
                yield return null;
                Assert.IsNotEmpty(_renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardView>());
            }
        }

        [UnityTest]
        public IEnumerator WinnerAndGameSummary_FitBothLayouts_AndPlayAgainStartsAnotherGame()
        {
            foreach (var portrait in new[] { false, true })
            {
                yield return Open();
                yield return OverlayLayout(portrait);
                var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
                var player = new PlayerId(0);
                var planet = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
                Assert.IsTrue(won.Execute(new PlacePlanet(player, planet.InstanceId, StarSystemId.Draco)).Accepted);
                var screen = HotSeatSession.Start(won, openHands: true).Screen;
                _renderer.Render(screen, false);
                yield return null;
                AssertOverlayFits();
                foreach (var card in _renderer.OverlayArea.GetComponentsInChildren<CardView>())
                    AssertInsideTheSafeArea((RectTransform)card.transform);
                var summary = _renderer.OverlayArea.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Game Summary");
                AssertInsideTheSafeArea(summary);
                var rows = summary.Cast<Transform>().Where(r => r.name != "Header").ToArray();
                Assert.AreEqual(screen.WinnerScreen.Summary.Count, rows.Length);
                Assert.AreEqual(screen.WinnerScreen.Winners.Count, rows.Count(r => r.name == "Winner row"));
                CollectionAssert.AreEqual(new[] { "PLAYER", "TURNS", "COLLECTED", "PLANETS TAKEN", "BLOCKED", "SYSTEMS", "VAULT" },
                    summary.Find("Header").GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray());
                var summaryBounds = LocalBounds(summary, _layout.SafeArea);
                foreach (var label in new[] { "PLAY AGAIN", "MAIN MENU" })
                {
                    var button = OverlayButton(label);
                    Assert.IsTrue(button.interactable);
                    Assert.GreaterOrEqual(summaryBounds.yMin, LocalBounds((RectTransform)button.transform, _layout.SafeArea).yMax - 0.5f);
                }
                var playedAgain = false;
                System.Action again = () => playedAgain = true;
                _renderer.PlayAgainChosen += again;
                OverlayButton("PLAY AGAIN").onClick.Invoke();
                _renderer.PlayAgainChosen -= again;
                Assert.IsTrue(playedAgain);
                yield return null;
                Assert.AreEqual(GameLaunch.GameScene, SceneManager.GetActiveScene().name);
            }
        }

        private static HotSeatSession ReceivedPlanetSession()
        {
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Card(string id) => definitions.First(c => c.Id == id);
            var deck = Enumerable.Repeat(Card("money.1"), 40).ToArray();
            deck[0] = Card("rogue.planet");
            deck[1] = Card("planet.orion");
            deck[2] = Card("action.spy-satellite");
            var game = Game.Create(2, deck, new Pcg32(1));
            var p0 = new PlayerId(0);
            var p1 = new PlayerId(1);
            int InHand(PlayerId player, string id) => game.ViewFor(player).Hand.First(c => c.Definition.Id == id).InstanceId;
            Assert.IsTrue(game.Execute(new PlacePlanet(p0, InHand(p0, "rogue.planet"), null)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(p0)).Accepted);
            var orion = InHand(p1, "planet.orion");
            Assert.IsTrue(game.Execute(new PlacePlanet(p1, orion, StarSystemId.Orion)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(p1)).Accepted);
            Assert.IsTrue(game.Execute(new PlaySpySatellite(p0, InHand(p0, "action.spy-satellite"), orion)).Accepted);
            Assert.IsTrue(game.Execute(new DeclineShields(p1)).Accepted);
            return HotSeatSession.Start(game, openHands: true);
        }

        [UnityTest]
        public IEnumerator ReceivedPlanetChoice_FitsBothLayouts_AndBothChoicesPlaceThePlanet()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                foreach (var onRogue in new[] { true, false })
                {
                    var session = ReceivedPlanetSession();
                    Assert.AreEqual(DecisionPanel.RoguePlanet, session.Screen.Panel);
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    AssertOverlayFits();
                    bool? chosen = null;
                    System.Action<bool> place = choice => { chosen = choice; session.PlaceReceivedPlanet(choice); };
                    _renderer.ReceivedPlanetPlaced += place;
                    OverlayButton(onRogue ? "ON ROGUE PLANET" : "AS USUAL").onClick.Invoke();
                    _renderer.ReceivedPlanetPlaced -= place;
                    Assert.AreEqual(onRogue, chosen);
                    session.PlaybackFinished();
                    Assert.AreEqual(onRogue ? 0 : 1, session.Screen.View.UnassignedRoguePlanets[new PlayerId(0)].Count);
                    Assert.AreEqual(onRogue ? 2 : 1, session.Screen.View.Tables[new PlayerId(0)].Single().Cards.Count);
                }
            }
        }

        [UnityTest]
        public IEnumerator PortraitOwnHoloFloor_StaysReadableAndClearOfTheVault(
            [Values(false, true)] bool phone)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open();
                var width = phone ? 720 : 552;
                var height = phone ? 1280 : 900;
                yield return SimulateDevice(phone ? DevicePlatform.Mobile : DevicePlatform.Desktop,
                    phone ? 360f : width, width, height, new Rect(0f, 0f, width, height));
                var session = HotSeatSession.Start(HoloFloorScreenTests.FiveGroupsWithPlanetSwap().CreateGame(), openHands: true);
                session.PlaybackFinished();
                _renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();

                var safe = _layout.SafeArea;
                var vault = LocalBounds(_renderer.VaultOf(session.Screen.Viewer), safe);
                var rival = _renderer.CommPodOf(new PlayerId(1)).GetComponentsInChildren<CardView>().Single();
                var rivalHeight = LocalBounds((RectTransform)rival.transform, safe).height;
                Assert.AreEqual(5, _renderer.FloorColumns.Count);
                foreach (var column in _renderer.FloorColumns)
                {
                    Assert.IsFalse(LocalBounds(column, safe).Overlaps(vault), $"{column.name} crosses the Vault dial.");
                    foreach (var planet in column.GetComponentsInChildren<CardView>())
                    {
                        var bounds = LocalBounds((RectTransform)planet.transform, safe);
                        Assert.Greater(bounds.height, rivalHeight, $"{planet.name} is larger than the Comm Pod card.");
                        Assert.GreaterOrEqual(bounds.height * width / 720f, 84f, $"{planet.name} meets the portrait minimum.");
                    }
                }

                session.SelectCard(session.Screen.Hand.Single(c => c.Definition.Id == "action.planet-swap").InstanceId);
                session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Swap Planets"));
                Assert.AreEqual(CardChoiceSide.Own, session.Screen.ChoiceSide);
                _renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                var planets = _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>())
                    .Where(c => session.Screen.SelectableCards.Any(id => c.name.EndsWith($"#{id}"))).ToArray();
                Assert.AreEqual(7, planets.Length, "Any of the viewer's Planets can be offered in the swap.");
                foreach (var planet in planets)
                {
                    var name = planet.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Name");
                    Assert.IsNull(OnScreenText.WhyUnreadable(name, safe), planet.name);
                    Assert.IsFalse(name.isTextOverflowing, name.text);
                    Assert.GreaterOrEqual(name.fontSize * name.transform.lossyScale.y * width / 720f, 10f, name.text);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator SevenPortraitHandCards_DoNotShrinkAsTheWindowWidens([Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open();
                var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), openHands: true);
                session.PlaybackFinished();
                Assert.AreEqual(7, session.Screen.Hand.Count);
                var widths = new List<float>();
                foreach (var width in new[] { 483, 552 })
                {
                    yield return SimulateDevice(DevicePlatform.Desktop, width, width, 900, new Rect(0f, 0f, width, 900f));
                    _renderer.Render(session.Screen, false);
                    Canvas.ForceUpdateCanvases();
                    var card = _renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardView>().First();
                    widths.Add(LocalBounds((RectTransform)card.transform, _layout.SafeArea).width * width / 720f);
                }
                Assert.GreaterOrEqual(widths[0], 94f, $"The narrow window keeps its seven-card hand readable at {textSize}.");
                Assert.GreaterOrEqual(widths[1], widths[0] - 0.5f, $"The wider window's hand cards are no smaller at {textSize}.");
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        internal static HotSeatSession ConfirmingACrowdedPlanetSwap()
        {
            var scenario = HoloFloorScreenTests.SevenPlanetGroups();
            var deck = scenario.Deck.ToArray();
            var definitions = DeckFactory.CreateDeck();
            deck[1] = definitions.First(d => d.Id == "action.planet-swap");
            deck[3] = definitions.First(d => d.Id == "planet.draco");
            var game = new Scenario(scenario.Name, scenario.Description, scenario.PlayerCount, deck, scenario.Script).CreateGame();
            var opponent = new PlayerId(0);
            var viewer = new PlayerId(1);
            Assert.IsTrue(game.Execute(new EndTurn(opponent)).Accepted);
            var own = game.ViewFor(viewer).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(viewer, own.InstanceId, StarSystemId.Draco)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            var floor = session.Screen.Opponents.Single().Floor;
            Assert.AreEqual(7, floor.Count);
            var target = floor.Last().Group.Cards.Single();
            session.SelectCard(session.Screen.Hand.Single(c => c.Definition.Id == "action.planet-swap").InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Swap Planets"));
            session.ClickCard(target.InstanceId);
            Assert.AreEqual(CardChoiceSide.Neither, session.Screen.ChoiceSide);
            Assert.IsTrue(session.Screen.CanConfirm);
            return session;
        }

        [UnityTest]
        public IEnumerator PlanetSwapConfirmation_ShowsTheLastOfSevenPlanetGroups()
        {
            yield return Open();
            var session = ConfirmingACrowdedPlanetSwap();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                _renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                var opponent = session.Screen.Opponents.Single();
                var group = opponent.Floor.Last().Group;
                var viewport = (RectTransform)_renderer.CommPodDrawerOf(opponent.Player).Find("Table viewport");
                var contents = viewport.GetChild(0);
                var card = contents.GetComponentsInChildren<CardView>().Single(c => c.Definition == group.Cards.Single().Definition);
                var bounds = LocalBounds((RectTransform)card.transform, viewport);
                Assert.GreaterOrEqual(bounds.xMin, viewport.rect.xMin - 0.5f);
                Assert.LessOrEqual(bounds.xMax, viewport.rect.xMax + 0.5f);
                Assert.GreaterOrEqual(bounds.yMin, viewport.rect.yMin - 0.5f);
                Assert.LessOrEqual(bounds.yMax, viewport.rect.yMax + 0.5f);
                var bar = (RectTransform)_renderer.OverlayArea.Find("Bar");
                Assert.IsFalse(LocalBounds((RectTransform)card.transform, _layout.SafeArea).Overlaps(LocalBounds(bar, _layout.SafeArea)));
            }
        }

        [UnityTest]
        public IEnumerator PlayMenu_FitsBothLayouts_AndCancelKeepsTheCardInHand()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
                var planet = session.Screen.Hand.First(c => c.Definition.Id == "planet.andromeda");
                session.ClickCard(planet.InstanceId);
                Assert.IsNotEmpty(session.Screen.PlayOptions);
                _renderer.Render(session.Screen, false);
                yield return null;
                AssertOverlayFits();
                var picture = _renderer.OverlayArea.GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith("Zoomed "));
                yield return PlayModeWait.Until(() => picture.transform.Find("How it works").gameObject.activeSelf, "the play card to land");
                var status = _renderer.TurnText.parent.GetComponentsInChildren<TMP_Text>()
                    .Single(t => t.text.Contains("choose how to play the card, or cancel."));
                var plays = (RectTransform)_renderer.TurnText.parent.Find("Plays left label");
                var pictureBounds = LocalBounds((RectTransform)picture.transform, _layout.SafeArea);
                Assert.IsFalse(pictureBounds.Overlaps(LocalBounds(status.rectTransform, _layout.SafeArea)));
                Assert.IsFalse(pictureBounds.Overlaps(LocalBounds(plays, _layout.SafeArea)));
                var cancelled = false;
                System.Action cancel = () => { cancelled = true; session.Cancel(); };
                _renderer.Cancelled += cancel;
                OverlayButton("CANCEL").onClick.Invoke();
                _renderer.Cancelled -= cancel;
                Assert.IsTrue(cancelled);
                Assert.IsNull(session.Screen.SelectedCard);
                Assert.IsTrue(session.Screen.Hand.Any(c => c.InstanceId == planet.InstanceId));
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_FitsBothLayouts_AndLetItThroughAcceptsTheAction()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
                var player = new PlayerId(0);
                var spy = game.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite);
                var target = game.ViewFor(player).Tables[new PlayerId(1)].SelectMany(g => g.Cards).First();
                Assert.IsTrue(game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId)).Accepted);
                var session = HotSeatSession.Start(game, openHands: true);
                Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
                _renderer.Render(session.Screen, false);
                yield return null;
                AssertOverlayFits();
                var accepted = false;
                System.Action accept = () => { accepted = true; session.AcceptAction(); };
                _renderer.ActionAccepted += accept;
                OverlayButton("LET IT THROUGH").onClick.Invoke();
                _renderer.ActionAccepted -= accept;
                Assert.IsTrue(accepted, "LET IT THROUGH emits the action response.");
                Assert.AreNotEqual(DecisionPanel.Shields, session.Screen.Panel);
            }
        }

        /// <summary>A session in which Player 1 has played a Spy Satellite on the Planet of Player 2, who has no Raise Shields.</summary>
        private static HotSeatSession SpyOnAPlayerWithoutShields(int turnTimerSeconds = 0)
        {
            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var player = new PlayerId(0);
            var spy = game.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite);
            var target = game.ViewFor(player).Tables[new PlayerId(1)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.andromeda");
            Assert.IsTrue(game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId)).Accepted);
            return HotSeatSession.Start(game, openHands: true, turnTimerSeconds: turnTimerSeconds);
        }

        private TMP_Text[] WindowTexts() => _renderer.OverlayArea.Find("Shields Window").GetComponentsInChildren<TMP_Text>();

        [UnityTest]
        public IEnumerator ShieldsWindow_IsABarAboveTheHand_NamesWhoWhatAndWhich_AndWithATurnTimerCountsDownInARing()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                // A Turn Timer of 40 s gives the window 20 s.
                var session = SpyOnAPlayerWithoutShields(turnTimerSeconds: 40);
                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var window = (RectTransform)_renderer.OverlayArea.Find("Shields Window");
                Assert.IsNotNull(window, "The Shields Window is open.");
                var bar = (RectTransform)window.Find("Decision bar");
                Assert.IsNotNull(bar, "The decision bar.");
                Assert.IsNotNull(bar.Find("Glass"), "It is drawn on the shared modal glass.");
                var barBox = Ui.BoundsIn(_renderer.OverlayArea, bar);
                var handBox = Ui.BoundsIn(_renderer.OverlayArea, _renderer.HandOf(session.Screen.Viewer));
                Assert.GreaterOrEqual(barBox.center.y, handBox.center.y, $"The bar sits above the hand (portrait {portrait}).");
                Assert.AreEqual(_renderer.OverlayArea.rect.center.x, barBox.center.x, 1f, $"Centred across the overlay (portrait {portrait}).");

                var texts = WindowTexts().Select(t => t.text).ToArray();
                CollectionAssert.Contains(texts, "PLAYER 1 · SPY SATELLITE", "Who acts and what it is.");
                CollectionAssert.Contains(texts, "Player 1 takes your Andromeda", "What it would do.");
                CollectionAssert.Contains(texts, "20", "The seconds left.");
                var ring = window.GetComponentsInChildren<Image>().Single(i => i.name == "Time ring");
                Assert.AreEqual(Image.Type.Filled, ring.type);
                Assert.AreEqual(Image.FillMethod.Radial360, ring.fillMethod);
                Assert.AreEqual(1f, ring.fillAmount, 1e-3f);

                session.TimePassed(3f);
                _renderer.ShowTimeLeft(session.Screen);
                Assert.AreEqual(17f / 20f, ring.fillAmount, 1e-3f, "The ring runs down.");
                CollectionAssert.Contains(WindowTexts().Select(t => t.text).ToArray(), "17");
                session.TimePassed(0.5f);
                _renderer.ShowTimeLeft(session.Screen);
                CollectionAssert.Contains(WindowTexts().Select(t => t.text).ToArray(), "17", "A part of a second still counts as the second it is in.");
                AssertOverlayFits();
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_WithoutATurnTimer_HasNoRing_AndNoButtonHasTheFocus()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var session = SpyOnAPlayerWithoutShields();
                // Something else holds the focus when the window opens, as a clicked button does.
                var stale = _renderer.GetComponentsInChildren<Button>().First(b => b.isActiveAndEnabled);
                EventSystem.current.SetSelectedGameObject(stale.gameObject);

                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var window = (RectTransform)_renderer.OverlayArea.Find("Shields Window");
                Assert.IsNotNull(window, "The Shields Window is open.");
                Assert.IsNull(window.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "Time ring"), "No countdown ring without a Turn Timer.");
                Assert.IsNull(window.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "Time track"));
                CollectionAssert.DoesNotContain(WindowTexts().Select(t => t.text).ToArray(), "20");
                Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
                var focus = EventSystem.current.currentSelectedGameObject;
                Assert.IsTrue(focus == null || !focus.transform.IsChildOf(window), "No button of the window has the focus.");
                Assert.IsNull(focus, "Nothing keeps the focus a key could confirm.");
                AssertOverlayFits();
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_WithoutRaiseShields_DisablesTheButton_AndSaysNotInHand()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                var session = SpyOnAPlayerWithoutShields();
                Assert.IsFalse(session.Screen.CanRaiseShields);
                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var raise = OverlayButton("RAISE SHIELDS");
                Assert.IsFalse(raise.interactable, "Raise Shields cannot be taken.");
                Assert.AreEqual(0f, raise.targetGraphic.color.a, "The unavailable button has no bright fill.");
                var note = WindowTexts().Single(t => t.text == "Not in hand");
                Assert.Greater(((RectTransform)raise.transform).position.y - note.rectTransform.position.y, 0f, "The note is under the button.");
                Assert.IsTrue(OverlayButton("LET IT THROUGH").interactable);
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_WithRaiseShields_EnablesTheButton_WithNoNote_AndNamesWhoRaisedShields()
        {
            yield return Open();
            foreach (var portrait in new[] { false, true })
            {
                yield return OverlayLayout(portrait);
                // Player 2 raises shields against Player 1's Bounty; Player 1 holds a Raise Shields too and is asked to restore it.
                var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
                var p0 = new PlayerId(0);
                var p1 = new PlayerId(1);
                var bounty = game.ViewFor(p0).Hand.First(c => c.Definition.ActionType == ActionType.Bounty);
                Assert.IsTrue(game.Execute(new PlayAction(p0, bounty.InstanceId, p1)).Accepted);
                var shield = game.ViewFor(p1).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields);
                Assert.IsTrue(game.Execute(new PlayRaiseShields(p1, shield.InstanceId)).Accepted);
                var session = HotSeatSession.Start(game, openHands: true);
                Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
                Assert.IsTrue(session.Screen.CanRaiseShields);

                _renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                Assert.IsTrue(OverlayButton("RAISE SHIELDS").interactable);
                Assert.AreEqual(CardPalette.Shield, OverlayButton("RAISE SHIELDS").targetGraphic.color);
                Assert.IsTrue(OverlayButton("LET IT GO").interactable);
                var texts = WindowTexts().Select(t => t.text).ToArray();
                CollectionAssert.DoesNotContain(texts, "Not in hand");
                CollectionAssert.Contains(texts, "PLAYER 2 · SHIELDS RAISED");
                CollectionAssert.Contains(texts, "Player 2 raised shields against your Bounty. Raise yours to restore it, or let it go.");
                Assert.IsFalse(texts.Any(text => text.Contains("the Bounty is cancelled")));

                var shields = _renderer.HandOf(p0).GetComponentsInChildren<CardJuice>().Where(c => c.name.StartsWith("action.raise-shields")).ToArray();
                Assert.IsNotEmpty(shields, "The viewer holds a Raise Shields.");
                foreach (var card in shields)
                    Assert.IsNotNull(card.transform.Find(ScreenRenderer.UsableGlowName), $"The Raise Shields in hand glows (portrait {portrait}).");
            }
        }

        /// <summary>A session in which Player 1 has played a Planet Swap of their Orion for the Andromeda Planet of Player 2, who is asked.</summary>
        private static (HotSeatSession Session, int Taken, int Given) SwapOnPlayer2()
        {
            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var player = new PlayerId(0);
            var view = game.ViewFor(player);
            var swap = view.Hand.First(c => c.Definition.ActionType == ActionType.PlanetSwap);
            var given = view.Tables[player].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.orion");
            var taken = view.Tables[new PlayerId(1)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.andromeda");
            Assert.IsTrue(game.Execute(new PlayPlanetSwap(player, swap.InstanceId, given.InstanceId, taken.InstanceId)).Accepted);
            return (HotSeatSession.Start(game, openHands: true, turnTimerSeconds: 60), taken.InstanceId, given.InstanceId);
        }

        private static bool Glows(CardView view, Color colour) => view != null && view.GetComponents<Outline>().Any(o => o.effectColor == colour);

        [UnityTest]
        public IEnumerator ShieldsWindow_OnTheTable_MarksThePlanets_DimsTheRest_AndLeavesTheHoloFloorUncovered()
        {
            _textSizeBefore = GameLaunch.Settings.TextSize;
            yield return Open();
            foreach (var size in new[] { TextSize.Percent100, TextSize.Percent130 })
            {
                GameLaunch.Settings.TextSize = size;
                GameLaunch.ApplyTextSettings();
                foreach (var portrait in new[] { false, true })
                {
                    yield return OverlayLayout(portrait);
                    var (session, taken, given) = SwapOnPlayer2();
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var where = $"(portrait {portrait}, text {size})";

                    Assert.IsTrue(Glows(_renderer.FindCard(taken), CardPalette.Hex("#FF4D6D")), "The Planet it takes glows red on the Holo Floor " + where);
                    Assert.IsTrue(Glows(_renderer.FindPodCard(given), Tokens.Colors.Accent), "The Planet it gives glows teal on the Comm Pod " + where);

                    var window = (RectTransform)_renderer.OverlayArea.Find("Shields Window");
                    Assert.IsNull(window.Find("Glass"), "No panel is drawn over the table " + where);
                    var dims = window.GetComponentsInChildren<Image>().Where(i => i.name == "Shields dim").ToArray();
                    Assert.IsNotEmpty(dims, "The rest of the screen dims " + where);
                    Assert.IsTrue(dims.All(d => !d.raycastTarget), "The dim takes no clicks " + where);
                    Assert.IsNotNull(window.Find("Played card"), "The played card shows beside the Comm Pod " + where);
                    Assert.IsNotEmpty(window.GetComponentsInChildren<Image>().Where(i => i.name == "Dot"), "Arrows show where the Planets go " + where);

                    var viewer = session.Screen.Viewer;
                    var floorCards = session.Screen.Floor.SelectMany(c => c.Stack)
                        .Select(c => Ui.BoundsIn(_renderer.OverlayArea, (RectTransform)_renderer.FindCard(c.InstanceId).transform)).ToArray();
                    Assert.IsNotEmpty(floorCards);
                    var bar = Ui.BoundsIn(_renderer.OverlayArea, (RectTransform)window.Find("Decision bar"));
                    var hand = Ui.BoundsIn(_renderer.OverlayArea, _renderer.HandOf(viewer));
                    Assert.IsFalse(floorCards.Any(c => c.Overlaps(bar)), "The bar is not over any Planet of the Holo Floor " + where + $" bar {bar} hand {Ui.BoundsIn(_renderer.OverlayArea, _renderer.HandOf(viewer))} cards {string.Join(";", floorCards)}");
                    Assert.GreaterOrEqual(bar.center.y, hand.center.y, "The bar sits above the hand " + where);
                    var played = Ui.BoundsIn(_renderer.OverlayArea, (RectTransform)window.Find("Played card"));
                    Assert.IsFalse(floorCards.Any(c => c.Overlaps(played)), "The played card is not over the Holo Floor " + where);
                    AssertOverlayFits();

                    var accepted = false;
                    System.Action accept = () => { accepted = true; session.AcceptAction(); };
                    _renderer.ActionAccepted += accept;
                    OverlayButton("LET IT THROUGH").onClick.Invoke();
                    _renderer.ActionAccepted -= accept;
                    Assert.IsTrue(accepted, "LET IT THROUGH works from the bar " + where);
                }
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_ToRestoreABounty_NeverOverlapsThePaymentLedger_InBothLayouts()
        {
            _textSizeBefore = GameLaunch.Settings.TextSize;
            yield return Open();
            foreach (var size in new[] { TextSize.Percent100, TextSize.Percent130 })
            {
                GameLaunch.Settings.TextSize = size;
                GameLaunch.ApplyTextSettings();
                foreach (var portrait in new[] { false, true })
                {
                    yield return OverlayLayout(portrait);
                    // Player 2 raised shields against Player 1's Bounty, whose Ledger is still open when Player 1 is asked to restore it.
                    var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
                    var p0 = new PlayerId(0);
                    var p1 = new PlayerId(1);
                    var bounty = game.ViewFor(p0).Hand.First(c => c.Definition.ActionType == ActionType.Bounty);
                    Assert.IsTrue(game.Execute(new PlayAction(p0, bounty.InstanceId, p1)).Accepted);
                    var shield = game.ViewFor(p1).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields);
                    Assert.IsTrue(game.Execute(new PlayRaiseShields(p1, shield.InstanceId)).Accepted);
                    var session = HotSeatSession.Start(game, openHands: true);
                    _renderer.Render(session.Screen, false);
                    yield return null;
                    Canvas.ForceUpdateCanvases();

                    var where = $"(portrait {portrait}, text {size})";
                    var bar = Ui.BoundsIn(_renderer.OverlayArea, (RectTransform)_renderer.OverlayArea.Find("Shields Window/Decision bar"));
                    if (_renderer.Ledger == null) continue;
                    var ledger = Ui.BoundsIn(_renderer.OverlayArea, _renderer.Ledger.Root);
                    Assert.IsFalse(bar.Overlaps(ledger), $"The bar and the Payment Ledger do not overlap {where}: bar {bar}, ledger {ledger}");
                }
            }
        }

        [UnityTest]
        public IEnumerator ShieldsWindow_ForATaxLevy_ShowsTheShortStatusLine_AndRaiseShieldsAndLetItGoButtons()
        {
            yield return Open();
            yield return OverlayLayout(false);
            // Player 2 raises shields against Player 1's Regional Tax Levy; Player 1 is asked to raise shields or let it go.
            var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var p0 = new PlayerId(0);
            var p1 = new PlayerId(1);
            var levy = game.ViewFor(p0).Hand.First(c => c.Definition.Kind == CardKind.RegionalTaxLevy);
            Assert.IsTrue(game.Execute(new PlayTaxLevy(p0, levy.InstanceId, StarSystemId.Draco, null)).Accepted);
            var shield = game.ViewFor(p1).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields);
            Assert.IsTrue(game.Execute(new PlayRaiseShields(p1, shield.InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);

            _renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => _renderer.PromptText.text == "Player 1: raise shields or let it go.", "the Tax Levy's Shield Chain status line");
            Canvas.ForceUpdateCanvases();

            Assert.AreEqual("Player 1: raise shields or let it go.", _renderer.PromptText.text);
            Assert.IsTrue(OverlayButton("RAISE SHIELDS").interactable);
            Assert.IsTrue(OverlayButton("LET IT GO").interactable);
        }

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            if (_textSizeBefore != null)
            {
                GameLaunch.Settings.TextSize = _textSizeBefore.Value;
                GameLaunch.ApplyTextSettings();
                _textSizeBefore = null;
            }
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(int players = 3)
        {
            GameLaunch.Setup = new GameSetup(players, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        /// <summary>
        /// Simulates the device and gives the canvas the shape of its window: the canvas is made a world-space canvas of the
        /// size the canvas scaler would give a window of this size, as the test runs without a screen of that shape.
        /// </summary>
        private IEnumerator SimulateDevice(DevicePlatform platform, float shorterSideDp, int width, int height, Rect safeArea)
        {
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            _layout.Simulate(platform, shorterSideDp, new Vector2Int(width, height), safeArea);
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
        }
        private static Rect LocalBounds(RectTransform rect, RectTransform within)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(c => (Vector2)within.InverseTransformPoint(c)).ToArray();
            return Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
        }

        private void AssertEveryControlInsideTheSafeArea()
        {
            var safe = _layout.SafeArea;
            var bounds = safe.rect;
            bool Inside(RectTransform rect) =>
                LocalBounds(rect, safe) is var r && r.xMin >= bounds.xMin - 1f && r.xMax <= bounds.xMax + 1f
                && r.yMin >= bounds.yMin - 1f && r.yMax <= bounds.yMax + 1f;

            foreach (var area in _layout.Areas.All)
            {
                Assert.Greater(area.rect.width, 0f, $"{area.name} has a width.");
                Assert.Greater(area.rect.height, 0f, $"{area.name} has a height.");
                Assert.IsTrue(Inside(area), $"{area.name} lies inside the safe area: {LocalBounds(area, safe)} within {bounds}.");
            }
            // Every button of the canvas, the overlays above the safe container (Handoff Screen, pause menu) included.
            foreach (var button in _layout.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled))
                Assert.IsTrue(Inside((RectTransform)button.transform), $"Button {button.name} lies inside the safe area: {LocalBounds((RectTransform)button.transform, safe)} within {bounds}.");
        }

        /// <summary>The dim or opaque backdrop of an overlay covers the whole screen, the notch included.</summary>
        private void AssertCoversTheWholeScreen(string backdropName)
        {
            var canvas = (RectTransform)_layout.transform;
            var backdrop = _layout.GetComponentsInChildren<Image>().Where(i => i.isActiveAndEnabled && i.name == backdropName).Select(i => i.rectTransform).ToArray();
            Assert.IsNotEmpty(backdrop, $"{backdropName} is shown.");
            var covered = LocalBounds(backdrop.Last(), canvas);
            Assert.LessOrEqual(covered.xMin, canvas.rect.xMin + 1f, backdropName);
            Assert.LessOrEqual(covered.yMin, canvas.rect.yMin + 1f, backdropName);
            Assert.GreaterOrEqual(covered.xMax, canvas.rect.xMax - 1f, backdropName);
            Assert.GreaterOrEqual(covered.yMax, canvas.rect.yMax - 1f, backdropName);
        }

        private void AssertTheGameIsShown(int opponents)
        {
            Assert.IsNotEmpty(_renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>(), "The hand is shown.");
            for (var i = 1; i <= opponents; i++)
                Assert.AreNotEqual("Opponents", _renderer.TableOf(new PlayerId(i)).name, $"Opponent {i} has a panel.");
        }

        [UnityTest]
        public IEnumerator OnAWideComputerWindow_TheGameIsLandscape_AcrossTheWholeScreen()
        {
            yield return Open();
            yield return SimulateDevice(DevicePlatform.Desktop, 800f, 1920, 1080, new Rect(0f, 0f, 1920f, 1080f));

            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.AreEqual(OrientationLock.None, _layout.Lock);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), _layout.SafeAreaFraction);
            Assert.AreEqual(DeviceLayout.LandscapeReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsFalse(_renderer.OneCommPodAtATime, "CommPods open independently on a computer.");
            AssertTheGameIsShown(2);
        }

        [UnityTest]
        public IEnumerator OnAPhone_TheGameIsPortrait_LockedToPortrait_WithEveryControlInsideTheNotchSafeArea()
        {
            yield return Open();
            var notch = new Rect(0f, 60f, 1080f, 2340f - 60f - 100f);

            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, notch);

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.Portrait, _layout.Lock);
            Assert.AreEqual(60f / 2340f, _layout.SafeAreaFraction.yMin, 0.0001f);
            Assert.AreEqual(1f - 100f / 2340f, _layout.SafeAreaFraction.yMax, 0.0001f);
            Assert.AreEqual(DeviceLayout.PortraitReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsTrue(_renderer.OneCommPodAtATime, "Opening an commPod closes the others on a phone.");
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator AnOpenedCommPod_KeepsItsDrawerInsideTheSafeArea_InBothLayouts()
        {
            yield return Open(5);
            var wide = new Rect(0f, 0f, 2560f, 1600f - 48f);
            yield return SimulateDevice(DevicePlatform.Mobile, 800f, 2560, 1600, wide);
            _renderer.ToggleCommPod(new PlayerId(1));
            _renderer.ToggleCommPod(new PlayerId(4));
            AssertEveryControlInsideTheSafeArea();
            AssertInsideTheSafeArea(_renderer.CommPodDrawerOf(new PlayerId(1)));
            AssertInsideTheSafeArea(_renderer.CommPodDrawerOf(new PlayerId(4)));

            yield return SimulateDevice(DevicePlatform.Web, 400f, 600, 1200, new Rect(0f, 0f, 600f, 1200f));
            var open = Enumerable.Range(1, 4).Select(i => new PlayerId(i)).Where(_renderer.IsCommPodOpen).ToArray();
            Assert.LessOrEqual(open.Length, 1, "Portrait shows one drawer at a time, also after a switch from landscape.");
            _renderer.ToggleCommPod(new PlayerId(4));
            AssertInsideTheSafeArea(_renderer.CommPodDrawerOf(new PlayerId(4)));
            AssertEveryControlInsideTheSafeArea();
        }

        private void AssertInsideTheSafeArea(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var bounds = _layout.SafeArea.rect;
            var r = LocalBounds(rect, _layout.SafeArea);
            Assert.GreaterOrEqual(r.xMin, bounds.xMin - 1f, rect.name);
            Assert.LessOrEqual(r.xMax, bounds.xMax + 1f, rect.name);
            Assert.GreaterOrEqual(r.yMin, bounds.yMin - 1f, rect.name);
            Assert.LessOrEqual(r.yMax, bounds.yMax + 1f, rect.name);
        }

        [UnityTest]
        public IEnumerator OnAPhone_WithRoundedCornersAtTheSides_EveryControlStaysInsideTheSafeArea()
        {
            yield return Open(5);
            var rounded = new Rect(48f, 60f, 1080f - 96f, 2340f - 60f - 100f);

            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, rounded);

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            AssertTheGameIsShown(4);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnATablet_TheGameIsLandscape_LockedToLandscape_InsideTheSafeArea()
        {
            yield return Open();
            var safe = new Rect(0f, 0f, 2560f, 1600f - 48f);

            yield return SimulateDevice(DevicePlatform.Mobile, 800f, 2560, 1600, safe);

            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.AreEqual(OrientationLock.Landscape, _layout.Lock);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnAPhone_TurningTheDeviceDoesNotReflowTheScreen()
        {
            yield return Open();
            var upright = new Rect(0f, 0f, 1080f, 2340f);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, upright);
            var version = _layout.Version;

            // The device reports a landscape window while a rotation is in flight; the locked layout holds.
            _layout.Simulate(DevicePlatform.Mobile, 360f, new Vector2Int(2340, 1080), new Rect(0f, 0f, 2340f, 1080f));
            yield return null;

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.Portrait, _layout.Lock);
            Assert.AreEqual(version, _layout.Version, "Nothing about the screen changed.");
        }

        [UnityTest]
        public IEnumerator ResizingAComputerWindow_AcrossThePortraitThreshold_ReflowsTheGameBothWays()
        {
            yield return Open();
            var belowThreshold = new Rect(0f, 0f, 601f, 900f);
            yield return SimulateDevice(DevicePlatform.Desktop, 601f, 601, 900, belowThreshold);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.IsFalse(_renderer.OneCommPodAtATime);

            yield return SimulateDevice(DevicePlatform.Desktop, 600f, 600, 900, new Rect(0f, 0f, 600f, 900f));
            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.None, _layout.Lock);
            Assert.AreEqual(DeviceLayout.PortraitReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsTrue(_renderer.OneCommPodAtATime);
            AssertTheGameIsShown(2);

            yield return SimulateDevice(DevicePlatform.Desktop, 601f, 601, 900, belowThreshold);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.AreEqual(DeviceLayout.LandscapeReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsFalse(_renderer.OneCommPodAtATime);
            AssertTheGameIsShown(2);
        }

        /// <summary>
        /// The parts of the game screen that depend on its layout (the panel under the LOG pill, the planet rim) follow the layout
        /// the device was given: a mobile device keeps its phone rule even when held in a shape (4:3) a computer's window would
        /// call landscape, and a narrow computer window of 552 x 900 is portrait for the whole screen.
        /// </summary>
        [UnityTest]
        public IEnumerator PartsOfThePortraitGame_FollowTheChosenLayout_OnA4To3PhoneAndANarrowDesktopWindow([Values(false, true)] bool mobile)
        {
            yield return Open();
            var width = mobile ? 1080 : 552;
            var height = mobile ? 1440 : 900;
            yield return SimulateDevice(mobile ? DevicePlatform.Mobile : DevicePlatform.Desktop, mobile ? 360f : 552f, width, height,
                new Rect(0f, 0f, width, height));

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout, "The device's rule picks portrait.");
            var pill = (RectTransform)Object.FindFirstObjectByType<MoveLogView>().transform;
            var place = LogPillSide.Position(pill, _renderer.VaultArea, 16f);
            Assert.AreEqual(-16f, place.x, 0.01f, "The panel hangs under the LOG pill, at the screen's right edge: the portrait placement.");
            Assert.Less(place.y, pill.anchoredPosition.y, "The panel is under the pill.");

            var horizon = Object.FindFirstObjectByType<PlanetHorizon>();
            var rim = (RectTransform)horizon.transform.Find("Planet rim");
            var sprite = rim.GetComponent<Image>().sprite;
            Assert.AreEqual(PlanetHorizon.RimSize(((RectTransform)horizon.transform).rect.size, sprite, ScreenLayout.Portrait).x, rim.sizeDelta.x, 0.5f,
                "The planet rim is drawn for the portrait layout.");
        }

        [UnityTest]
        public IEnumerator ResizingAWebWindow_SwitchesTheLayoutLive_AndTheGameKeepsWorking()
        {
            yield return Open();
            var wide = new Rect(0f, 0f, 1920f, 1080f);
            yield return SimulateDevice(DevicePlatform.Web, 400f, 1920, 1080, wide);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();

            yield return SimulateDevice(DevicePlatform.Web, 400f, 600, 1200, new Rect(0f, 0f, 600f, 1200f));
            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.None, _layout.Lock);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();

            yield return SimulateDevice(DevicePlatform.Web, 400f, 1920, 1080, wide);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator InPortrait_EveryPlayerCountFits_AndAWholeTableOfPlanetGroupsStaysInsideTheTableArea()
        {
            for (var players = 2; players <= 5; players++)
            {
                yield return Open(players);
                yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
                AssertTheGameIsShown(players - 1);
                AssertEveryControlInsideTheSafeArea();
            }

            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            var table = _renderer.TableOf(new PlayerId(0));
            var bounds = LocalBounds(table, _layout.SafeArea);
            Assert.AreEqual(2, _renderer.FloorColumns.Count);
            foreach (var node in _renderer.FloorColumns)
            {
                var nodeBounds = LocalBounds(node, _layout.SafeArea);
                Assert.GreaterOrEqual(nodeBounds.xMin, bounds.xMin - 1f, node.name);
                Assert.LessOrEqual(nodeBounds.xMax, bounds.xMax + 1f, node.name);
            }
        }

        private static void Redraw() => typeof(GameScreen).GetMethod("Redraw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(Object.FindFirstObjectByType<GameScreen>(), null);

        /// <summary>A two-player game in which the viewer has placed five Planets of five Star Systems over two turns.</summary>
        private static Scenario FivePlanetGroups()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            var ids = new[] { "planet.lyra", "planet.draco", "planet.orion", "planet.phoenix", "planet.cygnus" };
            var seats = new[] { 0, 2, 4, 6, 8 };
            for (var i = 0; i < ids.Length; i++) deck[seats[i]] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            var systems = new[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion, StarSystemId.Phoenix, StarSystemId.Cygnus };
            System.Func<Game, Command> Place(int i) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == ids[i]).InstanceId, systems[i]);
            return new Scenario("Five Planet Groups", "Five Planet Groups on the Holo Floor.", 2, deck, new System.Func<Game, Command>[]
            {
                Place(0), Place(1), Place(2), g => new EndTurn(viewer), g => new EndTurn(new PlayerId(1)), Place(3), Place(4),
            });
        }

        [UnityTest]
        public IEnumerator InPortrait_TheGameOverScreenKeepsItsButtonsInsideTheSafeArea()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);

            _renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;

            Assert.IsNotEmpty(_renderer.GetComponentsInChildren<Button>().Where(b => b.name == "PlayAgain"));
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnAPhoneWithACutoutAtOneSide_TheHandoffScreenKeepsItsButtonInsideTheSafeArea_AndHidesTheWholeScreen()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, new Rect(0f, 60f, 1080f - 240f, 2340f - 60f - 100f));

            _renderer.Render(HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame()).Screen, false);
            yield return null;

            Assert.IsNotEmpty(_layout.GetComponentsInChildren<Button>().Where(b => b.name == "Confirm"), "The Handoff Screen is shown.");
            AssertEveryControlInsideTheSafeArea();
            AssertCoversTheWholeScreen("Handoff cover");
        }

        [UnityTest]
        public IEnumerator OnAPhoneWithACutoutAtOneSide_ThePauseMenuKeepsItsButtonsInsideTheSafeArea_AndDimsTheWholeScreen()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, new Rect(0f, 60f, 1080f - 240f, 2340f - 60f - 100f));

            var pause = Object.FindFirstObjectByType<PauseScreen>();
            pause.Open();
            yield return null;

            Assert.IsTrue(pause.IsPaused);
            Assert.IsNotEmpty(_layout.GetComponentsInChildren<Button>().Where(b => b.name != "Pause" && b.isActiveAndEnabled), "The pause menu has buttons.");
            AssertEveryControlInsideTheSafeArea();
            AssertCoversTheWholeScreen("Backdrop");
            pause.Back();
        }
    }
}
