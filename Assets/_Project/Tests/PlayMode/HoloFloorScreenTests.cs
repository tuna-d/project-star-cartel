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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The viewer's Table on the Game scene as the Holo Floor: columns of face-up cards in the order the Planet Groups
    /// were started, each under its label, in one row in landscape and two in portrait; the floor as the Drop Zone that
    /// starts a new Planet Group; and a column's popover.
    /// </summary>
    public class HoloFloorScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;
        private Mouse _mouse;

        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberMotion() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
        }

        private IEnumerator Open(string scenario, int players, bool portrait, int landscapeWidth = 1920) =>
            Open(Scenarios.Find(scenario), players, portrait, landscapeWidth);

        /// <summary>Opens the scenario on a simulated desktop (landscape) or phone (portrait) screen in world space.</summary>
        private IEnumerator Open(Scenario scenario, int players, bool portrait, int landscapeWidth = 1920)
        {
            GameLaunch.Setup = new GameSetup(scenario, openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, players).ToArray());
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : landscapeWidth;
            var height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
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
            yield return WaitForPlayback();
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Opens the scenario on the scene's own overlay canvas, with a mouse to click through the Input System.</summary>
        private IEnumerator OpenWithMouse(string scenario, int players = 2)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(scenario), openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, players).ToArray());
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return WaitForPlayback();
        }

        private static IEnumerator WaitForPlayback()
        {
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            yield return null;
        }

        private IEnumerator Click(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        private static Vector2 Centre(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        /// <summary>A text of a column's label (or of any other drawing), never one of the cards' own texts.</summary>
        private static TMP_Text TextNamed(Transform root, string name) => (root.Find("Label") ?? root).GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);

        /// <summary>A point on a column's label, which opens its popover: its cards may have clicks of their own.</summary>
        private static Vector2 LabelPoint(RectTransform column) => RectTransformUtility.WorldToScreenPoint(null, column.TransformPoint(new Vector2(column.rect.center.x, column.rect.yMax - 8f)));

        private static TMP_Text TaxOf(RectTransform column) => column.Find("Label/Tax/Amount").GetComponent<TMP_Text>();

        private static int Count(Transform root, string name) => root.GetComponentsInChildren<Image>().Count(i => i.name == name);

        private static int CardsIn(RectTransform column) =>
            column.GetComponentsInChildren<CardView>().Count(card => card.transform.parent == column);

        [UnityTest]
        public IEnumerator TheColumns_AppearInTheOrderStarted_WithTheirLabels_InBothLayouts([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var columns = _renderer.FloorColumns;

            CollectionAssert.AreEqual(new[] { "Column Lyra", "Column Phoenix", "Column Draco" }, columns.Select(c => c.name));
            CollectionAssert.AreEqual(new[] { "LYRA", "PHOENIX", "DRACO" }, columns.Select(c => TextNamed(c, "System").text));
            Assert.AreEqual(CardPalette.SystemColour(StarSystemId.Draco), TextNamed(columns[2], "System").color, "The name is in the Star System's colour.");
            CollectionAssert.AreEqual(new[] { "2/2", "2/2", "1/2" }, columns.Select(c => TextNamed(c, "Held").text));
            CollectionAssert.AreEqual(new[] { Crystals.Format(2 + CoreInfo.SpaceStationTax), Crystals.Format(2), Crystals.Format(StarSystems.Get(StarSystemId.Draco).TaxTable[0]) },
                columns.Select(c => TaxOf(c).text));
            CollectionAssert.AreEqual(new[] { true, true, false }, columns.Select(c => c.Find("Label/Star") != null), "A Complete System carries a star.");
            CollectionAssert.AreEqual(new[] { true, true, false }, columns.Select(c => c.Find("Complete glow") != null), "A Complete System glows.");
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, columns.Select(CardsIn), "The Planets and the Space Station lie face up.");
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, columns.Select(c => Count(c, "Missing") + Count(c, "Winning outline")),
                "One faint outline per missing Planet.");
            var lyra = columns[0].GetComponentsInChildren<CardView>().Select(c => c.name).ToArray();
            StringAssert.StartsWith("action.space-station#", lyra.Last(), "The add-on lies after the Planets.");
        }

        [UnityTest]
        public IEnumerator TheUnassignedRoguePlanets_LieTogetherInTheLastColumn_WithNoTax([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PlanetsToPlace, 2, portrait);

            var columns = _renderer.FloorColumns;

            CollectionAssert.AreEqual(new[] { "Column Orion", "Column Unassigned" }, columns.Select(c => c.name));
            Assert.AreEqual("UNASSIGNED", TextNamed(columns[1], "System").text);
            Assert.IsNull(columns[1].Find("Label/Tax"), "Unassigned Rogue Planets demand no Tax.");
            Assert.AreEqual(1, CardsIn(columns[1]));
            Assert.AreSame(columns[1], _renderer.DropAreaOf(DropZone.OfUnassignedRoguePlanet(0)));
        }

        [UnityTest]
        public IEnumerator InLandscape_TheColumnsLieInOneRow_AndInPortraitInTwo([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var tops = _renderer.FloorColumns.Select(c => Bounds(c).yMax).ToArray();

            if (portrait)
            {
                Assert.AreEqual(tops[0], tops[1], 0.5f, "Lyra and Phoenix share the first row.");
                Assert.Less(tops[2], tops[0] - 1f, "Draco starts the second row, below.");
            }
            else Assert.IsTrue(tops.All(t => Mathf.Abs(t - tops[0]) < 0.5f), "One row.");
            var lefts = _renderer.FloorColumns.Select(c => Bounds(c).xMin).ToArray();
            Assert.Less(lefts[0], lefts[1], "The first row runs in order from the left.");
        }

        /// <summary>A two-player game in which the viewer has placed seven Planets of seven Star Systems over three turns.</summary>
        private static Scenario SevenPlanetGroups()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            var ids = new[] { "planet.lyra", "planet.draco", "planet.orion", "planet.phoenix", "planet.cygnus", "planet.andromeda", "planet.cassiopeia" };
            var seats = new[] { 0, 2, 4, 6, 8, 10, 11 };
            for (var i = 0; i < ids.Length; i++) deck[seats[i]] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            var systems = new[]
            {
                StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion, StarSystemId.Phoenix, StarSystemId.Cygnus, StarSystemId.Andromeda,
                StarSystemId.Cassiopeia,
            };
            System.Func<Game, Command> Place(int i) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == ids[i]).InstanceId, systems[i]);
            System.Func<Game, Command> end = g => new EndTurn(viewer);
            System.Func<Game, Command> other = g => new EndTurn(new PlayerId(1));
            // The opponent banks two Money so that their hand is back to seven when their second turn ends.
            System.Func<Game, Command> vault = g => new PlayToVault(new PlayerId(1), g.ViewFor(new PlayerId(1)).Hand.First(c => c.Definition.Id == "money.1").InstanceId);
            return new Scenario("Seven Planet Groups", "Seven Planet Groups on the Holo Floor.", 2, deck, new[]
            {
                Place(0), Place(1), Place(2), end, other, Place(3), Place(4), Place(5), end, vault, vault, other, Place(6),
            });
        }

        [UnityTest]
        public IEnumerator ManyColumns_ShrinkToFitTheFloor_WithoutOverlapping_BetweenTheCommPodsAndTheHand([Values(false, true)] bool portrait)
        {
            yield return Open(SevenPlanetGroups(), 2, portrait);
            Assert.AreEqual(7, _renderer.FloorColumns.Count, "The scenario puts seven Planet Groups on the Table.");

            var safe = Bounds(_layout.SafeArea);
            var floor = Bounds(_renderer.HoloFloor);
            Assert.AreEqual(safe.center.x, floor.center.x, 1f, "The floor is horizontally centred.");
            Assert.LessOrEqual(floor.yMax, Bounds(_renderer.CommPodOf(new PlayerId(1))).yMin + 0.5f, "The floor lies under the Comm Pods.");
            Assert.GreaterOrEqual(floor.yMin, Bounds(_renderer.HandOf(new PlayerId(0))).yMax - 0.5f, "The floor lies above the hand.");
            Assert.IsFalse(floor.Overlaps(Bounds(_renderer.DrawPile)), "The floor clears the deck.");
            Assert.IsFalse(floor.Overlaps(Bounds((RectTransform)GameObject.Find("Move log").transform)), "The floor clears the Move Log bubble.");
            var columns = _renderer.FloorColumns.Select(Bounds).ToArray();
            foreach (var column in columns)
            {
                Assert.GreaterOrEqual(column.xMin, floor.xMin - 1f);
                Assert.LessOrEqual(column.xMax, floor.xMax + 1f);
                Assert.GreaterOrEqual(column.yMin, floor.yMin - 1f);
                Assert.LessOrEqual(column.yMax, floor.yMax + 1f);
            }
            for (var a = 0; a < columns.Length; a++)
                for (var b = a + 1; b < columns.Length; b++)
                    Assert.IsFalse(columns[a].Overlaps(columns[b]), $"Columns {a} and {b} overlap.");
        }

        /// <summary>The widest empty space between two neighbouring columns of one row, and the narrowest.</summary>
        private (float Smallest, float Largest) ColumnGaps()
        {
            var gaps = new System.Collections.Generic.List<float>();
            var columns = _renderer.FloorColumns.Select(Bounds).ToArray();
            for (var i = 0; i + 1 < columns.Length; i++)
                if (Mathf.Abs(columns[i].yMax - columns[i + 1].yMax) < 0.5f) gaps.Add(columns[i + 1].xMin - columns[i].xMax);
            return (gaps.Min(), gaps.Max());
        }

        [UnityTest]
        public IEnumerator AtFullSize_TheColumnsStandAThirdOfACardWidthApart([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();

            Assert.AreEqual(cardWidth / 3f, gaps.Smallest, 0.5f);
            Assert.AreEqual(cardWidth / 3f, gaps.Largest, 0.5f);
        }

        [UnityTest]
        public IEnumerator WhenColumnsDoNotFit_TheGapShrinksBeforeTheCardsDo([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, portrait);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = 8f * _layout.transform.lossyScale.x;

            Assert.Greater(gaps.Smallest, 0f, "The columns never touch.");
            if (cardWidth < fullWidth - 0.5f)
            {
                // Smaller cards mean either the width ran out (the gap is at its minimum) or the height did (the gap is still
                // a third of the smaller card, since fitting the width never needed it to give way).
                var atMinimum = Mathf.Abs(gaps.Smallest - minimum) < 0.5f;
                var aThird = Mathf.Abs(gaps.Largest - cardWidth / 3f) < 0.5f;
                Assert.IsTrue(atMinimum || aThird, $"The cards shrank, so the gap is at its minimum {minimum} or a third of a card; it is {gaps.Smallest}.");
            }
            else
                Assert.LessOrEqual(gaps.Largest, cardWidth / 3f + 0.5f, "The cards are full size, so only the gap gave way.");
        }

        [UnityTest]
        public IEnumerator WhenOnlyTheWidthIsShort_TheGapGivesWayAlone_AndTheCardsStayFullSize([Values(1400, 1450, 1500, 1600)] int width)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, false, width);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, false, width);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = 8f * _layout.transform.lossyScale.x;
            Assert.AreEqual(fullWidth, cardWidth, 0.5f, "The cards are still full size.");
            Assert.Less(gaps.Largest, cardWidth / 3f - 0.5f, "The gap is strictly below a third of a card.");
            Assert.Greater(gaps.Smallest, minimum + 0.5f, "The gap has not reached its minimum, so the cards have no reason to shrink.");
        }

        [UnityTest]
        public IEnumerator WhenEvenTheMinimumGapDoesNotFit_TheCardsShrink_WithTheGapAtItsMinimum([Values(1200, 1300)] int width)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, false, width);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, false, width);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = 8f * _layout.transform.lossyScale.x;
            Assert.Less(cardWidth, fullWidth - 0.5f, "The cards shrank.");
            Assert.AreEqual(minimum, gaps.Smallest, 0.5f, "The cards shrink only once the gap is at its minimum.");
            Assert.AreEqual(minimum, gaps.Largest, 0.5f);
        }

        /// <summary>A two-player game in which the viewer has a Draco Planet Group and holds a Phoenix Planet and a Draco/Andromeda Dual Planet.</summary>
        private static Scenario DracoOnTheFloor()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            var ids = new[] { "planet.draco", "planet.lyra", "planet.orion", "dual.draco-andromeda", "planet.phoenix" };
            for (var i = 0; i < ids.Length; i++) deck[i * 2] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            return new Scenario("Draco on the floor", "A Planet Group and Planets to drop on the Holo Floor.", 2, deck, new System.Func<Game, Command>[]
            {
                g => new PlacePlanet(viewer, g.ViewFor(viewer).Hand.First(c => c.Definition.Id == "planet.draco").InstanceId, StarSystemId.Draco),
                g => new EndTurn(viewer),
                g => new EndTurn(new PlayerId(1)),
            });
        }

        /// <summary>A point of the floor's surface that lies on no column: its bottom right corner.</summary>
        private Vector2 EmptyFloorPoint()
        {
            var floor = _renderer.HoloFloor;
            var point = RectTransformUtility.WorldToScreenPoint(null, floor.TransformPoint(new Vector2(floor.rect.xMax - 12f, floor.rect.yMin + 12f)));
            Assert.IsFalse(_renderer.FloorColumns.Any(c => RectTransformUtility.RectangleContainsScreenPoint(c, point)), "The point is empty floor.");
            return point;
        }

        private IEnumerator Drop(string cardId, System.Func<Vector2> at, System.Action whileHeld = null)
        {
            var card = _renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith(cardId + "#"));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = 42, position = Centre((RectTransform)card.transform), dragging = true };
            var drag = card.GetComponent<CardDrag>();
            drag.OnBeginDrag(pointer);
            whileHeld?.Invoke();
            pointer.position = at();
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            yield return WaitForPlayback();
        }

        [UnityTest]
        public IEnumerator DroppingAPlanetOnEmptyFloor_StartsAPlanetGroup_WhileTheWholeFloorLightsUp([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            Assert.AreEqual(1, _renderer.FloorColumns.Count);

            yield return Drop("planet.phoenix", EmptyFloorPoint, () =>
            {
                var area = _renderer.DropAreaOf(DropZone.Table);
                Assert.IsNotNull(area);
                Assert.IsTrue(area.IsChildOf(_renderer.HoloFloor), "The Table's Drop Zone is the floor.");
                Assert.AreEqual(Bounds(_renderer.HoloFloor), Bounds(area), "It covers the whole floor.");
                Assert.IsNotNull(area.Find("DropHighlight"), "The whole floor lights up.");
            });

            CollectionAssert.AreEqual(new[] { "Column Draco", "Column Phoenix" }, _renderer.FloorColumns.Select(c => c.name),
                "A new Planet Group starts at the end of the floor.");
        }

        [UnityTest]
        public IEnumerator ADualPlanetThatFitsAColumn_LightsThatColumnAndTheFloor_AndDroppingOnTheColumnJoinsIt([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            var draco = _renderer.FloorColumns.Single();

            yield return Drop("dual.draco-andromeda", () => Centre(draco), () =>
            {
                Assert.AreSame(draco, _renderer.DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Draco)));
                Assert.IsNotNull(draco.Find("DropHighlight"), "The column it fits lights up.");
                Assert.IsNotNull(_renderer.DropAreaOf(DropZone.Table).Find("DropHighlight"), "So does the floor, where it would start Andromeda.");
            });

            var column = _renderer.FloorColumns.Single();
            Assert.AreEqual("Column Draco", column.name);
            Assert.AreEqual("2/2", TextNamed(column, "Held").text, "The Dual Planet joined the Draco Planet Group.");
        }

        [UnityTest]
        public IEnumerator ADualPlanetDroppedOnEmptyFloor_StartsItsOtherStarSystem([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);

            yield return Drop("dual.draco-andromeda", EmptyFloorPoint);

            CollectionAssert.AreEqual(new[] { "Column Draco", "Column Andromeda" }, _renderer.FloorColumns.Select(c => c.name));
        }

        [UnityTest]
        public IEnumerator TouchingAColumn_OpensItsPopoverWithCardsAndTaxLadder_TouchingItAgainOrElsewhereClosesIt()
        {
            yield return OpenWithMouse(Scenarios.TablesInPlay, 3);
            Assert.IsNull(_renderer.FloorPopover);

            yield return Click(LabelPoint(_renderer.FloorColumns[0]));

            var popover = _renderer.FloorPopover;
            Assert.IsNotNull(popover);
            Assert.AreEqual(3, popover.GetComponentsInChildren<CardView>().Count(), "Its Planets are shown.");
            Assert.AreEqual("3 Planets  " + Crystals.Format(3), TextNamed(popover.Find("Current"), "Amount").text);
            var steps = popover.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Amount").Select(t => t.text).ToArray();
            Assert.AreEqual(4, steps.Length);
            for (var step = 0; step < 4; step++) StringAssert.EndsWith(Crystals.Format(step + 1), steps[step]);
            Assert.AreEqual($"Tax now  {Crystals.Format(3)}", TextNamed(popover, "Now").text);

            yield return Click(LabelPoint(_renderer.FloorColumns[0]));
            Assert.IsNull(_renderer.FloorPopover, "Touching the column again closes it.");

            yield return Click(LabelPoint(_renderer.FloorColumns[0]));
            Assert.IsNotNull(_renderer.FloorPopover);
            var background = (RectTransform)_renderer.GetComponent<Canvas>().transform;
            var elsewhere = RectTransformUtility.WorldToScreenPoint(null, background.TransformPoint(
                new Vector2(background.rect.xMin + 8f, background.rect.yMin + 8f)));
            Assert.IsFalse(RectTransformUtility.RectangleContainsScreenPoint(_renderer.FloorPopover, elsewhere));
            Assert.IsFalse(_renderer.FloorColumns.Any(column => RectTransformUtility.RectangleContainsScreenPoint(column, elsewhere)));
            yield return Click(elsewhere);
            Assert.IsNull(_renderer.FloorPopover, "Touching elsewhere closes it.");
        }

        [UnityTest]
        public IEnumerator ThePopoverOfAColumnWithAddOns_ListsThemInTheTaxLadder()
        {
            yield return OpenWithMouse(Scenarios.OneMoveFromWinning);

            yield return Click(LabelPoint(_renderer.FloorColumns[0]));

            var popover = _renderer.FloorPopover;
            Assert.AreEqual(3, popover.GetComponentsInChildren<CardView>().Count(), "Two Planets and the Space Station.");
            StringAssert.Contains("Space Station", TextNamed(popover, "Add-on").text);
            Assert.AreEqual($"Tax now  {Crystals.Format(2 + CoreInfo.SpaceStationTax)}", TextNamed(popover, "Now").text);
        }

        [UnityTest]
        public IEnumerator TheTax_IsAnAmountWithTheCutGem()
        {
            yield return OpenWithMouse(Scenarios.TablesInPlay, 3);

            var column = _renderer.FloorColumns.Single();

            Assert.AreEqual("3/4", TextNamed(column, "Held").text);
            Assert.AreEqual(Crystals.Format(3), TaxOf(column).text);
            Assert.IsFalse(column.Find("Label").GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("Kr") || t.text.Contains(" Cr")),
                "Money is an amount with the Cut Gem.");
        }

        private RectTransform Nebula => (RectTransform)_renderer.HoloFloor.Find("Surface/Nebula");

        [UnityTest]
        public IEnumerator TheFloor_ShowsTheNebulaUnderDarkGlass_WithNoEdgeLine([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var surface = _renderer.HoloFloor.Find("Surface");
            var nebula = surface.Find("Nebula").GetComponent<Image>();
            var glass = surface.Find("Glass").GetComponent<Image>();
            Assert.IsNotNull(nebula.sprite, "The nebula image lies on the floor.");
            Assert.Less(nebula.transform.GetSiblingIndex(), glass.transform.GetSiblingIndex(), "The glass lies over the nebula.");
            Assert.GreaterOrEqual(glass.color.a, 0.4f, "The glass is dark enough to hold the nebula back.");
            Assert.Less(Mathf.Max(glass.color.r, glass.color.g, glass.color.b), 0.15f, "The glass is dark.");
            foreach (var layer in surface.GetComponentsInChildren<Graphic>())
                Assert.IsNull(layer.GetComponent<Shadow>(), $"{layer.name} has no outline or shadow that would draw an edge line.");
        }

        [UnityTest]
        public IEnumerator EachColumn_HasAFaintReflectionBelowItsCards([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var floor = Bounds(_renderer.HoloFloor);
            foreach (var column in _renderer.FloorColumns)
            {
                var reflection = column.Find("Reflection").GetComponent<Image>();
                var cards = column.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
                Assert.Less(reflection.color.a, 0.3f, $"{column.name}'s reflection is faint.");
                Assert.IsFalse(reflection.raycastTarget, "A reflection takes no touches.");
                Assert.LessOrEqual(Bounds((RectTransform)reflection.transform).yMax, cards.Min(c => c.yMin) + 1f, $"{column.name}'s reflection lies below its cards.");
                Assert.GreaterOrEqual(Bounds((RectTransform)reflection.transform).yMin, floor.yMin - 1f, $"{column.name}'s reflection stays on the floor.");
            }
        }

        [UnityTest]
        public IEnumerator TheNebula_DriftsAndShiftsHue_AndReduceMotionStopsBoth()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open(Scenarios.OneMoveFromWinning, 2, false);
            var start = (Nebula.anchoredPosition, Nebula.GetComponent<Image>().color);
            yield return new WaitForSecondsRealtime(3f);
            Assert.AreNotEqual(start.anchoredPosition, Nebula.anchoredPosition, "The nebula drifts.");
            Assert.AreNotEqual(start.Item2, Nebula.GetComponent<Image>().color, "The nebula shifts hue.");

            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.ApplyMotionSettings();
            yield return null;
            yield return null;
            var still = (Nebula.anchoredPosition, Nebula.GetComponent<Image>().color);
            yield return new WaitForSecondsRealtime(2f);
            Assert.AreEqual(still.anchoredPosition, Nebula.anchoredPosition, "Reduce Motion stops the drift.");
            Assert.AreEqual(still.Item2, Nebula.GetComponent<Image>().color, "Reduce Motion stops the hue shift.");
            Assert.IsNotNull(Nebula.GetComponent<Image>().sprite, "The image stays.");
        }

        [UnityTest]
        public IEnumerator TheColourTide_RunsThroughPurpleTealAndPink_WhileStayingDarkerThanEveryCard()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.ApplyMotionSettings();
            yield return Open(Scenarios.OneMoveFromWinning, 2, false);
            var image = Nebula.GetComponent<Image>();

            // The tide's clock is read each frame, so setting it shows the colour of that second.
            float HueAt(float seconds)
            {
                _renderer.FloorTide = seconds;
                Nebula.GetComponent<HoloFloorTide>().SendMessage("Update");
                Color.RGBToHSV(image.color, out var h, out var sat, out var value);
                Assert.GreaterOrEqual(sat, 0.4f, $"The tint is a real colour at {seconds} s.");
                Assert.LessOrEqual(image.color.a, 0.25f, $"The tide is only gently felt at {seconds} s: the layer is faint.");
                Assert.LessOrEqual(value, 0.91f, $"The tint stays dim enough to sit darker than a card at {seconds} s.");
                return h;
            }
            float Gap(float a, float b) { var d = Mathf.Abs(a - b); return Mathf.Min(d, 1f - d); }
            var purple = HueAt(0f);
            var teal = HueAt(HoloFloorTide.HueSeconds / 3f);
            var pink = HueAt(2f * HoloFloorTide.HueSeconds / 3f);
            Assert.Greater(Gap(purple, teal), 0.15f, "Purple and teal are far apart in hue.");
            Assert.Greater(Gap(teal, pink), 0.15f, "Teal and pink are far apart in hue.");
            Assert.Greater(Gap(pink, purple), 0.05f, "Pink and purple differ.");
            Assert.Less(Gap(teal, 0.5f), 0.1f, "The middle colour is teal.");
            Assert.AreEqual(purple, HueAt(HoloFloorTide.HueSeconds), 0.01f, "The tide comes round to purple after one cycle.");
        }

        [UnityTest]
        public IEnumerator TheNebula_NeverShowsItsOwnEdges_InsideTheFloorSurface_WhileItDrifts()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.ApplyMotionSettings();
            yield return Open(Scenarios.OneMoveFromWinning, 2, false);
            var surface = Bounds((RectTransform)_renderer.HoloFloor.Find("Surface"));
            for (var t = 0f; t < HoloFloorTide.DriftSeconds; t += HoloFloorTide.DriftSeconds / 16f)
            {
                _renderer.FloorTide = t;
                Nebula.GetComponent<HoloFloorTide>().SendMessage("Update");
                var nebula = Bounds(Nebula);
                Assert.LessOrEqual(nebula.xMin, surface.xMin, $"The nebula covers the surface's left edge at {t} s.");
                Assert.GreaterOrEqual(nebula.xMax, surface.xMax, $"The nebula covers the surface's right edge at {t} s.");
                Assert.LessOrEqual(nebula.yMin, surface.yMin, $"The nebula covers the surface's bottom edge at {t} s.");
                Assert.GreaterOrEqual(nebula.yMax, surface.yMax, $"The nebula covers the surface's top edge at {t} s.");
            }
        }

        [UnityTest]
        public IEnumerator TheTide_RunsOnUnscaledTime()
        {
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.ApplyMotionSettings();
            yield return Open(Scenarios.OneMoveFromWinning, 2, false);
            var before = _renderer.FloorTide;
            var scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.5f);
            Time.timeScale = scale;
            Assert.Greater(_renderer.FloorTide, before + 0.3f, "The tide keeps running when game time is stopped.");
        }

        [UnityTest]
        public IEnumerator TheUnassignedLabel_FitsInsideItsColumn([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PlanetsToPlace, 2, portrait);

            var column = _renderer.FloorColumns.Single(c => c.name == "Column Unassigned");
            var text = Bounds(TextNamed(column, "System").rectTransform);
            var bounds = Bounds(column);
            Assert.GreaterOrEqual(text.xMin, bounds.xMin - 0.5f);
            Assert.LessOrEqual(text.xMax, bounds.xMax + 0.5f);
        }

        [UnityTest]
        public IEnumerator TheLabels_StayReadableOverTheFloor([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var screen = (RectTransform)_layout.transform;
            foreach (var column in _renderer.FloorColumns)
                foreach (var text in column.Find("Label").GetComponentsInChildren<TMP_Text>())
                    Assert.IsNull(OnScreenText.WhyUnreadable(text, screen), $"{column.name}/{text.name}");
        }
    }
}
