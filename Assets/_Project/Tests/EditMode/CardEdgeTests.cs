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
