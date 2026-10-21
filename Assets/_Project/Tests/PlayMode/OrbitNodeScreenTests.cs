using System.Collections;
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
    /// The Orbit Rail node as the player sees it (a tilted orbit with its Planets on it, the Star System's name and a Tax
    /// pill), and the orbit map it sits on: centred between the Comm Pods and the hand, six nodes (four in portrait) on
    /// the inner orbit and the rest smaller on the outer one, with its core pulsing unless Reduce Motion is on. Runs in both layouts.
    /// </summary>
    public class OrbitNodeScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private IEnumerator Open(string scenario, int players, bool portrait) => Open(Scenarios.Find(scenario), players, portrait);

        private IEnumerator Open(Scenario scenario, int players, bool portrait)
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
            var width = portrait ? 720 : 1920;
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
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        private static TMP_Text TextNamed(Transform root, string name) => root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);

        private static Image ImageNamed(Transform root, string name) => root.GetComponentsInChildren<Image>().Single(i => i.name == name);

        private static Scenario SystemPlaceScenario(int groups)
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            var ids = new[] { "planet.draco", "planet.lyra", "planet.orion", "dual.draco-andromeda", "planet.phoenix" };
            for (var i = 0; i < ids.Length; i++) deck[i * 2] = definitions.First(d => d.Id == ids[i]);
            var systems = new[] { StarSystemId.Draco, StarSystemId.Lyra, StarSystemId.Orion };
            var viewer = new PlayerId(0);
            var script = new System.Collections.Generic.List<System.Func<Game, Command>>();
            for (var i = 0; i < groups; i++)
            {
                var group = i;
                script.Add(g => new PlacePlanet(viewer, g.ViewFor(viewer).Hand.First(c => c.Definition.Id == ids[group]).InstanceId, systems[group]));
            }
            script.Add(g => new EndTurn(viewer));
            script.Add(g => new EndTurn(new PlayerId(1)));
            return new Scenario("System places", "Empty and new-system places accept a Planet.", 2, deck, script);
        }

        private static Vector2 Centre(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        [UnityTest]
        public IEnumerator EmptyAndNewSystemPlaces_AcceptADroppedPlanet_InBothLayouts([Values(false, true)] bool portrait, [Values(0, 1, 3)] int groups)
        {
            yield return Open(SystemPlaceScenario(groups), 2, portrait);
            var place = _renderer.RailMap.Find(groups < 3 ? $"System place {groups + 1}" : "New system place") as RectTransform;
            Assert.IsNotNull(place, "The remaining SYSTEM places or the new-system + place are visible.");
            var labels = _renderer.RailMap.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            for (var i = groups + 1; i <= 3; i++) CollectionAssert.Contains(labels, $"SYSTEM {i}");
            if (groups >= 3) CollectionAssert.Contains(labels, "+");
            var card = _renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>()
                .Single(c => c.name.StartsWith(groups == 0 ? "planet.draco#" : "dual.draco-andromeda#"));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = 42, position = Centre((RectTransform)card.transform), dragging = true };
            var drag = card.GetComponent<CardDrag>();
            drag.OnBeginDrag(pointer);
            if (groups > 0) Assert.AreSame(place, _renderer.DropAreaOf(DropZone.Table), "A Planet with an existing-group option starts a new group at the free place.");
            pointer.position = Centre(place);
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.AreEqual(groups + 1, _renderer.RailNodes.Count, "Dropping on the place starts a new Planet Group.");
        }

        [UnityTest]
        public IEnumerator APlanetThatFitsNoGroup_LightsAndDropsOnTheWholeMap([Values(false, true)] bool portrait)
        {
            yield return Open(SystemPlaceScenario(1), 2, portrait);
            var card = _renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith("planet.phoenix#"));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = 43, position = Centre((RectTransform)card.transform), dragging = true };
            var drag = card.GetComponent<CardDrag>();
            drag.OnBeginDrag(pointer);
            Assert.AreSame(_renderer.RailMap, _renderer.DropAreaOf(DropZone.Table));
            Assert.IsNotNull(_renderer.RailMap.Find("DropHighlight"), "The whole map lights up.");
            pointer.position = Centre(_renderer.RailMap);
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.IsTrue(_renderer.RailNodes.Any(n => n.name == "Node Phoenix"));
        }

        [UnityTest]
        public IEnumerator ANode_DrawsAWiderThanTallOrbit_WithOneDotPerPlanetTheSystemNeedsOnTheEllipse([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);

            var node = _renderer.RailNodes.Single();

            var orbit = ImageNamed(node, "Orbit").rectTransform;
            Assert.Greater(orbit.rect.width, orbit.rect.height * 1.5f, "The orbit is an ellipse, wider than tall.");
            var dots = node.GetComponentsInChildren<Image>().Where(i => i.name == "Planet" || i.name == "Empty").ToArray();
            Assert.AreEqual(4, dots.Length, "One dot per Planet the Star System needs.");
            Assert.AreEqual(3, dots.Count(d => d.name == "Planet"));
            var empty = dots.Single(d => d.name == "Empty");
            Assert.AreEqual(0, empty.transform.childCount, "A missing Planet is a real ring, not a dark disc laid over a dot.");
            foreach (var dot in dots)
            {
                var local = orbit.InverseTransformPoint(dot.rectTransform.TransformPoint(dot.rectTransform.rect.center));
                var normal = Mathf.Sqrt(Mathf.Pow((local.x - orbit.rect.center.x) / (orbit.rect.width / 2f), 2f)
                                        + Mathf.Pow((local.y - orbit.rect.center.y) / (orbit.rect.height / 2f), 2f));
                Assert.That(normal, Is.InRange(0.8f, 1.02f), "Every dot sits on the ellipse.");
            }
        }

        [UnityTest]
        public IEnumerator ANode_ShowsItsNameInItsColour_AndATaxPillBorderedInThatColour_WithoutKr([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);

            var node = _renderer.RailNodes.Single();

            var colour = CardPalette.SystemColour(StarSystemId.Orion);
            Assert.AreEqual("Orion", TextNamed(node, "System").text);
            Assert.AreEqual(colour, TextNamed(node, "System").color);
            var pill = (RectTransform)node.Find("Tax");
            Assert.IsNotNull(pill);
            var border = pill.GetComponent<Image>().color;
            Assert.AreEqual(colour.r, border.r, 0.01f);
            Assert.AreEqual(colour.g, border.g, 0.01f);
            Assert.AreEqual(colour.b, border.b, 0.01f);
            Assert.AreEqual(Crystals.Format(3), TextNamed(pill, "Amount").text);
            Assert.IsFalse(TextNamed(pill, "Amount").text.Contains("Kr"));
            Assert.Greater(Bounds(pill).width, Bounds(pill).height, "A pill is wider than tall.");
        }

        [Test]
        public void TheNodeIsOneElementInTwoSizes_TheSmallOneKeepsEveryPart()
        {
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var font = TMP_Settings.defaultFontAsset;
                var style = new OrbitNodeStyle { Heading = font, Bold = font, Body = font };
                var data = OrbitNodeData.ForGroup("Lyra", CardPalette.SystemColour(StarSystemId.Lyra), 3, 2, false, true, "3 Cr");
                var full = OrbitNode.Build(canvasObject.transform, style, data, OrbitNodeSize.Full, 0f, 0f);
                var small = OrbitNode.Build(canvasObject.transform, style, data, OrbitNodeSize.Small, 0f, 0f);

                Assert.Less(small.rect.width, full.rect.width);
                Assert.Less(small.rect.height, full.rect.height);
                foreach (var node in new[] { full, small })
                {
                    Assert.AreEqual(3, node.GetComponentsInChildren<Image>().Count(i => i.name == "Planet" || i.name == "Empty"));
                    Assert.AreEqual(2, node.GetComponentsInChildren<Image>().Count(i => i.name == "Planet"));
                    Assert.AreEqual("Lyra", TextNamed(node, "System").text);
                    Assert.AreEqual("3 Cr", OrbitNode.TaxLabel(node).text);
                    Assert.IsNotNull(node.Find("Add-ons"));
                    Assert.IsNull(node.Find("Star"));
                }
                Assert.Less(ImageNamed(small, "Orbit").rectTransform.rect.width, ImageNamed(full, "Orbit").rectTransform.rect.width);
            }
            finally { Object.DestroyImmediate(canvasObject); }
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
            return new Scenario("Seven Planet Groups", "Seven Planet Groups on the orbit map.", 2, deck, new[]
            {
                Place(0), Place(1), Place(2), end, other, Place(3), Place(4), Place(5), end, vault, vault, other, Place(6),
            });
        }

        private IEnumerator OpenSeven(bool portrait)
        {
            yield return Open(SevenPlanetGroups(), 2, portrait);
            Assert.AreEqual(7, _renderer.RailNodes.Count, "The scenario puts seven Planet Groups on the Table.");
        }

        [UnityTest]
        public IEnumerator TheUnassignedRoguePlanetNode_IsDrawnLast_InTheLastSlotOfTheMap([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.PlanetsToPlace, 2, portrait);

            var nodes = _renderer.RailNodes;

            Assert.AreEqual(2, nodes.Count, "An Orion group and the Unassigned Rogue Planet node.");
            Assert.AreEqual("Node Orion", nodes[0].name);
            Assert.AreEqual("Node Unassigned", nodes[nodes.Count - 1].name, "The Unassigned node is the last one drawn, in the last slot.");
        }

        [UnityTest]
        public IEnumerator TheOrbitMap_DrawsACore_Orbits_AFaintGrid_AndAnAsteroidBelt([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);

            var map = _renderer.RailMap;

            Assert.IsNotNull(map);
            Assert.IsNotNull(_renderer.RailCore);
            foreach (var part in new[] { "Orbit core", "Orbit inner", "Orbit outer" })
                Assert.IsNotNull(map.Find("Backdrop/" + part), part);
            Assert.Greater(map.Find("Backdrop").Cast<Transform>().Count(t => t.name == "Grid"), 3, "A radial grid.");
            Assert.Greater(map.Find("Backdrop").Cast<Transform>().Count(t => t.name == "Asteroid"), 10, "An asteroid belt.");
        }

        [UnityTest]
        public IEnumerator TheOrbitMap_IsCentredBetweenTheCommPodsAndTheHand_AndEveryNodeLiesInsideIt([Values(false, true)] bool portrait)
        {
            yield return OpenSeven(portrait);

            var safe = Bounds(_layout.SafeArea);
            var map = Bounds(_renderer.RailMap);
            Assert.AreEqual(safe.center.x, map.center.x, 1f, "The map is horizontally centred.");
            var commPodsBottom = Bounds(_renderer.CommPodOf(new PlayerId(1))).yMin;
            var handTop = Bounds(_renderer.HandOf(new PlayerId(0))).yMax;
            Assert.LessOrEqual(map.yMax, commPodsBottom + 0.5f, "The map lies under the Comm Pods.");
            Assert.GreaterOrEqual(map.yMin, handTop - 0.5f, "The map lies above the hand.");
            foreach (var node in _renderer.RailNodes)
            {
                var bounds = Bounds(node);
                Assert.GreaterOrEqual(bounds.xMin, map.xMin - 1f, node.name);
                Assert.LessOrEqual(bounds.xMax, map.xMax + 1f, node.name);
                Assert.GreaterOrEqual(bounds.yMin, map.yMin - 1f, node.name);
                Assert.LessOrEqual(bounds.yMax, map.yMax + 1f, node.name);
            }
        }

        [UnityTest]
        public IEnumerator InLandscape_SixNodesSitOnTheInnerOrbitAtFullSize_AndTheSeventhIsSmallerOnTheOuterOrbit()
        {
            yield return OpenSeven(false);

            var nodes = _renderer.RailNodes;
            var centre = Bounds(_renderer.RailMap).center;
            var inner = nodes.Take(6).Select(Bounds).ToArray();
            var outer = Bounds(nodes[6]);

            Assert.IsTrue(inner.All(b => Mathf.Approximately(b.width, inner[0].width)), "The inner nodes share one size.");
            Assert.Less(outer.width, inner[0].width, "The outer node is smaller.");
            var innerReach = inner.Max(b => Mathf.Abs(b.center.x - centre.x));
            Assert.Greater(Mathf.Abs(outer.center.x - centre.x), innerReach, "The outer node lies beyond the inner ones, sideways.");
            Assert.IsNotNull(nodes[6].Find("System"), "In landscape an outer node keeps its name.");
            Assert.IsNotNull(nodes[6].Find("Tax"));
        }

        [UnityTest]
        public IEnumerator TheOrbitMap_DoesNotRunIntoTheDeckOrTheMoveLogBubble([Values(false, true)] bool portrait)
        {
            yield return OpenSeven(portrait);

            var map = Bounds(_renderer.RailMap);
            var deck = Bounds(_renderer.DrawPile);
            var log = Bounds((RectTransform)GameObject.Find("Move log").transform);
            Assert.IsFalse(map.Overlaps(deck), "The orbit map clears the deck.");
            Assert.IsFalse(map.Overlaps(log), "The orbit map clears the Move Log bubble.");
        }

        [UnityTest]
        public IEnumerator InPortrait_FourNodesSitOnTheInnerOrbit_AndTheRestAreSmallerAndNameless_KeepingTheirTax()
        {
            yield return OpenSeven(true);

            var nodes = _renderer.RailNodes;
            var inner = nodes.Take(4).Select(Bounds).ToArray();

            Assert.IsTrue(inner.All(b => Mathf.Approximately(b.width, inner[0].width)), "The inner nodes share one size.");
            foreach (var node in nodes.Take(4)) Assert.IsNotNull(node.Find("System"), node.name + " keeps its name.");
            foreach (var node in nodes.Skip(4))
            {
                Assert.Less(Bounds(node).width, inner[0].width, node.name + " is smaller.");
                Assert.IsNull(node.Find("System"), node.name + " has no name in portrait.");
                Assert.IsNotNull(OrbitNode.TaxLabel(node), node.name + " keeps its Tax.");
            }
        }

        [UnityTest]
        public IEnumerator TheNodes_DoNotOverlapEachOther_InEitherLayout([Values(false, true)] bool portrait)
        {
            yield return OpenSeven(portrait);

            var bounds = _renderer.RailNodes.Select(Bounds).ToArray();
            for (var a = 0; a < bounds.Length; a++)
                for (var b = a + 1; b < bounds.Length; b++)
                    Assert.IsFalse(bounds[a].Overlaps(bounds[b]), $"Nodes {a} and {b} overlap.");
        }

        [UnityTest]
        public IEnumerator TheCorePulse_StopsUnderReduceMotion([Values(false, true)] bool reduce)
        {
            var before = GameLaunch.Settings.ReduceMotion;
            try
            {
                GameLaunch.Settings.ReduceMotion = reduce;
                yield return Open(Scenarios.TablesInPlay, 3, false);
                var glow = _renderer.RailCore.Find("Glow");
                var scales = new System.Collections.Generic.List<float>();
                for (var frame = 0; frame < 40; frame++)
                {
                    scales.Add(glow.localScale.x);
                    yield return new WaitForSecondsRealtime(0.05f);
                }
                if (reduce) Assert.IsTrue(scales.All(s => Mathf.Approximately(s, 1f)), "The core holds still.");
                else Assert.Greater(scales.Max() - scales.Min(), 0.01f, "The core pulses.");
            }
            finally { GameLaunch.Settings.ReduceMotion = before; }
        }
    }
}
