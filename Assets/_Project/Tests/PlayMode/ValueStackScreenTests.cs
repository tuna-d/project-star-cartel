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
    /// The Payment Sheet's Vault and Planets while the viewer pays from a crowded Vault: the Vault as Value Stacks (at most one per
    /// Cash Value, highest first, each labelled "N◆ ×count" over its own pile of cards) and the Planet Groups in a grid under their Group
    /// Headers at a scale of their own. A touch on a card picks it, a touch on a picked card puts it back. Portrait keeps the stacks in a
    /// row over a scrolling grid, with the Pay button fixed below.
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

        private static string LabelOf(SheetStackView stack) => stack.Label.text;

        private IEnumerable<CardView> SheetCards() => _renderer.Sheet.Root.GetComponentsInChildren<CardView>();

        private CardView CardOnSheet(int id) => SheetCards().Single(c => c.name.EndsWith("#" + id));

        [UnityTest]
        public IEnumerator CrowdedPortraitPayment_DrawsAReadableSheet([Values(false, true)] bool narrowDesktop)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open(portrait: true, narrowDesktop: narrowDesktop, portraitHeight: 1280);
                var screen = CrowdedLandscape();
                yield return Draw(screen);
                var sheet = _renderer.Sheet;
                Assert.IsNotNull(sheet, "The viewer pays on the Payment Sheet.");
                Assert.That(sheet.Groups, Has.Count.EqualTo(7));
                Assert.That(screen.Vault, Has.Count.EqualTo(10));
                Assert.That(sheet.Stacks.Select(s => Bounds(s.Label.rectTransform).yMin).Distinct().Count(), Is.EqualTo(1),
                    "All Value Stack labels share one row.");
                var scroll = sheet.PlanetGrid.GetComponentInChildren<ScrollRect>();
                Assert.That(scroll, Is.Not.Null,
                    "The crowded table scrolls without shrinking the Planet cards to fit.");
                Assert.That(scroll.verticalScrollbar, Is.Not.Null);
                CollectionAssert.IsEmpty(SheetTestSupport.UnreadableTexts(_renderer, CanvasRect, t => !t.transform.IsChildOf(scroll.content)),
                    "The fixed text of the sheet is readable.");
                foreach (var stack in sheet.Stacks)
                {
                    Assert.IsTrue(Within(Bounds(sheet.VaultColumn), Bounds(stack.Label.rectTransform)), stack.Label.text);
                    Assert.IsFalse(stack.Label.isTextOverflowing, stack.Label.text);
                }
                var labels = sheet.Stacks.Select(stack => GlyphBounds(stack.Label)).ToArray();
                for (var i = 1; i < labels.Length; i++)
                    Assert.GreaterOrEqual(labels[i].xMin - labels[i - 1].xMax, 8f, "Adjacent stack labels have a visible gap.");
                var viewport = Bounds(scroll.viewport);
                var caption = sheet.PlanetGrid.Find("Planets caption").GetComponent<TMP_Text>();
                Assert.GreaterOrEqual(Bounds(caption.rectTransform).yMin, viewport.yMax, "The viewport starts below the Planets caption.");
                var footer = Bounds(sheet.Footer);
                var pay = Bounds((RectTransform)sheet.Pay.transform);
                var hand = Bounds((RectTransform)_renderer.HandButton.transform);
                Assert.AreEqual(footer.width, pay.width, 0.5f, "Pay fills the bottom row.");
                Assert.AreEqual(Bounds((RectTransform)sheet.Undo.transform).yMin, hand.yMin, 0.5f, "HAND sits beside the other secondary controls.");
                Assert.Greater(hand.yMin, pay.yMax, "Pay lies below the secondary controls.");
                Assert.Greater(viewport.yMin, footer.yMax, "The footer has its own room below the scrolling Planets.");
                Assert.IsTrue(Within(footer, hand), "HAND stays inside the footer.");

                var scrollDistance = scroll.content.rect.height - scroll.viewport.rect.height;
                foreach (var group in sheet.Groups)
                {
                    scroll.verticalNormalizedPosition = 1f;
                    var distance = viewport.yMax - Bounds(group.Column).yMax;
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(1f - distance / scrollDistance);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(Within(viewport, Bounds(group.Header)), group.Column.name + " header fits inside the viewport.");
                    foreach (var card in group.Cards.Select(CardOnSheet))
                    {
                        var cardRect = (RectTransform)card.transform;
                        var cardWidth = Bounds(cardRect).width;
                        Assert.That(cardWidth, Is.GreaterThanOrEqualTo(120f - 0.5f), card.name);
                        foreach (var faceText in PlanetNameAndValue(card))
                        {
                            Assert.IsTrue(Within(viewport, Bounds(faceText.rectTransform)), card.name + " " + faceText.name);
                            Assert.IsNull(OnScreenText.WhyUnreadable(faceText, CanvasRect), card.name + " " + faceText.name);
                            Assert.IsFalse(faceText.isTextOverflowing, card.name + " " + faceText.name);
                            Assert.GreaterOrEqual(faceText.fontSize * cardWidth / cardRect.rect.width, OnScreenText.MinimumSize,
                                card.name + " " + faceText.name + " renders at a readable size on the scaled card.");
                        }
                    }
                }
                Assert.AreEqual(sheet.Model.Picked.Count, 0);

                scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -20f) });
                Canvas.ForceUpdateCanvases();
                var firstName = PlanetNameAndValue(CardOnSheet(sheet.Groups.First().Cards.First())).First();
                Assert.Greater(Bounds(firstName.rectTransform).yMin, viewport.yMax, "The first Planet has moved above the viewport.");
                Assert.IsTrue(firstName.canvasRenderer.cull, "The scrolled Planet is clipped below the fixed Planets caption.");
                Assert.IsFalse(caption.canvasRenderer.cull, "The Planets caption remains visible while scrolling.");
                Assert.AreEqual(footer, Bounds(sheet.Footer), "Scrolling leaves the footer fixed.");

                var id = screen.Floor.Last().Stack.Last().InstanceId;
                var target = CardOnSheet(id);
                Assert.IsTrue(Within(viewport, Bounds((RectTransform)target.transform)), "The last Planet is reachable after scrolling.");
                Tap(target);
                Assert.That(_clicked, Is.EqualTo(new[] { id }));
                yield return Draw(ScreenModels.WithTable(screen, screen.View, screen.Vault, screen.Floor, screen.SelectableCards.ToArray(), new[] { id }));
                var picked = CardOnSheet(id);
                Assert.IsNotNull(picked.transform.Find("Chosen check"));
                Assert.IsTrue(Within(viewport, Bounds((RectTransform)picked.transform)), "Picking leaves the Planet in view so it can be put back.");
                Tap(picked);
                Assert.That(_clicked, Is.EqualTo(new[] { id, id }));
                yield return Draw(screen);
                Assert.IsNull(CardOnSheet(id).transform.Find("Chosen check"));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        private Rect GlyphBounds(TMP_Text text)
        {
            text.ForceMeshUpdate();
            var glyphs = text.textBounds;
            var low = CanvasRect.InverseTransformPoint(text.transform.TransformPoint(glyphs.min));
            var high = CanvasRect.InverseTransformPoint(text.transform.TransformPoint(glyphs.max));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        private static IEnumerable<TMP_Text> PlanetNameAndValue(CardView card)
        {
            foreach (var name in card.GetComponentsInChildren<TMP_Text>().Where(text => text.name is "Name" or "NameSecond"))
                yield return name;
            yield return card.transform.Find("CashBadge").GetComponentInChildren<TMP_Text>();
        }

        [UnityTest]
        public IEnumerator CrowdedLandscapePayment_At1920x1080And130PercentText_KeepsEveryTextAndControlReadable()
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open(false);
                var screen = CrowdedLandscape();
                yield return Draw(screen);
                var sheet = _renderer.Sheet;

                Assert.IsNotNull(sheet, "The viewer pays on the Payment Sheet.");
                Assert.That(screen.Vault, Has.Count.EqualTo(10));
                Assert.That(sheet.Groups, Has.Count.EqualTo(7));
                var root = Bounds(sheet.Root);
                Assert.IsTrue(Within(CanvasRect.rect, root), "The sheet lies on the screen.");
                CollectionAssert.IsEmpty(SheetTestSupport.UnreadableTexts(_renderer, CanvasRect), "Every text of the sheet is readable.");

                // Every Value Stack's label lies over its own pile, readable.
                foreach (var stack in sheet.Stacks)
                {
                    var label = Bounds(stack.Label.rectTransform);
                    foreach (var id in stack.Cards)
                    {
                        var card = Bounds((RectTransform)CardOnSheet(id).transform);
                        Assert.That(label.yMin, Is.GreaterThanOrEqualTo(card.yMax - 0.5f), $"{stack.Label.text} lies over its own pile.");
                        Assert.That(card.xMin, Is.GreaterThanOrEqualTo(label.xMin - 0.5f), $"{stack.Label.text} starts where its pile does.");
                    }
                }

                // The Planet Groups: Group Headers over readable cards, and the cards keep room to read their names and values.
                const float minimumCardWidth = 90f;
                foreach (var group in sheet.Groups)
                {
                    Assert.IsNotNull(group.Header, "Each column lies under a header.");
                    var cards = group.Cards.Select(CardOnSheet).ToArray();
                    for (var i = 0; i < cards.Length; i++)
                    {
                        var card = cards[i];
                        Assert.That(Bounds((RectTransform)card.transform).width, Is.GreaterThanOrEqualTo(minimumCardWidth), card.name);
                        foreach (var path in new[] { "Face/NamePlate", "CashBadge" })
                        {
                            var band = (RectTransform)card.transform.Find(path);
                            Assert.IsTrue(band.gameObject.activeInHierarchy, $"{card.name} shows {band.name}.");
                            if (i + 1 < cards.Length)
                                Assert.That(Bounds(band).yMin, Is.GreaterThanOrEqualTo(Bounds((RectTransform)cards[i + 1].transform).yMax - 0.5f),
                                    $"{card.name} shows all of {band.name} above the next card.");
                        }
                    }
                }

                // The footer's controls all show, lie in the footer and do not lie on each other.
                var footer = Bounds(sheet.Footer);
                var controls = new[] { sheet.Undo, sheet.AutoPick, sheet.RaiseShields, sheet.Pay }.Where(b => b != null).ToArray();
                Assert.That(controls, Has.Length.EqualTo(4), "UNDO, AUTO-PICK, RAISE SHIELDS and PAY.");
                for (var i = 0; i < controls.Length; i++)
                {
                    var bounds = Bounds((RectTransform)controls[i].transform);
                    Assert.IsTrue(Within(footer, bounds), $"{controls[i].LabelText()} {bounds} lies in the footer {footer}.");
                    var label = controls[i].GetComponentInChildren<TMP_Text>();
                    label.ForceMeshUpdate();
                    Assert.IsFalse(label.isTextTruncated, $"{controls[i].LabelText()} shows its whole name.");
                    for (var j = i + 1; j < controls.Length; j++)
                        Assert.IsFalse(bounds.Overlaps(Bounds((RectTransform)controls[j].transform)), $"{controls[i].LabelText()} and {controls[j].LabelText()} do not overlap.");
                }
                var hand = Bounds((RectTransform)_renderer.HandButton.transform);
                foreach (var button in controls)
                    Assert.IsFalse(hand.Overlaps(Bounds((RectTransform)button.transform)), $"{button.LabelText()} does not lie under the HAND button.");
                Assert.IsTrue(Within(footer, hand), $"The HAND button {hand} lies in the footer {footer}.");
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator PayingFromACrowdedVault_ShowsOneStackPerCashValue_HighestFirst([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var stacks = _renderer.Sheet.Stacks;
            CollectionAssert.AreEqual(new[] { 5, 4, 3, 2, 1 }, screen.VaultStacks.Select(s => s.CashValue));
            CollectionAssert.AreEqual(new[] { 2, 1, 3, 4, 5 }, screen.VaultStacks.Select(s => s.Count));
            CollectionAssert.AreEqual(screen.VaultStacks.Select(s => s.Label), stacks.Select(LabelOf), "Highest value first, each labelled value and count.");
            Assert.LessOrEqual(stacks.Count, 6, "At most one stack per Cash Value, so never more than six.");
            // Reading order (left to right, then down) is highest value first.
            var cells = stacks.Select(s => Bounds(s.Pile)).ToArray();
            for (var i = 1; i < cells.Length; i++)
                Assert.IsTrue(cells[i].yMax < cells[i - 1].yMax - 1f || cells[i].xMin > cells[i - 1].xMin + 1f, "The stacks follow each other in reading order.");
            foreach (var group in _renderer.Sheet.Groups)
                foreach (var cell in cells)
                    Assert.IsFalse(cell.Overlaps(Bounds(group.Column)), "A Planet column never lies over a Value Stack.");
        }

        [UnityTest]
        public IEnumerator EachStackLabelAndTopCard_AreOnScreenAndUncovered([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var canvas = CanvasRect.rect;
            var stacks = _renderer.Sheet.Stacks;
            for (var i = 0; i < screen.VaultStacks.Count; i++)
            {
                var data = screen.VaultStacks[i];
                var stack = stacks[i];
                Assert.AreEqual($"{Crystals.Format(data.CashValue)} \u00D7{data.Count}", LabelOf(stack));
                var label = Bounds(stack.Label.rectTransform);
                var top = CardOnSheet(data.TopUnpicked.InstanceId);
                var topBounds = Bounds((RectTransform)top.transform);
                Assert.IsTrue(canvas.Contains(topBounds.min) && canvas.Contains(topBounds.max), $"The top card of {stack.Label.text} is on screen.");
                Assert.IsTrue(canvas.Contains(label.min) && canvas.Contains(label.max), $"The label of {stack.Label.text} is on screen.");
                Assert.AreEqual(stack.Pile.GetComponentsInChildren<CardView>().Last(), top, "The top card is the last drawn, so nothing covers it in its stack.");
                foreach (var other in stacks.Where(s => s != stack))
                {
                    Assert.IsFalse(Bounds(other.Pile).Overlaps(topBounds), $"{other.Label.text} does not cover the top card of {stack.Label.text}.");
                    Assert.IsFalse(Bounds(other.Pile).Overlaps(label), $"{other.Label.text} does not cover the label of {stack.Label.text}.");
                }
            }
        }

        [UnityTest]
        public IEnumerator ThePlanetGrid_IsScaledByItsOwnGrid_NeverByTheVault_AndNoPlanetOverlapsAStack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = Crowded();
            yield return Draw(screen);

            var sheet = _renderer.Sheet;
            var planet = CardOnSheet(sheet.Groups.First().Cards.First());
            var planetScale = Bounds((RectTransform)planet.transform).width / 200f;
            Assert.GreaterOrEqual(planetScale, 0.4f, "The Planet Groups are drawn at a readable size.");
            var stackScale = Bounds((RectTransform)CardOnSheet(sheet.Stacks[0].Cards[0]).transform).width / 200f;
            Assert.GreaterOrEqual(stackScale, 0.25f, "The Value Stacks are drawn at a readable size.");
            foreach (var group in sheet.Groups)
            foreach (var id in group.Cards)
            foreach (var stack in sheet.Stacks)
                Assert.IsFalse(Bounds((RectTransform)CardOnSheet(id).transform).Overlaps(Bounds(stack.Pile)), $"Card {id} does not overlap {stack.Label.text}.");
        }

        [UnityTest]
        public IEnumerator ATouchOnACard_PicksIt_AndATouchOnAPickedCardPutsItBack()
        {
            yield return Open(false);
            var screen = Crowded();
            yield return Draw(screen);
            var ones = screen.VaultStacks.Single(s => s.CashValue == 1);

            // A card is picked where it lies: the touch names that very card.
            Tap(CardOnSheet(ones.Cards.First().InstanceId));
            CollectionAssert.AreEqual(new[] { ones.Cards.First().InstanceId }, _clicked);

            var picked = ones.Cards.Take(2).Select(c => c.InstanceId).ToArray();
            yield return Draw(Crowded(picked));
            foreach (var id in picked)
            {
                Assert.IsNotNull(CardOnSheet(id).transform.Find("Chosen check"), "A picked card is checked where it lies.");
                Assert.IsNotNull(CardOnSheet(id).GetComponent<Outline>(), "A picked card glows.");
            }
            Assert.AreEqual(picked.Length, SheetTestSupport.PickedCards(_renderer).Length, "Only the picked cards are checked.");
            _clicked.Clear();
            Tap(CardOnSheet(picked[0]));
            CollectionAssert.AreEqual(new[] { picked[0] }, _clicked, "A picked card puts itself back.");
        }

        [Test]
        public void TheCardStepClamp_HasAMinimumNoLargerThanItsMaximum([Values(false, true)] bool revealingPlates)
        {
            var (min, max) = ScreenRenderer.CardStepRange(revealingPlates);
            Assert.LessOrEqual(min, max);
            Assert.Greater(min, 0f);
        }

        /// <summary>Whether <paramref name="inner"/> lies inside <paramref name="outer"/>, edges included (a pixel's half apart).</summary>
        private static bool Within(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;

        private static void Tap(CardView card) =>
            card.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));
    }
}
