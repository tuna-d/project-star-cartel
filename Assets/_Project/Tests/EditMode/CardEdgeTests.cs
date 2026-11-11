using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// A card's colour strips (name plate, Tax Levy ribbon) have hard rectangle edges that turn into stairs when the card
    /// sways. <see cref="StripEdge"/> softens the long edges; these tests keep it inside the card and in the strip's colours.
    /// </summary>
    public class CardEdgeTests
    {
        private static (Canvas canvas, CardView card) Open(string path)
        {
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(path), canvasObject.transform);
            return (canvasObject.GetComponent<Canvas>(), card);
        }

        private static Mesh MeshOf(StripEdge edge)
        {
            edge.Rebuild(CanvasUpdate.PreRender);
            return edge.canvasRenderer.GetMesh();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ThePlateEdge_FeathersTheTopAndBottom_InTheBandColours_WithinThePlate(bool zoomed)
        {
            var (canvas, card) = Open(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
            try
            {
                card.Show(Regional, null);
                var plate = (RectTransform)card.transform.Find("Face/NamePlate");
                LayoutRebuilder.ForceRebuildLayoutImmediate(plate);
                var edge = plate.GetComponent<StripEdge>();
                Assert.IsNotNull(edge, "The plate has a soft edge.");
                Assert.IsFalse(edge.raycastTarget);

                var mesh = MeshOf(edge);
                Assert.Greater(mesh.vertexCount, 0);
                var vertices = mesh.vertices;
                var colours = mesh.colors32;
                var rect = plate.rect;
                // Soft, never more than a pixel or two beyond the plate's own rectangle: it stays inside the card.
                Assert.That(vertices.Min(v => v.x), Is.GreaterThanOrEqualTo(rect.xMin - 0.01f));
                Assert.That(vertices.Max(v => v.x), Is.LessThanOrEqualTo(rect.xMax + 0.01f));
                Assert.That(vertices.Max(v => v.y), Is.LessThanOrEqualTo(rect.yMax + StripEdge.Reach + 0.01f));
                Assert.That(vertices.Min(v => v.y), Is.GreaterThanOrEqualTo(rect.yMin - StripEdge.Reach - 0.01f));
                Assert.IsTrue(colours.Any(c => c.a == 0), "The outer rim is transparent.");
                Assert.IsTrue(colours.Any(c => c.a == 255), "The inside is solid.");

                var bands = plate.GetComponentsInChildren<Image>().Select(i => "#" + ColorUtility.ToHtmlStringRGB(i.color)).Distinct().OrderBy(h => h).ToArray();
                var feather = colours.Select(c => "#" + ColorUtility.ToHtmlStringRGB(c)).Distinct().OrderBy(h => h).ToArray();
                CollectionAssert.AreEqual(bands, feather, "Same colours as the bands.");

                // The bands stop where the soft edge starts, so the stairs of their hard edge are covered.
                foreach (var band in plate.GetComponentsInChildren<Image>())
                    Assert.That(band.rectTransform.rect.height, Is.EqualTo(rect.height - 2f * StripEdge.Inset).Within(0.01f));
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void TheRogueRainbow_GetsASoftEdgeToo_AndTheRibbonHasOne()
        {
            var (canvas, card) = Open(CardPrefabBuilder.CardPath);
            try
            {
                card.Show(Rogue, null, CardPlacement.WildcardIn(StarSystemId.Cygnus));
                var plate = (RectTransform)card.transform.Find("Face/NamePlate");
                LayoutRebuilder.ForceRebuildLayoutImmediate(plate);
                var colours = MeshOf(plate.GetComponent<StripEdge>()).colors32.Select(c => "#" + ColorUtility.ToHtmlStringRGB(c)).Distinct().ToArray();
                CollectionAssert.Contains(colours, "#4CC9F0", "The solid half's colour.");
                CollectionAssert.Contains(colours, "#FF4D4D", "The rainbow's first colour.");
                CollectionAssert.Contains(colours, "#E257C8", "The rainbow's last colour.");

                Assert.IsNotNull(card.transform.Find("Face/Ribbon").GetComponent<StripEdge>());
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        // The card's outer edge and the edge between its frame and its face are made of the sprite's hard straight sides, so when
        // the card is tilted (the hand's fan, a drag, the zoom) they turn into stairs. CardEdgeMesh draws both edges soft.
        private const float Width = 200f;
        private const float Height = 280f;
        private const float Radius = 9f;
        private const float Thickness = 4f;

        private static float InsetOf(Vector2 point) => Mathf.Min(point.x, point.y, Width - point.x, Height - point.y);

        [Test]
        public void TheFrameMesh_FadesInFromTheOutline_AndStaysInsideIt()
        {
            var mesh = CardEdgeMesh.Frame(Width, Height, Radius);
            Assert.Greater(mesh.Points.Count, 0);
            Assert.AreEqual(mesh.Points.Count, mesh.Alphas.Count);
            Assert.That(mesh.Points.All(p => p.x >= 0f && p.x <= Width && p.y >= 0f && p.y <= Height), "inside the card's outline");
            var points = mesh.Points.Select((p, i) => (inset: InsetOf(p), alpha: mesh.Alphas[i])).ToArray();
            Assert.That(points.Where(t => t.alpha == 0f).Min(t => t.inset), Is.EqualTo(0f).Within(0.001f), "clear at the outline itself");
            Assert.That(points.Where(t => t.alpha == 1f).Min(t => t.inset), Is.EqualTo(CardEdgeMesh.Feather).Within(0.001f), "solid from one feather in");
            Assert.That(points.All(t => t.alpha == 0f || t.alpha == 1f), "a feather wide and no more");
            Assert.That(mesh.Points.All(p => Vector2.Distance(p, Vector2.zero) > 0.01f), "its corners are rounded off");
            Assert.IsTrue(mesh.Points.Any(p => Mathf.Abs(p.x - Width / 2f) < 0.01f && Mathf.Abs(p.y - Height / 2f) < 0.01f), "filled to the middle");
        }

        [Test]
        public void TheRimMesh_CoversTheFacesEdge_AndFadesOutInsideTheFace()
        {
            var mesh = CardEdgeMesh.Rim(Width, Height, Radius, Thickness);
            Assert.Greater(mesh.Points.Count, 0);
            var points = mesh.Points.Select((p, i) => (inset: InsetOf(p), alpha: mesh.Alphas[i])).ToArray();
            Assert.That(points.Min(t => t.inset), Is.EqualTo(Thickness - CardEdgeMesh.Lead).Within(0.001f), "it never comes near the outline");
            Assert.That(points.Where(t => t.inset <= Thickness + 0.001f).All(t => t.alpha == 1f), "solid up to the face's edge, which it hides");
            Assert.That(points.Where(t => t.alpha == 0f).Min(t => t.inset), Is.EqualTo(Thickness + CardEdgeMesh.Cover + CardEdgeMesh.Feather).Within(0.001f),
                "a feather wide, clear on the inside");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheCardsFrameAndRim_DrawInTheFramesColour_WithinTheCard(bool zoomed)
        {
            var (canvas, card) = Open(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
            try
            {
                card.Show(Regional, null);
                var frame = card.GetComponent<CardEdge>();
                var rimRect = card.transform.Find("Rim");
                Assert.IsNotNull(rimRect, "with a rim over its face");
                var rim = rimRect.GetComponent<CardEdge>();
                Assert.IsNotNull(frame, "the card's own image is the soft frame");
                Assert.IsNotNull(rim);
                Assert.AreEqual(frame.color, rim.color);
                Assert.IsFalse(rim.raycastTarget);
                Assert.Greater(rim.transform.GetSiblingIndex(), card.transform.Find("Face").GetSiblingIndex(), "over the face");

                foreach (var edge in new[] { frame, rim })
                {
                    edge.Rebuild(CanvasUpdate.PreRender);
                    var mesh = edge.canvasRenderer.GetMesh();
                    Assert.Greater(mesh.vertexCount, 0);
                    var rect = ((RectTransform)edge.transform).rect;
                    Assert.That(mesh.vertices.All(v => v.x >= rect.xMin - 0.01f && v.x <= rect.xMax + 0.01f && v.y >= rect.yMin - 0.01f && v.y <= rect.yMax + 0.01f));
                    var colours = mesh.colors32.Select(c => "#" + ColorUtility.ToHtmlStringRGB(c)).Distinct().ToArray();
                    CollectionAssert.AreEqual(new[] { "#" + ColorUtility.ToHtmlStringRGB(frame.color) }, colours, "only the frame's colour");
                    Assert.IsTrue(mesh.colors32.Any(c => c.a == 0) && mesh.colors32.Any(c => c.a == 255));
                }
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void AStripWithoutBands_DrawsNothing()
        {
            var (canvas, card) = Open(CardPrefabBuilder.CardPath);
            try
            {
                card.Show(Bounty, null);
                var ribbon = (RectTransform)card.transform.Find("Face/Ribbon");
                Assert.IsFalse(ribbon.gameObject.activeSelf, "A Bounty has no ribbon.");
                ribbon.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(ribbon);
                Assert.AreEqual(0, MeshOf(ribbon.GetComponent<StripEdge>()).vertexCount);
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }
    }
}
