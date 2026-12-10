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
        /// <summary>How many frames a ghost under Reduce Motion is watched to stay still.</summary>
        private const int StillFrames = 30;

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
        private IEnumerator Open(Scenario scenario, int players, bool portrait, int landscapeWidth = 1920, int portraitHeight = 1280,
            int landscapeHeight = 1080, DevicePlatform platform = DevicePlatform.Mobile)
        {
            GameLaunch.Setup = new GameSetup(scenario, openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, players).ToArray());
            yield return PlayModeWait.LoadGameScene();
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : landscapeWidth;
            var height = portrait ? portraitHeight : landscapeHeight;
            var versionBefore = _layout.Version;
            var drawsBefore = _renderer.DrawCount;
            // Use the device's orientation lock so a deliberately narrow landscape test stays in landscape.
            _layout.Simulate(platform, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            Canvas.ForceUpdateCanvases();
            // The screen is drawn again for the simulated screen once the first playback has ended.
            yield return WaitForPlayback();
            yield return PlayModeWait.ForRedrawAfterSimulating(versionBefore, drawsBefore);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Opens the scenario on the scene's own overlay canvas, with a mouse to click through the Input System.</summary>
        private IEnumerator OpenWithMouse(string scenario, int players = 2)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(scenario), openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, players).ToArray());
            yield return PlayModeWait.LoadGameScene();
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return WaitForPlayback();
        }

        /// <summary>Waits until nothing plays: the screen is drawn again as it stands once the playback ends.</summary>
        private static IEnumerator WaitForPlayback() => PlayModeWait.ForPlaybackToEnd();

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
        private static TMP_Text TextNamed(Transform root, string name)
        {
            var label = root.Find("Label");
            return (label != null ? label : root).GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);
        }

        /// <summary>A point on a column's label, which opens its popover: its cards may have clicks of their own.</summary>
        private static Vector2 LabelPoint(RectTransform column) => RectTransformUtility.WorldToScreenPoint(null, column.TransformPoint(new Vector2(column.rect.center.x, column.rect.yMax - 8f)));

        private static TMP_Text TaxOf(RectTransform column) => column.Find("Group Header/Tax/Amount").GetComponent<TMP_Text>();

        [UnityTest]
        public IEnumerator GroupHeadersHaveTheSameSize_AboveShortAndTallStacks([Values(false, true)] bool portrait)
        {
            yield return Open(MixedGroupHeaders(), 2, portrait);
            var columns = _renderer.FloorColumns;
            CollectionAssert.AreEqual(new[] { "Column Lyra", "Column Centaurus", "Column Orion" }, columns.Select(c => c.name).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 1, 4 }, columns.Select(CardsIn));

            var headers = columns.Select(c => (RectTransform)c.Find("Group Header")).ToArray();
            Assert.That(headers, Has.All.Not.Null);
            CheckPips(headers[0], StarSystemId.Lyra, 1, 2);
            CheckPips(headers[1], StarSystemId.Centaurus, 1, 3);
            CheckPips(headers[2], StarSystemId.Orion, 4, 4);
            for (var i = 0; i < headers.Length; i++)
            {
                Assert.AreEqual(headers[0].rect.size, headers[i].rect.size);
                Assert.AreEqual(headers[0].lossyScale, headers[i].lossyScale);
                Assert.AreEqual(Bounds(columns[i]).center.x, Bounds(headers[i]).center.x, 0.01f);
            }
        }

        /// <summary>A Planet Group's held count as "held/needed", read off its Group Header's pips (filled discs vs rings).</summary>
        internal static string HeldOf(Transform group)
        {
            var row = group.Find("Group Header/Pips");
            var pips = Enumerable.Range(0, row.childCount).Select(i => row.GetChild(i).GetComponent<Image>()).ToArray();
            return $"{pips.Count(p => p.sprite == Surfaces.Disc)}/{pips.Length}";
        }

        private static void CheckPips(Transform header, StarSystemId system, int held, int needed)
        {
            var row = header.Find("Pips");
            Assert.AreEqual(needed, row.childCount);
            Assert.That(header.GetComponentsInChildren<TMP_Text>().Select(t => t.name).ToArray(), Is.EqualTo(new[] { "Amount" }));
            for (var i = 0; i < needed; i++)
            {
                var pip = row.GetChild(i).GetComponent<Image>();
                Assert.AreEqual(CardPalette.SystemColour(system), pip.color);
                Assert.AreEqual(i < held ? Surfaces.Disc : Surfaces.ThickRing, pip.sprite);
                Assert.AreEqual(held == needed, pip.transform.Find("Pip glow") != null);
            }
        }

        internal static Scenario MixedGroupHeaders()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            var systems = new[] { StarSystemId.Lyra, StarSystemId.Centaurus, StarSystemId.Orion,
                StarSystemId.Orion, StarSystemId.Orion, StarSystemId.Orion };
            string Id(StarSystemId system) => "planet." + system.ToString().ToLowerInvariant();
            for (var i = 0; i < 5; i++) deck[2 * i] = definitions.First(d => d.Id == Id(systems[i]));
            deck[10] = definitions.First(d => d.Id == Id(systems[5]));
            var viewer = new PlayerId(0);
            var opponent = new PlayerId(1);
            System.Func<Game, Command> Place(int i) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == Id(systems[i])).InstanceId, systems[i]);
            Command Bank(Game g) => new PlayToVault(opponent, g.ViewFor(opponent).Hand.First().InstanceId);
            return new Scenario("Mixed Group Headers", "Two partial Planet Groups and a Complete Orion.", 2, deck,
                new System.Func<Game, Command>[] { Place(0), Place(1), Place(2), _ => new EndTurn(viewer),
                    _ => new EndTurn(opponent), Place(3), Place(4), _ => new EndTurn(viewer),
                    Bank, Bank, _ => new EndTurn(opponent), Place(5) });
        }

        [UnityTest]
        public IEnumerator SpySatelliteConfirmation_ReachesAllSevenOpponentGroups_At130Percent()
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                var scenario = SevenPlanetGroups(spyConfirmation: true);
                yield return Open(scenario, 2, portrait: false, platform: DevicePlatform.Desktop);
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var session = SpyConfirmation(scenario);
                _renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();

                var drawer = _renderer.CommPodDrawerOf(new PlayerId(0));
                var viewport = (RectTransform)drawer.Find("Table viewport");
                var scroll = viewport.GetComponent<ScrollRect>();
                var headers = scroll.content.GetComponentsInChildren<RectTransform>().Where(r => r.name == "Group Header").ToArray();
                Assert.AreEqual(7, headers.Length);
                var bounds = Bounds(viewport);
                var canvas = Bounds((RectTransform)_layout.transform);
                Assert.GreaterOrEqual(bounds.xMin, canvas.xMin - 0.1f);
                Assert.LessOrEqual(bounds.xMax, canvas.xMax + 0.1f);
                if (scroll.horizontal)
                {
                    var hint = drawer.Find("Table scroll");
                    Assert.IsNotNull(hint);
                    Assert.IsTrue(hint.GetComponent<Scrollbar>().IsActive());
                }
                foreach (var header in headers)
                {
                    if (scroll.horizontal)
                    {
                        var distance = Bounds(header).center.x - Bounds(scroll.content).xMin - bounds.width / 2f;
                        scroll.horizontalNormalizedPosition = Mathf.Clamp01(distance / (Bounds(scroll.content).width - bounds.width));
                    }
                    var headerBounds = Bounds(header);
                    Assert.GreaterOrEqual(headerBounds.xMin, bounds.xMin - 0.1f);
                    Assert.LessOrEqual(headerBounds.xMax, bounds.xMax + 0.1f);
                    var tax = header.GetComponentInChildren<TMP_Text>();
                    Assert.IsNull(OnScreenText.WhyUnreadable(tax, (RectTransform)_layout.transform));
                    Assert.IsFalse(tax.isTextTruncated);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator AScrollingOpponentTable_ShowsItsScrollbarAndReachesTheLastGroup()
        {
            yield return Open(SevenPlanetGroups(spyConfirmation: true), 2, portrait: false);
            var opponent = new PlayerId(0);
            _renderer.ReduceMotion = true;
            _renderer.ToggleCommPod(opponent);
            var drawer = _renderer.CommPodDrawerOf(opponent);
            var viewport = (RectTransform)drawer.Find("Table viewport");
            var scrollbar = drawer.Find("Table scroll").GetComponent<Scrollbar>();
            var lastHeader = viewport.GetComponentsInChildren<RectTransform>().Last(r => r.name == "Group Header");
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(scrollbar.IsActive());
            Assert.Less(scrollbar.size, 1f, "The thumb shows that the Table extends past the viewport.");
            Assert.Greater(Bounds(lastHeader).xMin, Bounds(viewport).xMax);
            scrollbar.value = 1f;
            Assert.LessOrEqual(Bounds(lastHeader).xMax, Bounds(viewport).xMax);
            Assert.GreaterOrEqual(Bounds(lastHeader).xMin, Bounds(viewport).xMin);
        }

        internal static HotSeatSession SpyConfirmation(Scenario scenario)
        {
            var session = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Steal a Planet"));
            session.ClickCard(session.Screen.Opponents.Single().Floor.Last().Cards.Single().InstanceId);
            Assert.IsTrue(session.Screen.CanConfirm);
            return session;
        }

        private static int Count(Transform root, string name) => root.GetComponentsInChildren<Image>().Count(i => i.name == name);

        private static int CardsIn(RectTransform column) =>
            column.GetComponentsInChildren<CardView>().Count(card => card.transform.parent == column);

        /// <summary>Four two-slot columns, including two Complete Lyra groups; no three distinct Complete Systems.</summary>
        internal static Scenario FourPlanetGroups(string filler = "money.1")
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == filler), 60).ToArray();
            var ids = new[] { "planet.lyra", "planet.lyra", "planet.lyra", "planet.lyra", "planet.draco", "planet.phoenix" };
            for (var i = 0; i < ids.Length; i++) deck[2 * i] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            System.Func<Game, Command> Place(string id, StarSystemId system) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == id).InstanceId, system);
            return new Scenario("Four groups", "Four two-slot Planet Groups on the Floor.", 2, deck, new System.Func<Game, Command>[]
            {
                Place("planet.lyra", StarSystemId.Lyra), Place("planet.lyra", StarSystemId.Lyra), Place("planet.lyra", StarSystemId.Lyra),
                g => new EndTurn(viewer), g => new EndTurn(new PlayerId(1)),
                Place("planet.lyra", StarSystemId.Lyra), Place("planet.draco", StarSystemId.Draco),
                g => new EndTurn(viewer),
                g => new PlayToVault(new PlayerId(1), g.ViewFor(new PlayerId(1)).Hand.First().InstanceId),
                g => new PlayToVault(new PlayerId(1), g.ViewFor(new PlayerId(1)).Hand.First().InstanceId),
                g => new EndTurn(new PlayerId(1)), Place("planet.phoenix", StarSystemId.Phoenix),
            });
        }

        [UnityTest]
        public IEnumerator EveryGroupShowsItsLiveTaxBetweenItsPipsAndCards([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            CollectionAssert.AreEqual(new[] { "TAX " + Crystals.Format(5), "TAX " + Crystals.Format(2), "TAX " + Crystals.Format(3) },
                _renderer.FloorColumns.Select(c => TaxOf(c).text));
            foreach (var column in _renderer.FloorColumns)
            {
                var line = (RectTransform)column.Find("Group Header/Tax");
                var pips = Bounds((RectTransform)column.Find("Group Header/Pips"));
                var cards = column.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
                var outline = column.GetComponentsInChildren<Image>().Where(i => i.name == "Missing" || i.name == "Winning outline")
                    .Select(i => Bounds(i.rectTransform)).ToArray();
                var top = Mathf.Max(cards.Max(r => r.yMax), outline.Any() ? outline.Max(r => r.yMax) : float.MinValue);
                Assert.LessOrEqual(Bounds(line).yMax, pips.yMin + 0.1f, "The TAX line sits under the pips.");
                Assert.AreEqual(Bounds(column).center.x, Bounds(line).center.x, 0.1f);
                Assert.AreEqual(Bounds(column).center.x, pips.center.x, 0.1f);
                Assert.GreaterOrEqual(Bounds(line).yMin, top - 0.1f, "The TAX line is above the cards, not below the column.");
                var bottom = Mathf.Min(cards.Min(r => r.yMin), outline.Any() ? outline.Min(r => r.yMin) : float.MaxValue);
                Assert.AreEqual(bottom, Bounds(column).yMin, 0.1f, "Nothing is drawn between the column and its glow: no chip below the stack.");
                // The pill's fill is opaque (a tint of the background): Sky Traffic is drawn behind the Holo Floor, so a translucent fill would show a passing ship through the readout.
                Assert.AreEqual(1f, line.GetComponent<Image>().color.a, 0.001f, "The Tax pill's fill is opaque.");
            }
            yield return Open(Scenarios.PaymentDue, 2, portrait);
            Assert.IsTrue(_renderer.FloorColumns.All(c => c.Find("Group Header/Tax") == null));
        }

        [UnityTest]
        public IEnumerator SelectableCompleteSystem_KeepsItsRimAndAccentHighlight([Values(false, true)] bool portrait)
        {
            yield return Open(FourPlanetGroups("tax.universal"), 2, portrait);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(FourPlanetGroups("tax.universal").CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == "tax.universal").InstanceId, DropZone.PlayedPile);
            CollectionAssert.Contains(session.Screen.SelectableSystems, StarSystemId.Lyra);
            _renderer.Render(session.Screen, false);
            Canvas.ForceUpdateCanvases();
            var column = _renderer.FloorColumns.First(c => c.name == "Column Lyra");
            Assert.IsNotNull(column.Find("Complete frame"));
            Assert.AreEqual(Tokens.Colors.Accent, column.GetComponent<Outline>().effectColor);
            Assert.Greater(column.GetComponent<Image>().color.a, 0f, "The choice highlight is still visible.");
        }

        [UnityTest]
        public IEnumerator PaymentCompleteSystem_HasARim_WhichGoesWhenItsPlanetIsPaid([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PaymentDue, 2, portrait);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            Assert.IsNull(_renderer.FloorColumns.FirstOrDefault(c => c.Find("Complete frame") != null), "The Holo Floor lies empty under the Payment Sheet.");
            Assert.IsTrue(CompleteHeaders().Any(), "The complete Draco group's header glows on the Payment Sheet.");
            session.ClickCard(session.Screen.SelectableCards.Single(id => session.Screen.Floor.SelectMany(c => c.Stack)
                .Any(c => c.InstanceId == id && c.Definition.Id == "planet.draco")));
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            Assert.IsTrue(session.Screen.CanConfirm);
            session.Confirm();
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            Assert.IsFalse(_renderer.FloorColumns.Any(c => c.Find("Complete frame") != null), "Breaking the Complete System removes its rim.");
            Assert.IsNull(_renderer.Sheet, "The Payment Sheet closes after the payment.");
        }

        /// <summary>The Group Headers on the Payment Sheet whose pips glow: a Complete System.</summary>
        private RectTransform[] CompleteHeaders() => _renderer.Sheet == null ? new RectTransform[0]
            : _renderer.Sheet.Groups.Select(g => g.Header).Where(h => h != null && h.GetComponentsInChildren<Image>().Any(i => i.name == "Pip glow")).ToArray();

        [UnityTest]
        public IEnumerator CompleteSystems_HaveSystemColouredRimsWithoutAccentFill([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            var column = _renderer.FloorColumns[0];
            var frame = column.Find("Complete frame");
            Assert.IsNotNull(frame, "The complete Lyra stack has a rim.");
            Assert.IsNull(column.Find("Complete glow"));
            var expected = CardPalette.SystemColour(StarSystemId.Lyra);
            var glow = column.Find(ScreenRenderer.RimGlowName).GetComponent<Image>().color;
            Assert.AreEqual(expected.r, glow.r, 0.01f, "The glow is in the Star System's colour.");
            Assert.AreEqual(expected.g, glow.g, 0.01f);
            Assert.AreEqual(expected.b, glow.b, 0.01f);
            Assert.IsNull(frame.GetComponent<Image>(), "The rim has no fill.");
            Assert.AreEqual(0f, column.GetComponent<Image>().color.a, "An idle complete column has no accent fill.");
            Assert.IsNull(_renderer.FloorColumns[2].Find("Complete frame"), "An incomplete system has no rim.");
        }

        [UnityTest]
        public IEnumerator CompleteSystemRim_BreathesAndSweepsASheen_WithNoComet([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            _renderer.ReduceMotion = false;
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var session = HotSeatSession.Start(game, openHands: true);
            _renderer.Render(session.Screen, false);
            var column = _renderer.FloorColumns[0];
            Assert.IsEmpty(column.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Comet")), "No comet panels remain.");
            var glow = column.Find(ScreenRenderer.RimGlowName).GetComponent<Image>();
            var band = (RectTransform)column.Find("Complete frame/Sheen").GetChild(0);
            Assert.IsNotNull(band.parent.GetComponent<RectMask2D>(), "The sheen is clipped to the frame.");
            var low = float.MaxValue;
            var high = 0f;
            var xs = new System.Collections.Generic.List<float>();
            for (var waited = 0f; waited < 4.2f; waited += Time.unscaledDeltaTime)
            {
                low = Mathf.Min(low, glow.color.a);
                high = Mathf.Max(high, glow.color.a);
                xs.Add(band.parent.InverseTransformPoint(band.TransformPoint(band.rect.center)).x);
                yield return null;
            }
            Assert.Less(low, high * 0.6f, "The glow breathes.");
            Assert.Greater(xs.Max() - xs.Min(), ((RectTransform)band.parent).rect.width * 0.5f, "The sheen sweeps across the frame.");
        }

        /// <summary>The rect of a column's cards: the union of its card views, the stack the rim wraps.</summary>
        private static Rect StackBounds(RectTransform column)
        {
            var cards = column.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
            return Rect.MinMaxRect(cards.Min(c => c.xMin), cards.Min(c => c.yMin), cards.Max(c => c.xMax), cards.Max(c => c.yMax));
        }

        /// <summary>How far past the stack a column's glow reaches on each side, in screen units.</summary>
        private static (float Left, float Right, float Top, float Bottom) GlowReach(RectTransform column)
        {
            var stack = StackBounds(column);
            var glow = Bounds((RectTransform)column.Find(ScreenRenderer.RimGlowName));
            return (stack.xMin - glow.xMin, glow.xMax - stack.xMax, glow.yMax - stack.yMax, stack.yMin - glow.yMin);
        }

        [UnityTest]
        public IEnumerator CompleteSystemRim_HasNoLine_AndItsGlowStartsAtTheStacksEdge([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            _renderer.ReduceMotion = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            var column = _renderer.FloorColumns[0];
            var glow = column.Find(ScreenRenderer.RimGlowName).GetComponent<Image>();
            var frame = (RectTransform)column.Find("Complete frame");
            Assert.AreSame(Surfaces.RimGlow, glow.sprite, "The glow is the soft band drawn around the stack.");
            Assert.AreEqual(Image.Type.Sliced, glow.type);
            foreach (var edge in new[] { "Top", "Bottom", "Left", "Right" }) Assert.IsNull(frame.Find(edge), $"No frame line ({edge}).");
            Assert.IsEmpty(frame.GetComponentsInChildren<Image>().Where(i => i.name != "Sheen band"), "Nothing but the sheen is drawn in the frame.");
            var stack = StackBounds(column);
            var frameBounds = Bounds(frame);
            Assert.AreEqual(stack.xMin, frameBounds.xMin, 0.01f, "The frame (the sheen's clip) is exactly the stack.");
            Assert.AreEqual(stack.xMax, frameBounds.xMax, 0.01f);
            Assert.AreEqual(stack.yMin, frameBounds.yMin, 0.01f);
            Assert.AreEqual(stack.yMax, frameBounds.yMax, 0.01f);

            var texture = Surfaces.RimGlow.texture;
            Assert.AreEqual(0f, texture.GetPixel(texture.width / 2, texture.height / 2).a, "The band is empty inside the stack, so it never tints the cards.");
            Assert.Greater(texture.GetPixel(texture.width / 2, (texture.height - 16) / 2 - 3).a, 0.3f, "...and brightest right outside the stack's edge.");

            // The glow reaches the same on every side: 10 px at the full card scale (the Holo Floor's largest), less on smaller cards.
            var reach = GlowReach(column);
            var unit = _layout.transform.lossyScale.x;
            var fullScale = (portrait ? 0.5f : 0.55f) * 1.3f;
            var expected = 10f * unit * column.GetComponentInChildren<CardView>().transform.localScale.x / fullScale;
            Assert.AreEqual(expected, reach.Left, 0.05f * unit);
            Assert.AreEqual(expected, reach.Right, 0.05f * unit);
            Assert.AreEqual(expected, reach.Top, 0.05f * unit);
            Assert.AreEqual(expected, reach.Bottom, 0.05f * unit);
            Assert.LessOrEqual(reach.Left, 10f * unit + 0.05f * unit, "Never more than 10 px.");
        }

        [UnityTest]
        public IEnumerator CompleteSystemRimGlow_StaysInsideItsRoom_AndNeighboursNeverOverlap_AtTheMinimumGap()
        {
            yield return Open(TwoCompleteSystemsAmongFive(), 2, false, CrowdedWidth, landscapeHeight: 1400);
            var columns = _renderer.FloorColumns;
            var unit = _layout.transform.lossyScale.x;
            var gap = Bounds(columns[1]).xMin - Bounds(columns[0]).xMax;
            Assert.AreEqual(8f * unit, gap, 0.5f, "The floor is crowded: the gap is at its 8 px minimum.");
            Assert.IsNotNull(columns[0].Find("Complete frame"));
            Assert.IsNotNull(columns[1].Find("Complete frame"), "Two Complete Systems stand side by side.");
            for (var i = 0; i < 2; i++)
            {
                var reach = GlowReach(columns[i]);
                foreach (var side in new[] { reach.Left, reach.Right })
                    Assert.AreEqual(4f * unit, side, 0.05f * unit, "A glow never reaches past half the gap: 4 px at the 8 px minimum.");
            }
            var first = Bounds((RectTransform)columns[0].Find(ScreenRenderer.RimGlowName));
            var second = Bounds((RectTransform)columns[1].Find(ScreenRenderer.RimGlowName));
            Assert.LessOrEqual(first.xMax, second.xMin + 0.001f, "Two adjacent Complete Systems' glows never overlap.");
        }

        [UnityTest]
        public IEnumerator CompleteSystemRimGlow_BreathesBetweenThirtyAndSixtyPercent_EveryTwoPointSixSeconds([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            _renderer.ReduceMotion = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            var glow = _renderer.FloorColumns[0].Find(ScreenRenderer.RimGlowName).GetComponent<Image>();
            Assert.AreEqual(2.6f, ScreenRenderer.RimBreathPeriod, 0.0001f);
            var low = float.MaxValue;
            var high = 0f;
            var breathStart = Time.unscaledTimeAsDouble;
            while (Time.unscaledTimeAsDouble - breathStart < ScreenRenderer.RimBreathPeriod + 0.3f)
            {
                low = Mathf.Min(low, glow.color.a);
                high = Mathf.Max(high, glow.color.a);
                yield return null;
            }
            Assert.GreaterOrEqual(low, 0.3f - 0.001f, "The glow never dims below 30 %.");
            Assert.LessOrEqual(high, 0.6f + 0.001f, "...nor brightens past 60 %.");
            Assert.Less(low, 0.34f, "It does dim to about 30 %.");
            Assert.Greater(high, 0.56f, "...and rises to about 60 %.");

            // Two moments half a breath apart differ clearly, and both lie in the range.
            yield return PlayModeWait.Until(() => glow.color.a > 0.58f, "the glow to near the top of its breath", 6f);
            var strong = glow.color.a;
            var start = Time.unscaledTimeAsDouble;
            yield return PlayModeWait.Until(() => Time.unscaledTimeAsDouble - start >= ScreenRenderer.RimBreathPeriod / 2f, "half a breath", 6f);
            var weak = glow.color.a;
            Assert.That(new[] { strong, weak }, Has.All.InRange(0.3f - 0.001f, 0.6f + 0.001f));
            Assert.Greater(strong - weak, 0.15f, "Half a breath later the glow is clearly weaker.");
        }

        [UnityTest]
        public IEnumerator PaymentSheetCompleteGroup_GlowsInItsSystemColour([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PaymentDue, 2, portrait);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            var header = CompleteHeaders().Single();
            var expected = CardPalette.SystemColour(StarSystemId.Draco);
            foreach (var glow in header.GetComponentsInChildren<Image>().Where(i => i.name == "Pip glow"))
            {
                Assert.AreEqual(expected.r, glow.color.r, 0.01f, "The pips' glow is in the Star System's colour.");
                Assert.AreEqual(expected.g, glow.color.g, 0.01f);
                Assert.AreEqual(expected.b, glow.color.b, 0.01f);
            }
            Assert.IsNull(header.Find("Complete frame"), "The sheet draws no frame around a group.");
        }

        [UnityTest]
        public IEnumerator CompleteSystemRim_IsStill_UnderReduceMotion_AndKeepsItsPhaseAcrossRebuilds()
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, false);
            _renderer.ReduceMotion = true;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            var column = _renderer.FloorColumns[0];
            Assert.IsNotNull(column.Find("Complete frame"), "The frame stays.");
            Assert.IsNull(column.Find("Complete frame/Sheen"), "No sheen.");
            var first = column.Find(ScreenRenderer.RimGlowName).GetComponent<Image>().color.a;
            Assert.AreEqual(0.6f, first, 0.001f, "Reduce Motion holds the glow still at 60 %.");
            for (var i = 0; i < 40; i++) yield return null;
            Assert.AreEqual(first, column.Find(ScreenRenderer.RimGlowName).GetComponent<Image>().color.a, 0f, "No breath.");

            _renderer.ReduceMotion = false;
            _renderer.Render(session.Screen, false);
            var glow = _renderer.FloorColumns[0].Find(ScreenRenderer.RimGlowName).GetComponent<Image>();
            yield return null;
            var before = glow.color.a;
            _renderer.Render(session.Screen, false);
            Assert.AreEqual(before, _renderer.FloorColumns[0].Find(ScreenRenderer.RimGlowName).GetComponent<Image>().color.a, 0.1f,
                "A rebuilt column does not restart its breath.");
        }

        [UnityTest]
        public IEnumerator FourGroups_UseTheLargerBaseScale_WhenRoomAllows_AndFitAboveTheHand([Values(false, true)] bool portrait)
        {
            yield return Open(FourPlanetGroups(), 2, portrait);
            Assert.AreEqual(4, _renderer.FloorColumns.Count);
            var cards = _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()).ToArray();
            if (!portrait) Assert.AreEqual(0.6607f, cards[0].transform.localScale.x, 0.002f,
                "At 1920x1080, the Group Header and reflection leave room for cards at about 0.66 scale.");
            else Assert.LessOrEqual(cards[0].transform.localScale.x, 0.65f, "Portrait still shrinks to fit its two rows.");
            var strip = Bounds((RectTransform)_renderer.HandOf(new PlayerId(0)).Find("Hand pip strip"));
            Assert.GreaterOrEqual(cards.Min(c => Bounds((RectTransform)c.transform).yMin) - strip.yMax, 16f);
        }

        [UnityTest]
        public IEnumerator AVeryShortFloor_StillDrawsItsCardsAtAPositiveScale([Values(false, true)] bool portrait)
        {
            yield return Open(FourPlanetGroups(), 2, portrait, landscapeHeight: 360, portraitHeight: 520);
            var cards = _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()).ToArray();
            Assert.IsNotEmpty(cards);
            foreach (var card in cards) Assert.Greater(card.transform.localScale.x, 0f);
        }

        [UnityTest]
        public IEnumerator PortraitBaseScale_GrowsByThirtyPercent_WhenOneColumnHasRoom()
        {
            yield return Open(DracoOnTheFloor(), 2, true, portraitHeight: 1560);
            Assert.AreEqual(0.65f, _renderer.FloorColumns.Single().GetComponentInChildren<CardView>().transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator MissingOutlines_OnlyShowBelowTheLastCard_IncludingTheWinningHint([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            Assert.IsNotNull(_renderer.FloorColumns.Last().Find("Winning outline"));
            AssertOutlinesBelowCards();
            yield return Open(SevenPlanetGroups(), 2, portrait);
            Assert.AreEqual(3, Count(_renderer.FloorColumns.Single(c => c.name == "Column Orion"), "Missing"));
            AssertOutlinesBelowCards();
        }

        private void AssertOutlinesBelowCards()
        {
            foreach (var column in _renderer.FloorColumns)
            {
                var cards = column.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
                foreach (var outline in column.GetComponentsInChildren<Image>().Where(i => i.name == "Missing" || i.name == "Winning outline"))
                {
                    var bounds = Bounds(outline.rectTransform);
                    Assert.LessOrEqual(bounds.yMax, cards.Min(c => c.yMin) + 0.1f, column.name);
                    Assert.IsFalse(cards.Any(c => c.Overlaps(bounds)), "A dashed outline never crosses a card.");
                    Assert.Less(outline.transform.GetSiblingIndex(), column.GetComponentsInChildren<CardView>().Min(c => c.transform.GetSiblingIndex()),
                        "Outlines are drawn behind cards.");
                }
            }
        }

        [UnityTest]
        public IEnumerator OneOfFourOrion_LastOutlineClearsTheHandStripBySixteenPixels([Values(false, true)] bool portrait)
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = definitions.First(d => d.Id == "planet.orion");
            var viewer = new PlayerId(0);
            var scenario = new Scenario("One Orion", "One of four Orion Planets on the floor.", 2, deck, new System.Func<Game, Command>[]
            {
                g => new PlacePlanet(viewer, g.ViewFor(viewer).Hand.First(c => c.Definition.Id == "planet.orion").InstanceId, StarSystemId.Orion),
            });
            yield return Open(scenario, 2, portrait);
            var column = _renderer.FloorColumns.Single();
            Assert.AreEqual(3, Count(column, "Missing"));
            var strip = Bounds((RectTransform)_renderer.HandOf(viewer).Find("Hand pip strip"));
            var lowest = column.GetComponentsInChildren<Image>().Where(i => i.name == "Missing")
                .Min(i => Bounds(i.rectTransform).yMin);
            Assert.GreaterOrEqual(lowest - strip.yMax, 16f, "The last missing Planet clears the HAND strip.");
            Assert.GreaterOrEqual(Bounds((RectTransform)column.Find("Reflection")).yMin - strip.yMax, 16f,
                "The reflection below the last outline also clears the strip.");
        }

        [UnityTest]
        public IEnumerator TheColumns_AppearInTheOrderStarted_InBothLayouts([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var columns = _renderer.FloorColumns;

            CollectionAssert.AreEqual(new[] { "Column Lyra", "Column Phoenix", "Column Draco" }, columns.Select(c => c.name));
            CollectionAssert.AreEqual(new[] { true, true, false }, columns.Select(c => c.Find("Complete frame") != null), "A Complete System has a rim.");
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, columns.Select(CardsIn), "The Planets and the Space Station lie face up.");
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, columns.Select(c => Count(c, "Missing") + Count(c, "Winning outline")),
                "One faint outline per missing Planet.");
            var lyra = columns[0].GetComponentsInChildren<CardView>().Select(c => c.name).ToArray();
            StringAssert.StartsWith("action.space-station#", lyra.Last(), "The add-on lies after the Planets.");
        }

        [UnityTest]
        public IEnumerator TaxPill_CentresItsGlyphs(
            [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open(FourPlanetGroups(), 2, portrait: false);
                var column = _renderer.FloorColumns.First(c => c.name == "Column Lyra");
                var tax = TaxOf(column);
                AssertPillTextCentred((RectTransform)tax.transform.parent, 1080f, tax);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator ACompleteSystemWithBothAddOns_ShowsItsWholeTax([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(0))).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            Canvas.ForceUpdateCanvases();

            var column = _renderer.FloorColumns.Single(c => c.name == "Column Lyra");
            Assert.AreEqual("TAX " + Crystals.Format(9), TaxOf(column).text,
                "The chip includes the Space Station and Orbital Colony in the whole Tax.");
        }

        [UnityTest]
        public IEnumerator OpponentDrawer_UsesTheSharedGroupHeader([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);
            _renderer.ReduceMotion = true;
            _renderer.ToggleCommPod(new PlayerId(1));
            var drawer = _renderer.CommPodDrawerOf(new PlayerId(1));
            Assert.IsNotNull(drawer);
            var header = drawer.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Group Header");
            CheckPips(header, StarSystemId.Lyra, 2, 2);
            Assert.AreEqual("TAX " + Crystals.Format(9), header.GetComponentInChildren<TMP_Text>().text);
            var miniature = _renderer.CommPodOf(new PlayerId(1)).Find("Miniature Holo Floor/Lyra/Amount");
            Assert.AreEqual("2/2", miniature.GetComponent<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator TheUnassignedRoguePlanets_LieTogetherInTheLastColumn_WithNoTax([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PlanetsToPlace, 2, portrait);

            var columns = _renderer.FloorColumns;

            CollectionAssert.AreEqual(new[] { "Column Orion", "Column Unassigned" }, columns.Select(c => c.name));
            Assert.AreEqual("UNASSIGNED", TextNamed(columns[1], "System").text);
            Assert.IsNull(columns[1].Find("Group Header/Tax"), "Unassigned Rogue Planets demand no Tax.");
            Assert.AreEqual(1, CardsIn(columns[1]));
            Assert.AreSame(columns[1], _renderer.DropAreaOf(DropZone.OfUnassignedRoguePlanet(0)));
        }

        [UnityTest]
        public IEnumerator InLandscape_TheColumnsLieInOneRow_AndInTallPortraitInTwo([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.Find(Scenarios.OneMoveFromWinning), 2, portrait, portraitHeight: 1720);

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
        /// <summary>Six Planet Groups on the Table (Cassiopeia is the seventh Star System), with the Cassiopeia Planet still in the viewer's hand.</summary>
        private static Scenario SixPlanetGroupsAndCassiopeiaInHand() => SevenPlanetGroups(placeLast: false);

        internal static Scenario SevenPlanetGroups(bool placeLast = true, bool spyConfirmation = false)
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
            var commands = new List<System.Func<Game, Command>> { Place(0), Place(1), Place(2), end };
            if (spyConfirmation) commands.AddRange(new[] { vault, vault });
            commands.AddRange(new[] { other, Place(3), Place(4), Place(5), end, vault, vault, other });
            if (placeLast) commands.Add(Place(6));
            if (spyConfirmation)
            {
                deck[1] = definitions.First(d => d.ActionType == ActionType.SpySatellite);
                commands.Add(end);
            }
            return new Scenario("Seven Planet Groups", "Seven Planet Groups on the Holo Floor.", 2, deck, commands.ToArray());
        }

        /// <summary>
        /// QA N-07: in landscape the Turn Recap and the Action Summary open left of the LOG pill and the Vault, top level with the pill,
        /// where the right end of the Holo Floor lay: with five or more Planet Groups the rightmost were covered. The floor keeps its
        /// groups, labels and all, out from under that column, at the largest Text Size, whichever of the two is open.
        /// </summary>
        [UnityTest]
        public IEnumerator InLandscape_NoPlanetGroupLiesUnderTheTurnRecapOrTheActionSummary_AtTheLargestTextSize([Values(false, true)] bool summaryCard)
        {
            var sizeBefore = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Settings.TextSize = TextSize.Percent130;
            GameLaunch.ApplyTextSettings();
            try
            {
                yield return Open(SevenPlanetGroups(), 2, portrait: false, landscapeWidth: 1920, landscapeHeight: 1080);
                Assert.AreEqual(7, _renderer.FloorColumns.Count, "The scenario puts seven Planet Groups on the Table.");
                var names = GameLaunch.Setup.PlayerNames;
                RectTransform open;
                if (summaryCard)
                {
                    var deck = DeckFactory.CreateDeck();
                    var summary = new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1),
                        "Vex swapped your Andromeda Planet for their Draco Planet.", new[] { new Card(900, deck[0]), new Card(901, deck[1]) }, 0,
                        "Your Andromeda 2/3 → 1/3 · Your Draco 0/2 → 1/2");
                    _renderer.SummaryCard.SetNames(names);
                    _renderer.SummaryCard.Offer(new[] { summary });
                    yield return PlayModeWait.Until(() => _renderer.SummaryCard.IsOpen, "the Action Summary to open");
                    open = _renderer.SummaryCard.Rect;
                }
                else
                {
                    _renderer.TurnRecapPanel.Set(TurnRecapScreenTests.RecapOf(7), names);
                    yield return PlayModeWait.Until(() => _renderer.TurnRecapPanel.IsOpen, "the Turn Recap to open");
                    open = _renderer.TurnRecapPanel.Rect;
                }
                Canvas.ForceUpdateCanvases();

                var panel = Bounds(open);
                foreach (var column in _renderer.FloorColumns)
                {
                    var parts = column.GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform)
                        .Concat(column.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled).Select(t => t.rectTransform));
                    foreach (var part in parts)
                        Assert.IsFalse(Bounds(part).Overlaps(panel), $"{column.name}'s {part.name} lies under the {(summaryCard ? "Action Summary" : "Turn Recap")}.");
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = sizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator ManyColumns_ShrinkToFitTheFloor_WithoutOverlapping_BetweenTheCommPodsAndTheHand([Values(false, true)] bool portrait)
        {
            yield return Open(SevenPlanetGroups(), 2, portrait);
            Assert.AreEqual(7, _renderer.FloorColumns.Count, "The scenario puts seven Planet Groups on the Table.");

            var safe = Bounds(_layout.SafeArea);
            var floor = Bounds(_renderer.HoloFloor);
            if (portrait) Assert.AreEqual(safe.center.x, floor.center.x, 1f, "The floor is horizontally centred.");
            else Assert.Greater(safe.xMax - floor.xMax, floor.xMin - safe.xMin, "The landscape floor leaves the room right of it to the panels that open there.");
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

        /// <summary>The landscape width at which <see cref="TwoCompleteSystemsAmongFive"/> crowds the Holo Floor to its minimum column gap.</summary>
        private const int CrowdedWidth = 1535;

        /// <summary>Five Planet Groups: a Complete Lyra and a Complete Draco side by side, then Orion, Cygnus and Andromeda with one Planet each.</summary>
        internal static Scenario TwoCompleteSystemsAmongFive()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            var ids = new[] { "planet.lyra", "planet.lyra", "planet.draco", "planet.draco", "planet.orion", "planet.cygnus", "planet.andromeda" };
            var systems = new[]
            {
                StarSystemId.Lyra, StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Draco, StarSystemId.Orion, StarSystemId.Cygnus,
                StarSystemId.Andromeda,
            };
            var seats = new[] { 0, 2, 4, 6, 8, 10, 11 };
            for (var i = 0; i < ids.Length; i++) deck[seats[i]] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            System.Func<Game, Command> Place(int i) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == ids[i]).InstanceId, systems[i]);
            System.Func<Game, Command> end = g => new EndTurn(viewer);
            System.Func<Game, Command> other = g => new EndTurn(new PlayerId(1));
            // The opponent banks two Money so that their hand is back to seven when their second turn ends.
            System.Func<Game, Command> vault = g => new PlayToVault(new PlayerId(1), g.ViewFor(new PlayerId(1)).Hand.First(c => c.Definition.Id == "money.1").InstanceId);
            return new Scenario("Two complete among five", "Two Complete Systems side by side on a crowded Holo Floor.", 2, deck, new System.Func<Game, Command>[]
                { Place(0), Place(1), Place(2), end, other, Place(3), Place(4), Place(5), end, vault, vault, other, Place(6) });
        }

        internal static Scenario FiveGroupsWithPlanetSwap()
        {
            var scenario = TwoCompleteSystemsAmongFive();
            var definitions = DeckFactory.CreateDeck();
            var deck = scenario.Deck.ToArray();
            deck[1] = definitions.First(d => d.Id == "planet.phoenix");
            deck[14] = definitions.First(d => d.Id == "action.planet-swap");
            var rival = new PlayerId(1);
            System.Func<Game, Command> placeRival = game => new PlacePlanet(rival,
                game.ViewFor(rival).Hand.Single(c => c.Definition.Id == "planet.phoenix").InstanceId, StarSystemId.Phoenix);
            var script = scenario.Script.Take(4).Append(placeRival).Concat(scenario.Script.Skip(4)).ToArray();
            return new Scenario(scenario.Name, scenario.Description, scenario.PlayerCount, deck, script);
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

        private float MinimumColumnGap(float cardWidth)
        {
            var headerWidth = Bounds((RectTransform)_renderer.FloorColumns[0].Find("Group Header")).width;
            return 8f * _layout.transform.lossyScale.x + Mathf.Max(0f, headerWidth - cardWidth);
        }

        [UnityTest]
        public IEnumerator AtFullSize_TheColumnsStandAThirdOfACardWidthApart_OrClearTheirHeaders([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();

            var preferred = Mathf.Max(cardWidth / 3f, MinimumColumnGap(cardWidth));
            Assert.AreEqual(preferred, gaps.Smallest, 0.5f);
            Assert.AreEqual(preferred, gaps.Largest, 0.5f);
        }

        [UnityTest]
        public IEnumerator WhenColumnsDoNotFit_TheGapShrinksBeforeTheCardsDo([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, portrait);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = MinimumColumnGap(cardWidth);

            Assert.Greater(gaps.Smallest, 0f, "The columns never touch.");
            if (cardWidth < fullWidth - 0.5f)
            {
                // Smaller cards mean either the width ran out (the gap is at its minimum) or the height did (the gap is still
                // a third of the smaller card, or, with the width nearly short too, what the width leaves). Either way the gap
                // stays between its minimum and a third of a card.
                Assert.GreaterOrEqual(gaps.Smallest, minimum - 0.5f, "The gap never falls below its minimum.");
                Assert.LessOrEqual(gaps.Largest, cardWidth / 3f + 0.5f, "The gap is never more than a third of a card.");
            }
            else
                Assert.LessOrEqual(gaps.Largest, Mathf.Max(cardWidth / 3f, minimum) + 0.5f, "The cards are full size, so only the gap gave way.");
        }

        [UnityTest]
        public IEnumerator WhenOnlyTheWidthIsShort_TheGapGivesWayAlone_AndTheCardsStayFullSize([Values(2210, 2230, 2250)] int width)
        {
            // Compare the same column heights: the four-slot columns may already be height-limited
            // to clear the HAND strip before width starts constraining them.
            // At 1400 px high, reserving room for the Group Header leaves about 91 px cards. Only the gaps shrink between
            // roughly 2200 and 2264 px wide (the floor is the window less 380 canvas units on the left and the panels' column on the
            // right, GameAreas.LandscapeFloorRightInset = 718, which are 1.296 px each at this height); below that range even the
            // minimum gaps need smaller cards.
            yield return Open(SevenPlanetGroups(), 2, false, 2800, landscapeHeight: 1400);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, false, width, landscapeHeight: 1400);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = MinimumColumnGap(cardWidth);
            Assert.AreEqual(fullWidth, cardWidth, 0.5f, "The cards are still full size.");
            Assert.Less(gaps.Largest, cardWidth / 3f - 0.5f, "The gap is strictly below a third of a card.");
            Assert.Greater(gaps.Smallest, minimum + 0.5f, "The gap has not reached its minimum, so the cards have no reason to shrink.");
        }

        [UnityTest]
        public IEnumerator WhenEvenTheMinimumGapDoesNotFit_TheCardsShrink_WithTheGapAtItsMinimum([Values(2000, 2050)] int width)
        {
            yield return Open(SevenPlanetGroups(), 2, false, 2800, landscapeHeight: 1400);
            var fullWidth = Bounds(_renderer.FloorColumns[0]).width;
            yield return Open(SevenPlanetGroups(), 2, false, width, landscapeHeight: 1400);

            var cardWidth = Bounds(_renderer.FloorColumns[0]).width;
            var gaps = ColumnGaps();
            var minimum = MinimumColumnGap(cardWidth);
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

        private IEnumerable<RectTransform> Ghosts() => _renderer.HoloFloor.GetComponentsInChildren<RectTransform>(true)
            .Where(r => r.name == "Landing ghost" && r.gameObject.activeInHierarchy);

        private static Color FrameOf(RectTransform ghost) => ghost.Find("Frame").GetComponent<Image>().color;

        private static void AssertRgb(Color expected, Color actual, string message)
        {
            Assert.AreEqual(expected.r, actual.r, 0.01f, message);
            Assert.AreEqual(expected.g, actual.g, 0.01f, message);
            Assert.AreEqual(expected.b, actual.b, 0.01f, message);
        }

        /// <summary>The floor surface and every Drop Zone highlight on the floor carry no fill and no outline.</summary>
        private void AssertFloorUnlit()
        {
            var surface = _renderer.HoloFloor.Find("Surface");
            Assert.AreEqual(0f, surface.GetComponent<Image>().color.a, "The floor surface stays clear.");
            Assert.IsNull(surface.GetComponent<Outline>(), "The floor surface has no outline.");
            foreach (var light in _renderer.HoloFloor.GetComponentsInChildren<Image>(true).Where(i => i.name == "DropHighlight"))
            {
                Assert.AreEqual(0f, light.color.a, "A landing place is lit by its ghost, not by a wash.");
                Assert.IsNull(light.GetComponent<Outline>(), "Nor by an outline.");
            }
        }

        [UnityTest]
        public IEnumerator HoldingAPlanetThatStartsAGroup_ShowsOneNewGroupGhost_BesideTheColumns_AndLeavesTheFloorUnlit([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            Assert.AreEqual(1, _renderer.FloorColumns.Count);
            Assert.IsEmpty(Ghosts(), "Nothing is shown while nothing is held.");
            var cardTop = Bounds((RectTransform)_renderer.FloorColumns[0].GetComponentInChildren<CardView>().transform).yMax;

            yield return Drop("planet.phoenix", EmptyFloorPoint, () =>
            {
                var area = _renderer.DropAreaOf(DropZone.Table);
                Assert.IsNotNull(area);
                Assert.IsTrue(area.IsChildOf(_renderer.HoloFloor), "The Table's Drop Zone is the floor.");
                Assert.AreEqual(Bounds(_renderer.HoloFloor), Bounds(area), "It still covers the whole floor: the hit area is unchanged.");
                AssertFloorUnlit();

                var ghost = Ghosts().Single();
                Assert.AreEqual("NEW GROUP", ghost.Find("Label").GetComponent<TMP_Text>().text);
                AssertRgb(Tokens.Colors.Accent, FrameOf(ghost), "A new group's ghost is the accent colour.");
                var column = Bounds(_renderer.FloorColumns[0]);
                var card = Bounds(ghost);
                Assert.AreEqual(column.width, card.width, 0.5f, "It is as wide as a card of the floor.");
                Assert.AreEqual(cardTop, card.yMax, 0.5f, "It stands level with the cards of the row.");
                Assert.GreaterOrEqual(card.xMin, column.xMax, "It lies beside the last column.");
                var floor = Bounds(_renderer.HoloFloor);
                Assert.GreaterOrEqual(card.xMin, floor.xMin - 0.5f);
                Assert.LessOrEqual(card.xMax, floor.xMax + 0.5f);
            });

            CollectionAssert.AreEqual(new[] { "Column Draco", "Column Phoenix" }, _renderer.FloorColumns.Select(c => c.name),
                "A new Planet Group starts at the end of the floor.");
            Assert.IsEmpty(Ghosts(), "The ghosts are gone after the drop.");
        }

        [UnityTest]
        public IEnumerator TheNewGroupGhost_WhenTheLastRowIsFull_StandsInFreeFloorOverNoCard(
            [Values(false, true)] bool portrait, [Values(1100, 1920)] int landscapeWidth)
        {
            if (portrait && landscapeWidth != 1920) Assert.Ignore("The width only varies the landscape floor.");
            yield return Open(SixPlanetGroupsAndCassiopeiaInHand(), 2, portrait, landscapeWidth);
            Assert.AreEqual(6, _renderer.FloorColumns.Count, "The scenario puts six Planet Groups on the Table.");

            yield return Drop("planet.cassiopeia", EmptyFloorPoint, () =>
            {
                var ghost = Bounds(Ghosts().Single());
                var floor = Bounds(_renderer.HoloFloor);
                Assert.GreaterOrEqual(ghost.xMin, floor.xMin - 0.5f, "The ghost is on the floor.");
                Assert.LessOrEqual(ghost.xMax, floor.xMax + 0.5f);
                Assert.GreaterOrEqual(ghost.yMin, floor.yMin - 0.5f);
                Assert.LessOrEqual(ghost.yMax, floor.yMax + 0.5f);
                foreach (var card in _renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()))
                    Assert.IsFalse(Bounds((RectTransform)card.transform).Overlaps(ghost), $"The ghost lies over {card.name}.");
            });
        }

        [UnityTest]
        public IEnumerator HoldingADualPlanet_ShowsAGhostBelowTheLastCardOfTheGroupItFits_InItsColour_AndANewGroupGhost([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            var draco = _renderer.FloorColumns.Single();
            var lastCard = Bounds((RectTransform)draco.GetComponentsInChildren<CardView>().Last().transform);

            yield return Drop("dual.draco-andromeda", () => Centre(draco), () =>
            {
                Assert.AreSame(draco, _renderer.DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Draco)), "The column stays the Drop Zone.");
                AssertFloorUnlit();
                var ghosts = Ghosts().ToArray();
                Assert.AreEqual(2, ghosts.Length, "One for the Draco group it fits, one where it would start Andromeda.");
                var slot = ghosts.Single(g => g.IsChildOf(draco));
                AssertRgb(CardPalette.SystemColour(StarSystemId.Draco), FrameOf(slot), "A group's ghost is in the Star System's colour.");
                var clip = slot.GetComponentInParent<RectMask2D>();
                Assert.IsNotNull(clip, "The slot is clipped so that it only shows below the last card.");
                Assert.AreEqual(lastCard.yMin, Bounds((RectTransform)clip.transform).yMax, 0.5f, "The clip starts under the last card.");
                Assert.IsNull(ghosts.Single(g => !g.IsChildOf(draco)).GetComponentInParent<RectMask2D>(), "The new group's ghost shows whole.");
            });

            var column = _renderer.FloorColumns.Single();
            Assert.AreEqual("Column Draco", column.name);
            CheckPips(column.Find("Group Header"), StarSystemId.Draco, 2, 2);
        }

        [UnityTest]
        public IEnumerator HoldingAPlanetThatFitsNoGroup_ShowsNoGhostOnAnyGroup([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            var draco = _renderer.FloorColumns.Single();

            yield return Drop("planet.lyra", EmptyFloorPoint, () =>
            {
                Assert.AreEqual(1, Ghosts().Count());
                Assert.IsEmpty(Ghosts().Where(g => g.IsChildOf(draco)), "Lyra does not fit the Draco group.");
            });
        }

        [UnityTest]
        public IEnumerator DroppingOnAGhost_DoesWhatItsDropZoneDid([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            yield return Drop("planet.phoenix", () => Centre(Ghosts().Single()));
            CollectionAssert.AreEqual(new[] { "Column Draco", "Column Phoenix" }, _renderer.FloorColumns.Select(c => c.name));
        }

        [UnityTest]
        public IEnumerator TheGhosts_BreatheSlowly_AndStandStillAtTheMiddleOfTheBreathUnderReduceMotion()
        {
            yield return Open(DracoOnTheFloor(), 2, false);
            CardDrag Phoenix() => _renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>()
                .Single(c => c.name.StartsWith("planet.phoenix#")).GetComponent<CardDrag>();
            PointerEventData Pointer() => new PointerEventData(EventSystem.current)
                { pointerId = 42, position = Centre((RectTransform)Phoenix().transform), dragging = true };

            var pointer = Pointer();
            Phoenix().OnBeginDrag(pointer);
            var group = Ghosts().Single().GetComponent<CanvasGroup>();
            // It breathes: watched from the first frame, its opacity moves over a range within a few breaths.
            var seen = new List<float>();
            yield return PlayModeWait.Until(() =>
            {
                seen.Add(group.alpha);
                return seen.Max() - seen.Min() > 0.2f;
            }, "the ghost to breathe");
            Assert.Greater(seen.Max() - seen.Min(), 0.2f, "It breathes.");
            Phoenix().OnEndDrag(pointer);
            yield return WaitForPlayback();

            _renderer.ReduceMotion = true;
            pointer = Pointer();
            Phoenix().OnBeginDrag(pointer);
            group = Ghosts().Single().GetComponent<CanvasGroup>();
            // Reduce Motion keeps it still: it reaches the middle of the breath, and over the next frames never moves from it.
            yield return PlayModeWait.Until(() => Mathf.Abs(group.alpha - LandingGhost.StillAlpha) < 0.0001f,
                "the ghost to show the middle of the breath");
            var still = new List<float>();
            for (var frame = 0; frame < StillFrames; frame++)
            {
                still.Add(group.alpha);
                yield return null;
            }
            Assert.IsTrue(still.All(alpha => Mathf.Abs(alpha - LandingGhost.StillAlpha) < 0.0001f),
                $"Reduce Motion keeps it still at the middle of the breath (saw {still.Min()} to {still.Max()}).");
            Phoenix().OnEndDrag(pointer);
        }

        [UnityTest]
        public IEnumerator ADualPlanetDroppedOnTheColumn_JoinsItsGroup([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);
            var draco = _renderer.FloorColumns.Single();
            yield return Drop("dual.draco-andromeda", () => Centre(draco));
            CheckPips(_renderer.FloorColumns.Single().Find("Group Header"), StarSystemId.Draco, 2, 2);
        }

        [UnityTest]
        public IEnumerator ADualPlanetDroppedOnEmptyFloor_StartsItsOtherStarSystem([Values(false, true)] bool portrait)
        {
            yield return Open(DracoOnTheFloor(), 2, portrait);

            yield return Drop("dual.draco-andromeda", EmptyFloorPoint);

            CollectionAssert.AreEqual(new[] { "Column Draco", "Column Andromeda" }, _renderer.FloorColumns.Select(c => c.name));
        }

        [UnityTest]
        public IEnumerator TouchingAColumnOutsideAChoice_OpensNothing()
        {
            yield return OpenWithMouse(Scenarios.TablesInPlay, 3);
            yield return Click(LabelPoint(_renderer.FloorColumns[0]));
            Assert.IsNull(_renderer.transform.Find("Popover"));
            Assert.IsFalse(_renderer.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Popover"));
        }

        [UnityTest]
        public IEnumerator TheFloor_HasNoWashOrOvalBehindItsCards([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var surface = _renderer.HoloFloor.Find("Surface");
            Assert.IsNull(surface.Find("Nebula"), "No nebula layer lies behind the cards.");
            Assert.IsNull(surface.Find("Glass"), "No glass layer lies behind the cards.");
            Assert.AreEqual(0, surface.childCount, "Nothing is drawn on the floor surface itself.");
            Assert.AreEqual(0f, surface.GetComponent<Image>().color.a, "The surface itself is clear.");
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

        private void AssertHeadersNeverTouch()
        {
            var headers = _renderer.FloorColumns.Select(c => c.Find("Group Header")).OfType<RectTransform>().ToArray();
            var minimum = 8f * _layout.transform.lossyScale.x - 0.5f;
            for (var a = 0; a < headers.Length; a++)
                for (var b = a + 1; b < headers.Length; b++)
                {
                    var first = Bounds(headers[a]);
                    var second = Bounds(headers[b]);
                    if (first.yMax < second.yMin || second.yMax < first.yMin) continue;
                    var gap = Mathf.Max(second.xMin - first.xMax, first.xMin - second.xMax);
                    Assert.GreaterOrEqual(gap, minimum, $"Headers {a} and {b} come closer than 8 px.");
                }
        }

        [UnityTest]
        public IEnumerator FiveHeaders_NeverTouch_AtBothTextSizes_OnAFullAndACrowdedFloor(
            [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize, [Values(1920, CrowdedWidth)] int width)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open(TwoCompleteSystemsAmongFive(), 2, portrait: false, width);
                Assert.AreEqual(5, _renderer.FloorColumns.Count);
                AssertHeadersNeverTouch();
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator HeadersKeepTheirSize_WhenTheFloorIsCrowded()
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Open(TwoCompleteSystemsAmongFive(), 2, false, 700, landscapeHeight: 1400);
                var headers = _renderer.FloorColumns.Select(c => (RectTransform)c.Find("Group Header")).ToArray();
                Assert.That(headers.Select(h => h.localScale), Is.All.EqualTo(Vector3.one));
                AssertHeadersNeverTouch();
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator TheTallestColumn_AndItsReflection_ClearTheHandStrip([Values(false, true)] bool portrait)
        {
            yield return Open(FourPlanetGroups(), 2, portrait);
            var strip = Bounds((RectTransform)_renderer.HandOf(new PlayerId(0)).Find("Hand pip strip"));
            foreach (var column in _renderer.FloorColumns)
            {
                var reflection = Bounds((RectTransform)column.Find("Reflection"));
                Assert.GreaterOrEqual(reflection.yMin, strip.yMax - 0.5f, "The column's reflection clears the HAND strip.");
            }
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
        public IEnumerator TheTaxPills_StayReadableOverTheFloor([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.OneMoveFromWinning, 2, portrait);

            var screen = (RectTransform)_layout.transform;
            foreach (var column in _renderer.FloorColumns)
                Assert.IsNull(OnScreenText.WhyUnreadable(TaxOf(column), screen), column.name);
        }
    }
}
