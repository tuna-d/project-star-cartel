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
    /// <summary>
    /// The Orbit Rail node as the player sees it (a tilted orbit with its Planets on it, the Star System's name and a Tax
    /// pill), and the rail's place on the screen: centred between the Comm Pods and the hand under a MY SYSTEMS header,
    /// with a swipe hint only while it overflows. Runs in both layouts.
    /// </summary>
    public class OrbitNodeScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private IEnumerator Open(string scenario, int players, bool portrait)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(scenario), openHands: true,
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

        [UnityTest]
        public IEnumerator TheRail_IsCentredBetweenTheCommPodsAndTheHand_UnderAHeaderWithTheNumberOfPlanetGroups([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.TablesInPlay, 3, portrait);

            var header = _renderer.RailHeader;
            Assert.IsNotNull(header);
            Assert.AreEqual("MY SYSTEMS", TextNamed(header, "Title").text);
            Assert.AreEqual("1", TextNamed(header, "Count").text);

            var safe = Bounds(_layout.SafeArea);
            var nodes = _renderer.RailNodes.Select(Bounds).ToArray();
            var railLeft = nodes.Min(n => n.xMin);
            var railRight = nodes.Max(n => n.xMax);
            Assert.AreEqual(safe.center.x, (railLeft + railRight) / 2f, 1f, "The rail is horizontally centred.");
            Assert.AreEqual(safe.center.x, Bounds(header).center.x, 1f, "So is its header.");
            Assert.Greater(Bounds(header).yMin, nodes.Max(n => n.yMax) - 0.5f, "The header is above the nodes.");

            var commPodsBottom = new[] { 1, 2 }.Min(i => Bounds(_renderer.CommPodOf(new PlayerId(i))).yMin);
            var handTop = Bounds(_renderer.HandOf(new PlayerId(0))).yMax;
            Assert.LessOrEqual(Bounds(header).yMax, commPodsBottom + 0.5f, "The rail lies under the Comm Pods.");
            Assert.GreaterOrEqual(nodes.Min(n => n.yMin), handTop - 0.5f, "The rail lies above the hand.");
        }

        [UnityTest]
        public IEnumerator TheRail_DoesNotRunIntoThePortalOrTheMoveLogBubble([Values(false, true)] bool portrait)
        {
            yield return Open(Scenarios.ScreenShowcase, 4, portrait);

            var rail = Bounds((RectTransform)_renderer.RailScroll.viewport);
            var portal = Bounds(_renderer.DrawPile);
            var log = Bounds((RectTransform)GameObject.Find("Move log").transform);
            Assert.IsFalse(rail.Overlaps(portal), "The rail clears the portal.");
            Assert.IsFalse(rail.Overlaps(log), "The rail clears the Move Log bubble.");
        }

        [UnityTest]
        public IEnumerator TheSwipeHint_ShowsOnlyWhileTheRailOverflows()
        {
            yield return Open(Scenarios.ScreenShowcase, 4, true);
            Assert.IsTrue(_renderer.RailScroll.horizontal, "Six nodes do not fit a phone's width.");
            Assert.IsNotNull(_renderer.RailMoreHint);
            var hint = Bounds(_renderer.RailMoreHint);
            foreach (var part in new[] { "Title", "Count" })
                Assert.IsFalse(hint.Overlaps(Bounds(TextNamed(_renderer.RailHeader, part).rectTransform)), $"The swipe hint clears the header's {part}.");
            StringAssert.Contains("swipe", TextNamed(_renderer.RailMoreHint, "Label").text.ToLowerInvariant());

            yield return Open(Scenarios.ScreenShowcase, 4, false);
            Assert.IsFalse(_renderer.RailScroll.horizontal, "They fit a desktop window.");
            Assert.IsNull(_renderer.RailMoreHint);

            yield return Open(Scenarios.TablesInPlay, 3, true);
            Assert.IsNull(_renderer.RailMoreHint, "One node fits.");
        }
    }
}
