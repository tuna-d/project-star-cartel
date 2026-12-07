using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While the viewer pays from a crowded Vault the Table lies in two rows: the Vault as Value Stacks on top (at most one per
    /// Cash Value, highest first, labelled "N◆ ×count", with "N picked" under a stack that has any) and the Planet Groups under
    /// them at a scale of their own. A click on a stack picks its top unpicked card, a click on a picked card puts it back, and
    /// hovering a stack lifts a card with "+N◆". Portrait keeps the stacks in one row.
    /// </summary>
    public class ValueStackScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;
        private DeviceLayout _layout;
        private readonly List<int> _clicked = new List<int>();
        private bool _reduceMotion;

        [SetUp]
        public void RememberSettings() => _reduceMotion = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(bool portrait, bool narrowDesktop = false, int portraitHeight = 1560)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = narrowDesktop ? 552 : portrait ? 720 : 1920;
            // A phone as tall as today's are (1080 x 2340, as the screenshot tool draws it): two rows of Planet Groups under the stacks need the room.
            var height = narrowDesktop ? 900 : portrait ? portraitHeight : 1080;
            var layoutVersion = _layout.Version;
            var draws = _renderer.DrawCount;
            _layout.Simulate(portrait && !narrowDesktop ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return PlayModeWait.ForRedrawAfterSimulating(layoutVersion, draws);
            // From here on the test draws the screens; the game screen would draw its own over them.
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            Canvas.ForceUpdateCanvases();
            // The disabled game screen's own session would answer a click too; these screens are not its.
            typeof(ScreenRenderer).GetField(nameof(ScreenRenderer.CardClicked), BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_renderer, null);
            _clicked.Clear();
            _renderer.CardClicked += _clicked.Add;
        }

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private Rect Bounds(RectTransform rect) => GameAreas.LocalRect(CanvasRect, rect);

        private IEnumerator Draw(ScreenModel screen)
        {
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the screen to be drawn");
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>The Payment due scenario with the viewer's Table swapped for a crowded one.</summary>
        internal static ScreenModel Crowded(IReadOnlyCollection<int> chosen = null) =>
            CrowdedPayment(Scenarios.Find(Scenarios.PaymentDue), new[] { (5, 2), (4, 1), (3, 3), (2, 4), (1, 5) }, 6, chosen);

        /// <summary>Ten Vault cards and seven Planet Groups while the payer can still respond to the demand.</summary>
        internal static ScreenModel CrowdedLandscape()
        {
            var scenario = Scenarios.Find(Scenarios.PaymentDue);
            var pending = new Scenario(scenario.Name, scenario.Description, scenario.PlayerCount, scenario.Deck,
                scenario.Script.Take(scenario.Script.Count - 1).ToArray());
            return CrowdedPayment(pending, new[] { (10, 1), (5, 2), (4, 1), (3, 3), (2, 1), (1, 2) }, 7, null);
        }

        private static ScreenModel CrowdedPayment(Scenario scenario, (int Value, int Copies)[] stacks, int groupCount,
            IReadOnlyCollection<int> chosen)
        {
            var paying = HotSeatSession.Start(scenario.CreateGame(), openHands: true).Screen;
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Definition(string id) => definitions.First(d => d.Id == id);
            var id = 5000;
            var vault = new List<Card>();
            foreach (var (value, copies) in stacks)
                for (var i = 0; i < copies; i++) vault.Add(new Card(id++, Definition($"money.{value}")));
            var groups = new List<PlanetGroup>();
            foreach (var planet in new[] { "planet.draco", "planet.lyra", "planet.orion", "planet.cygnus", "planet.phoenix", "planet.aquila", "planet.pegasus" }.Take(groupCount))
            {
                var definition = Definition(planet);
                groups.Add(new PlanetGroup(definition.Systems[0], new[] { new Card(id++, definition), new Card(id++, definition) }));
            }
            var view = paying.View;
            var tables = view.Tables.ToDictionary(t => t.Key, t => t.Value);
            tables[paying.Viewer] = groups;
            var vaults = view.Vaults.ToDictionary(t => t.Key, t => t.Value);
            vaults[paying.Viewer] = vault;
            var unassigned = view.UnassignedRoguePlanets.ToDictionary(t => t.Key, t => t.Value);
            unassigned[paying.Viewer] = new Card[0];
            var crowded = new PlayerView(view.Viewer, view.Hand, view.OpponentHandSizes, tables, unassigned, vaults, view.DrawPileSize,
                view.PlayedPile, view.ActivePlayer, view.PlaysThisTurn, view.PendingDecision, view.ActionsToResolve, view.ReceivedPlanets, view.Outcome);
            var floor = FloorColumn.Of(crowded, paying.Viewer);
            var selectable = vault.Concat(groups.SelectMany(g => g.Cards)).Select(c => c.InstanceId).ToArray();
            return ScreenModels.WithTable(paying, crowded, vault, floor, selectable, chosen?.ToArray() ?? new int[0]);
        }

        private static string LabelOf(RectTransform stack) => stack.Find("Label").GetComponent<TMP_Text>().text;

        [UnityTest]
        public IEnumerator CrowdedPortraitPayment_ScrollsReadablePlanetsBelowFixedStacks([Values(false, true)] bool narrowDesktop)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open(portrait: true, narrowDesktop: narrowDesktop, portraitHeight: 1280);
                var screen = CrowdedLandscape();
                yield return Draw(screen);
                yield return PlayModeWait.Until(() => !_renderer.PaymentMotionPlaying, "the payment tray to settle");
                Assert.That(_renderer.FloorColumns, Has.Count.EqualTo(7));
                Assert.That(screen.Vault, Has.Count.EqualTo(10));
                foreach (var stack in _renderer.PaymentVaultStacks)
                {
                    Assert.That(Bounds(stack).width, Is.GreaterThanOrEqualTo(99.9f));
                    Assert.IsNull(OnScreenText.WhyUnreadable(stack.Find("Label").GetComponent<TMP_Text>(), CanvasRect));
                }
                foreach (var column in _renderer.FloorColumns)
                {
                    var cards = column.GetComponentsInChildren<CardView>();
                    for (var i = 0; i < cards.Length; i++)
                    {
                        var card = cards[i];
                        Assert.That(Bounds((RectTransform)card.transform).width, Is.GreaterThanOrEqualTo(119.9f), card.name);
                        foreach (var path in new[] { "Face/NamePlate", "CashBadge" })
                        {
                            var band = (RectTransform)card.transform.Find(path);
                            Assert.IsTrue(band.gameObject.activeInHierarchy, card.name);
                            if (i + 1 < cards.Length)
                                Assert.That(Bounds(band).yMin, Is.GreaterThanOrEqualTo(Bounds((RectTransform)cards[i + 1].transform).yMax - 0.5f));
                        }
                    }
                }

                var scroll = _renderer.FloorColumns[0].GetComponentInParent<ScrollRect>();
                Assert.IsNotNull(scroll);
                Assert.IsTrue(scroll.verticalScrollbar.gameObject.activeInHierarchy);
                Assert.That(Bounds(scroll.viewport).height, Is.GreaterThan(168f), "A full minimum-size Planet card fits in the viewport.");
                var stackBounds = Bounds(_renderer.PaymentVaultColumn);
                var lastColumn = _renderer.FloorColumns.Last();
                var before = Bounds(lastColumn);
                var firstCard = _renderer.FloorColumns[0].GetComponentInChildren<CardView>();
                var drag = new ExtendedPointerEventData(EventSystem.current) { pointerId = 1, pointerType = UIPointerType.Touch };
                var dragTarget = ExecuteEvents.GetEventHandler<IDragHandler>(firstCard.gameObject);
                ExecuteEvents.Execute(dragTarget, drag, ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.Execute(dragTarget, drag, ExecuteEvents.beginDragHandler);
                drag.position += Vector2.up * 60f;
                ExecuteEvents.Execute(dragTarget, drag, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(dragTarget, drag, ExecuteEvents.endDragHandler);
                Assert.That(Bounds(lastColumn).yMin, Is.GreaterThan(before.yMin), "A swipe beginning on a Planet scrolls its section.");
                scroll.verticalNormalizedPosition = 1f;
                ExecuteEvents.ExecuteHierarchy(lastColumn.gameObject,
                    new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -100f) }, ExecuteEvents.scrollHandler);
                Canvas.ForceUpdateCanvases();
                Assert.That(Bounds(lastColumn).yMin, Is.GreaterThan(before.yMin));
                Assert.AreEqual(stackBounds, Bounds(_renderer.PaymentVaultColumn));

                var target = lastColumn.GetComponentsInChildren<CardView>().Last();
                var id = screen.Floor.Last().Stack.Last().InstanceId;
                Assert.IsTrue(Bounds(scroll.viewport).Contains(Bounds((RectTransform)target.transform).center));
                target.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));
                Assert.That(_clicked, Is.EqualTo(new[] { id }));
                yield return Draw(ScreenModels.WithTable(screen, screen.View, screen.Vault, screen.Floor, screen.SelectableCards.ToArray(), new[] { id }));
                var picked = _renderer.FindCard(id);
                scroll = picked.GetComponentInParent<ScrollRect>();
                Assert.IsNotNull(picked.transform.Find("Chosen check"));
                Assert.IsTrue(Bounds(scroll.viewport).Contains(Bounds((RectTransform)picked.transform).center));
                picked.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));
                Assert.That(_clicked, Is.EqualTo(new[] { id, id }));

                yield return Draw(HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true).Screen);
                Assert.IsFalse(_renderer.PaymentVaultColumn.parent.GetComponentsInChildren<Scrollbar>().Any(bar => bar.isActiveAndEnabled));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }


        [UnityTest]
        public IEnumerator CrowdedLandscapePayment_GivesThePlanetRowMuchMoreHeightThanTheTrayHadWithoutPlanets_AndLeavesTheLedgerWhole()
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open(false);
                var screen = CrowdedLandscape();
                yield return Draw(screen);
                yield return PlayModeWait.Until(() => !_renderer.PaymentMotionPlaying, "the payment tray to settle");

                var tray = Bounds(_renderer.TableOf(screen.Viewer));
                var stackRow = Bounds(_renderer.PaymentVaultColumn).height;
                var planetRow = tray.height - stackRow;

                // The tray as the layout gives it to a Table without Planets, which is what it was before the Planet Groups got more room.
                var areas = _layout.Areas;
                areas.PlaceForPayment(ScreenLayout.Landscape, true, paymentHasPlanets: false);
                Canvas.ForceUpdateCanvases();
                var trayWithoutPlanets = Bounds(_renderer.TableOf(screen.Viewer));
                var baselinePlanetRow = trayWithoutPlanets.height - stackRow;
                areas.PlaceForPayment(ScreenLayout.Landscape, true, paymentHasPlanets: true);
                Canvas.ForceUpdateCanvases();

                Assert.That(planetRow, Is.GreaterThanOrEqualTo(1.3f * baselinePlanetRow),
                    $"The Planet row is {planetRow} px; a tray without the extra room leaves it {baselinePlanetRow} px.");

                // The extra room comes from the compact header and the tighter Ledger rows; at this Text Size the Ledger still shrinks a little
                // to fit its room, but its controls keep at least 88 % of their size.
                var ledger = _renderer.Ledger;
                const float leastLedgerScale = 0.88f;
                Assert.That(ledger.Root.localScale.x, Is.GreaterThanOrEqualTo(leastLedgerScale), "The Ledger is shrunk only a little to make room.");
                foreach (var button in ledger.ViewerRow.GetComponentsInChildren<Button>())
                    Assert.That(Bounds((RectTransform)button.transform).height, Is.GreaterThanOrEqualTo(leastLedgerScale * 44f - 0.1f), button.name);
                Assert.That(Bounds(ledger.Root).yMin, Is.GreaterThanOrEqualTo(tray.yMax), "The Ledger ends above the tray.");
                Assert.That(Bounds((RectTransform)_renderer.HandButton.transform).yMax, Is.LessThan(tray.yMin));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator CrowdedLandscapePayment_GivesPlanetCardsMoreRoomAndClearsTheControls()
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                yield return Open(false);
                var screen = CrowdedLandscape();
                yield return Draw(screen);
                yield return PlayModeWait.Until(() => !_renderer.PaymentMotionPlaying, "the payment tray to settle");

                Assert.That(screen.Vault, Has.Count.EqualTo(10));
                Assert.That(_renderer.FloorColumns, Has.Count.EqualTo(7));
                // At 130% the old tray rendered the same two-card stacks with only two groups at 81.7 px wide.
                const float minimumCardWidth = 100f;
                foreach (var column in _renderer.FloorColumns)
                {
                    var cards = column.GetComponentsInChildren<CardView>();
                    for (var i = 0; i < cards.Length; i++)
                    {
                        var card = cards[i];
                        Assert.That(Bounds((RectTransform)card.transform).width, Is.GreaterThanOrEqualTo(minimumCardWidth), card.Definition.Id);
                        foreach (var path in new[] { "Face/NamePlate", "CashBadge" })
                        {
                            var band = (RectTransform)card.transform.Find(path);
                            Assert.IsTrue(band.gameObject.activeInHierarchy, $"{card.Definition.Id} shows {band.name}.");
                            if (i + 1 < cards.Length)
                                Assert.That(Bounds(band).yMin, Is.GreaterThanOrEqualTo(Bounds((RectTransform)cards[i + 1].transform).yMax - 0.5f),
                                    $"{card.Definition.Id} shows all of {band.name} above the next card.");
                        }
                    }
                }

                var tray = Bounds((RectTransform)_renderer.FloorColumns[0].parent.Find("Table tray"));
                var controls = _renderer.Ledger.ViewerRow.GetComponentsInChildren<Button>();
                Assert.That(controls.Select(button => button.name),
                    Is.SupersetOf(new[] { "AUTO-PICK", "UNDO", "RAISE SHIELDS", "PAY" }));
                foreach (var button in controls)
                    Assert.That(Bounds((RectTransform)button.transform).yMin, Is.GreaterThan(tray.yMax), button.name);
                Assert.That(Bounds((RectTransform)_renderer.HandButton.transform).yMax, Is.LessThan(tray.yMin));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static IEnumerable<CardView> AllCards(ScreenRenderer renderer) =>
            renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>()
                .Concat(renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()));

        [UnityTest]
        public IEnumerator PayingFromACrowdedVault_ShowsOneStackPerCashValue_HighestFirst_InOneRowOverThePlanets([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var stacks = _renderer.PaymentVaultStacks;
            CollectionAssert.AreEqual(new[] { "Stack 5", "Stack 4", "Stack 3", "Stack 2", "Stack 1" }, stacks.Select(s => s.name));
            CollectionAssert.AreEqual(new[] { 2, 1, 3, 4, 5 }, screen.VaultStacks.Select(s => s.Count));
            Assert.LessOrEqual(stacks.Count, 6, "At most one stack per Cash Value, so never more than six.");
            var bounds = stacks.Select(Bounds).ToArray();
            for (var i = 1; i < bounds.Length; i++) Assert.Less(bounds[i - 1].xMax, bounds[i].xMin + 1f, "The stacks lie side by side, highest value first.");
            Assert.AreEqual(bounds[0].yMax, bounds.Max(b => b.yMax), 1f);
            Assert.IsTrue(bounds.All(b => Mathf.Abs(b.yMax - bounds[0].yMax) < 1f), "The stacks share one row.");
            foreach (var column in _renderer.FloorColumns)
                Assert.GreaterOrEqual(bounds.Min(b => b.yMin), Bounds(column).yMax - 1f, $"The stacks lie over {column.name}.");
        }

        [UnityTest]
        public IEnumerator EachStackLabelAndTopCard_AreOnScreenAndUncovered([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var canvas = CanvasRect.rect;
            for (var i = 0; i < screen.VaultStacks.Count; i++)
            {
                var data = screen.VaultStacks[i];
                var stack = _renderer.PaymentVaultStacks[i];
                Assert.AreEqual($"{Crystals.Format(data.CashValue)} \u00D7{data.Count}", LabelOf(stack));
                var label = Bounds((RectTransform)stack.Find("Label"));
                var top = _renderer.FindCard(data.TopUnpicked.InstanceId);
                var topBounds = Bounds((RectTransform)top.transform);
                Assert.IsTrue(canvas.Contains(topBounds.min) && canvas.Contains(topBounds.max), $"The top card of {stack.name} is on screen.");
                Assert.IsTrue(canvas.Contains(label.min) && canvas.Contains(label.max), $"The label of {stack.name} is on screen.");
                Assert.AreEqual(stack.GetComponentsInChildren<CardView>().Last(), top, "The top card is the last drawn, so nothing covers it in its stack.");
                foreach (var other in _renderer.PaymentVaultStacks.Where(s => s != stack))
                {
                    Assert.IsFalse(Bounds(other).Overlaps(topBounds), $"{other.name} does not cover the top card of {stack.name}.");
                    Assert.IsFalse(Bounds(other).Overlaps(label), $"{other.name} does not cover the label of {stack.name}.");
                }
                foreach (var planet in _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()))
                {
                    Assert.IsFalse(Bounds((RectTransform)planet.transform).Overlaps(topBounds), $"{planet.name} does not cover the top card of {stack.name}.");
                    Assert.IsFalse(Bounds((RectTransform)planet.transform).Overlaps(label), $"{planet.name} does not cover the label of {stack.name}.");
                }
            }
        }

        [UnityTest]
        public IEnumerator ThePlanetRow_IsScaledByItsOwnRow_NeverByTheVault_AndNoPlanetOverlapsAStack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var planet = _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()).First();
            var planetScale = Bounds((RectTransform)planet.transform).width / 200f;
            // The old tray, with the 15 Vault cards cascading in a column of their own: that column set the scale of every column.
            var tray = Bounds(_renderer.TableOf(screen.Viewer));
            var today = ScreenRenderer.VaultColumnTrayScale(portrait ? ScreenLayout.Portrait : ScreenLayout.Landscape, 6, 15, tray.width, tray.height);
            Assert.Greater(planetScale, today * 1.25f, "The Planet Groups are clearly larger than the crowded Vault would leave them.");
            // The tray is only 454 px tall in landscape (1080 p), so these are close to what its height allows; they were 0.33 and 0.25 before the caption shared the stacks' label line.
            Assert.GreaterOrEqual(planetScale, portrait ? 0.33f : 0.37f, "The Planet Groups are drawn at a readable size.");
            var stackScale = Bounds((RectTransform)_renderer.PaymentVaultStacks[0].GetComponentInChildren<CardView>().transform).width / 200f;
            Assert.GreaterOrEqual(stackScale, portrait ? 0.27f : 0.29f, "The Value Stacks are drawn at a readable size.");
            foreach (var card in _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()))
            foreach (var stack in _renderer.PaymentVaultStacks)
                Assert.IsFalse(Bounds((RectTransform)card.transform).Overlaps(Bounds(stack)), $"{card.name} does not overlap {stack.name}.");
        }

        [UnityTest]
        public IEnumerator AClickOnAStack_PicksItsTopUnpickedCard_AndAClickOnAPickedCardPutsItBack()
        {
            yield return Open(false);
            var screen = Crowded();
            yield return Draw(screen);
            var ones = screen.VaultStacks.Single(s => s.CashValue == 1);

            // Any unpicked card of the stack picks the stack's top one.
            Tap(_renderer.FindCard(ones.Cards.First().InstanceId));
            CollectionAssert.AreEqual(new[] { ones.TopUnpicked.InstanceId }, _clicked);

            var picked = ones.Cards.Take(2).Select(c => c.InstanceId).ToArray();
            yield return Draw(Crowded(picked));
            var stack = _renderer.PaymentVaultStacks.Single(s => s.name == "Stack 1");
            Assert.AreEqual("2 picked", stack.Find("Picked").GetComponent<TMP_Text>().text, "The picked count shows under the stack.");
            Assert.IsNull(_renderer.PaymentVaultStacks.Single(s => s.name == "Stack 5").Find("Picked"), "A stack with nothing picked shows no count.");
            _clicked.Clear();
            Tap(_renderer.FindCard(picked[0]));
            CollectionAssert.AreEqual(new[] { picked[0] }, _clicked, "A picked card puts itself back.");
        }

        [UnityTest]
        public IEnumerator HoveringAStack_LiftsACardAndShowsItsValue()
        {
            yield return Open(false);
            var screen = Crowded();
            yield return Draw(screen);
            var five = screen.VaultStacks.Single(s => s.CashValue == 5);
            var top = _renderer.FindCard(five.TopUnpicked.InstanceId);
            var rect = (RectTransform)top.transform;
            var rest = rect.anchoredPosition.y;

            ExecuteEvents.Execute(top.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return PlayModeWait.Until(() => rect.anchoredPosition.y > rest + 0.5f
                && top.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Hover value"), "the stack's top card to lift and show its value");
            Assert.AreEqual("+" + Crystals.Format(5), top.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Hover value").text);
        }

        [Test]
        public void TheCardStepClamp_HasAMinimumNoLargerThanItsMaximum([Values(false, true)] bool revealingPlates)
        {
            var (min, max) = ScreenRenderer.CardStepRange(revealingPlates);
            Assert.LessOrEqual(min, max);
            Assert.Greater(min, 0f);
        }

        private static void Tap(CardView card) =>
            card.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));
    }
}
