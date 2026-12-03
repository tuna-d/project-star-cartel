using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary>
    /// The shared player avatar, the Dial (docs/art/v0781-polish, index26.html, D): three outer ring segments each full or dim,
    /// a ring of fine ticks at about half opacity, a core disc tinted with the player's colour, and the initial in that colour.
    /// The expected values are the mockup's proportions, in shares of the avatar's radius.
    /// </summary>
    public class PlayerAvatarTests
    {
        private static readonly Color Gold = new Color32(245, 190, 102, 255);

        private GameObject _root;
        private RectTransform _canvas;

        [SetUp]
        public void BuildCanvas()
        {
            _root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = (RectTransform)_root.transform;
        }

        [TearDown]
        public void DestroyCanvas() => Object.DestroyImmediate(_root);

        private PlayerAvatar Avatar(string initial = "N", float size = 100f)
        {
            var avatar = PlayerAvatar.Create("Avatar", _canvas, null, Gold, initial, size);
            Canvas.ForceUpdateCanvases();
            return avatar;
        }

        /// <summary>One mesh vertex: where it lies as a share of the radius and its clockwise angle from the top, and its colour.</summary>
        private struct Spot
        {
            public float Radius;
            public float Degrees;
            public Color32 Colour;
        }

        private static List<Spot> Spots(PlayerAvatar avatar)
        {
            Canvas.ForceUpdateCanvases();
            var mesh = avatar.canvasRenderer.GetMesh();
            var radius = Mathf.Min(avatar.rectTransform.rect.width, avatar.rectTransform.rect.height) / 2f;
            var centre = avatar.rectTransform.rect.center;
            var spots = new List<Spot>();
            var vertices = mesh.vertices;
            var colours = mesh.colors32;
            for (var i = 0; i < vertices.Length; i++)
            {
                var offset = (Vector2)vertices[i] - centre;
                var degrees = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
                spots.Add(new Spot { Radius = offset.magnitude / radius, Degrees = (degrees + 360f) % 360f, Colour = colours[i] });
            }
            Object.DestroyImmediate(mesh);
            return spots;
        }

        private static bool Within(float degrees, float from, float to) => degrees >= from && degrees <= to;

        /// <summary>The vertices on the outer ring (0.89 to 0.97 of the radius) between two clockwise angles from the top.</summary>
        private static List<Spot> OuterRing(PlayerAvatar avatar, float from, float to) =>
            Spots(avatar).Where(s => s.Radius >= 0.88f && s.Radius <= 0.98f && Within(s.Degrees, from, to)).ToList();

        [Test]
        public void Avatar_ShowsTheGivenInitial_InTheGivenColour_AndSizeFollowsTheRect()
        {
            var avatar = Avatar("N", 100f);
            var initial = avatar.GetComponentInChildren<TMP_Text>();
            Assert.AreEqual("N", initial.text);
            Assert.AreEqual(Gold, initial.color);
            Assert.AreEqual(Gold, avatar.Colour);
            Assert.AreEqual(100f, avatar.rectTransform.rect.width, 0.01f);
            Assert.AreEqual(40f, initial.fontSize, 0.01f, "The initial is 0.8 of the radius.");

            avatar.rectTransform.sizeDelta = new Vector2(40f, 40f);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(16f, initial.fontSize, 0.01f, "The initial follows the avatar's size.");
            avatar.Initial = "Z";
            Assert.AreEqual("Z", initial.text);
        }

        [Test]
        public void Avatar_DrawsThreeOuterSegments_AllFullByDefault_WithGapsAtTheTopAndEvery120Degrees()
        {
            var avatar = Avatar();
            for (var segment = 0; segment < PlayerAvatar.SegmentCount; segment++)
            {
                Assert.IsTrue(avatar.IsSegmentFull(segment));
                var drawn = OuterRing(avatar, 12f + 120f * segment, 108f + 120f * segment);
                Assert.IsNotEmpty(drawn, $"Segment {segment} is drawn.");
                Assert.IsTrue(drawn.All(s => s.Colour.a == 255 && s.Colour.r == 245 && s.Colour.g == 190 && s.Colour.b == 102),
                    $"Segment {segment} is the player's colour at full strength.");
            }
            foreach (var gapCentre in new[] { 0f, 120f, 240f })
            {
                var from = gapCentre - 5f;
                var to = gapCentre + 5f;
                var inGap = Spots(avatar).Where(s => s.Radius >= 0.88f && s.Radius <= 0.98f
                    && (Within(s.Degrees, from, to) || Within(s.Degrees + 360f, from, to))).ToList();
                Assert.IsEmpty(inGap, $"There is a gap at {gapCentre} degrees.");
            }
        }

        [Test]
        public void Avatar_SegmentsAreFullOrDimEachOnItsOwn()
        {
            var avatar = Avatar();
            avatar.SetSegment(1, false);
            Assert.IsTrue(avatar.IsSegmentFull(0));
            Assert.IsFalse(avatar.IsSegmentFull(1));
            Assert.IsTrue(avatar.IsSegmentFull(2));

            var dim = OuterRing(avatar, 132f, 228f);
            Assert.IsNotEmpty(dim);
            Assert.IsTrue(dim.All(s => s.Colour.a > 0 && s.Colour.a < 128), "The dim segment is faint but still there.");
            Assert.IsTrue(dim.All(s => s.Colour.r == 245 && s.Colour.g == 190 && s.Colour.b == 102), "It keeps the player's colour.");
            Assert.IsTrue(OuterRing(avatar, 12f, 108f).All(s => s.Colour.a == 255), "The first segment stays full.");
            Assert.IsTrue(OuterRing(avatar, 252f, 348f).All(s => s.Colour.a == 255), "The third segment stays full.");

            avatar.SetSegment(1, true);
            avatar.SetSegment(0, false);
            avatar.SetSegment(2, false);
            Assert.IsTrue(OuterRing(avatar, 132f, 228f).All(s => s.Colour.a == 255));
            Assert.IsTrue(OuterRing(avatar, 12f, 108f).All(s => s.Colour.a < 128));
            Assert.IsTrue(OuterRing(avatar, 252f, 348f).All(s => s.Colour.a < 128));
        }

        [Test]
        public void Avatar_DrawsAFineTickRingAtAboutHalfOpacity_AndAWellCoreTintedByTheColour()
        {
            var avatar = Avatar();
            var spots = Spots(avatar);
            var ticks = spots.Where(s => s.Radius >= 0.68f && s.Radius <= 0.88f && s.Colour.a < 255).ToList();
            Assert.IsNotEmpty(ticks);
            Assert.IsTrue(ticks.All(s => Mathf.Abs(s.Colour.a - 140) <= 10), "Ticks are at about half opacity.");
            foreach (var quarter in new[] { 0f, 90f, 180f, 270f })
                Assert.IsTrue(ticks.Any(s => Within(s.Degrees, quarter, quarter + 90f)), $"Ticks run all the way round ({quarter}).");

            var core = spots.First(s => s.Radius < 0.05f);
            var well = Tokens.Colors.Well;
            Assert.AreEqual(Mathf.RoundToInt(Mathf.Lerp(well.r, Gold.r, 0.2f) * 255f), core.Colour.r, 2f, "The core is the well tinted 20 % with the colour.");
            Assert.AreEqual(Mathf.RoundToInt(Mathf.Lerp(well.g, Gold.g, 0.2f) * 255f), core.Colour.g, 2f);
            Assert.AreEqual(Mathf.RoundToInt(Mathf.Lerp(well.b, Gold.b, 0.2f) * 255f), core.Colour.b, 2f);
            Assert.AreEqual(255, core.Colour.a);
            Assert.IsEmpty(spots.Where(s => s.Radius > 0.98f), "Nothing is drawn outside the avatar.");
            var coreEdge = spots.Where(s => s.Colour.a == 255 && s.Radius > 0.6f && s.Radius < 0.7f).ToList();
            Assert.IsNotEmpty(coreEdge, "The core reaches about 0.67 of the radius.");
        }

        [Test]
        public void ChangingTheColour_RedrawsTheDial_AndTheInitial()
        {
            var avatar = Avatar();
            var blue = new Color32(114, 168, 250, 255);
            avatar.Colour = blue;
            Assert.AreEqual((Color)blue, avatar.GetComponentInChildren<TMP_Text>().color);
            Assert.IsTrue(OuterRing(avatar, 12f, 108f).All(s => s.Colour.r == 114 && s.Colour.g == 168 && s.Colour.b == 250));
        }

        [Test]
        public void InitialOf_IsTheFirstLetterOfTheTrimmedName_InCapitals()
        {
            Assert.AreEqual("A", PlayerAvatar.InitialOf("ada"));
            Assert.AreEqual("N", PlayerAvatar.InitialOf("  nyra "));
            Assert.AreEqual("?", PlayerAvatar.InitialOf("   "));
        }
    }
}
