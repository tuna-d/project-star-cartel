using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.GameCore;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Card illustrations and procedural fields, their geometry, the Crystal chip and icon fallback.</summary>
    public class CardArtTests
    {
        private static CardFace Face(CardDefinition definition) =>
            CardFace.For(definition, CardVisualDefaults.For(definition).Colours);

        [Test]
        public void EachCardFamily_WantsItsKindOfArt()
        {
            Assert.AreEqual(CardArtKind.Single, Face(Andromeda).Art);
            Assert.AreEqual(CardArtKind.Blend, Face(PhoenixOrion).Art);
            Assert.AreEqual(CardArtKind.Single, Face(Rogue).Art);
            Assert.AreEqual(CardArtKind.None, Face(Regional).Art);
            Assert.AreEqual(CardArtKind.Single, Face(Universal).Art);
            Assert.AreEqual(CardArtKind.Single, Face(Bounty).Art);
            Assert.AreEqual(CardArtKind.Single, Face(RaiseShields).Art);
            Assert.AreEqual(CardArtKind.None, Face(Money5).Art);
        }

        [Test]
        public void OnlyTheRegionalTaxLevy_ShowsTheTaxEmblemOverItsArt()
        {
            Assert.IsTrue(Face(Regional).TaxEmblemOverArt);
            Assert.IsFalse(Face(Universal).TaxEmblemOverArt);
            Assert.IsFalse(Face(Andromeda).TaxEmblemOverArt);
        }

        [TestCase(CardArtKind.Single, true, false, CardArtKind.Single)]
        [TestCase(CardArtKind.Single, false, false, CardArtKind.None)]
        [TestCase(CardArtKind.Blend, true, true, CardArtKind.Blend)]
        [TestCase(CardArtKind.Split, true, true, CardArtKind.Split)]
        [TestCase(CardArtKind.Blend, true, false, CardArtKind.Single)]
        [TestCase(CardArtKind.Split, false, true, CardArtKind.None)]
        [TestCase(CardArtKind.None, true, true, CardArtKind.None)]
        public void MissingIllustrations_DegradeTheArt_ToWhatIsThere(CardArtKind wanted, bool first, bool second, CardArtKind expected)
        {
            Assert.AreEqual(expected, CardFace.ResolveArt(wanted, first, second));
        }

        [Test]
        public void Money_IsACrystalChip_InItsValueColour()
        {
            foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Money))
            {
                var face = Face(definition);
                Assert.IsTrue(face.CrystalChip, definition.Id);
                Assert.AreEqual(CardPalette.Background, face.FaceColour, definition.Id);
                Assert.AreEqual(CardPalette.ValueColour(definition.CashValue), face.ChipColour, definition.Id);
            }
            Assert.IsFalse(Face(Andromeda).CrystalChip);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AllRegionalTaxLevies_ShowAFieldAndLargeCentredEmblem_WithoutPlanetArt(bool zoomed)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                var levies = CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.RegionalTaxLevy).ToArray();
                Assert.AreEqual(5, levies.Length);
                foreach (var levy in levies)
                {
                    card.Show(levy, library.Find(levy.Id));
                    Assert.IsFalse(card.transform.Find("Face/ArtFirst").gameObject.activeSelf, levy.Id);
                    Assert.IsFalse(card.transform.Find("Face/ArtSecond").gameObject.activeSelf, levy.Id);
                    Assert.IsFalse(card.transform.Find("Face/Icon").gameObject.activeSelf, levy.Id);
                    var field = card.transform.Find("Face/TaxField");
                    Assert.IsNotNull(field, levy.Id);
                    Assert.IsTrue(field.gameObject.activeSelf, levy.Id);
                    var emblem = (RectTransform)card.transform.Find("Face/TaxEmblem");
                    Assert.IsTrue(emblem.gameObject.activeSelf, levy.Id);
                    Assert.AreEqual(Vector2.zero, emblem.anchoredPosition - new Vector2(0f, -CardView.ArtHeight / 2f) * (zoomed ? 2f : 1f));
                    Assert.AreEqual(72f * (zoomed ? 2f : 1f), emblem.rect.width);
                }
                card.Show(Andromeda, library.Find(Andromeda.Id));
                Assert.IsFalse(card.transform.Find("Face/TaxField").gameObject.activeSelf, "a reused view clears the field");
                Assert.IsFalse(card.transform.Find("Face/TaxEmblem").gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void ArtMesh_FadesFromFullAtTheTopToNothingAtTheBottom()
        {
            var mesh = CardArtMesh.Build(CardArtPart.Full);

            for (var i = 0; i < mesh.Points.Count; i++)
            {
                if (mesh.Points[i].y <= 0.0001f) Assert.AreEqual(1f, mesh.Alphas[i], 0.0001f);
                if (mesh.Points[i].y >= 0.9999f) Assert.AreEqual(0f, mesh.Alphas[i], 0.0001f);
                Assert.That(mesh.Points[i].x, Is.InRange(0f, 1f));
                Assert.That(mesh.Points[i].y, Is.InRange(0f, 1f));
            }
            Assert.AreEqual(1f, Area(mesh), 0.0001f);
        }

        [Test]
        public void ArtMesh_NeverGetsBrighterTowardsTheBottom()
        {
            Assert.AreEqual(1f, CardArtMesh.FadeAlpha(0f));
            Assert.AreEqual(0f, CardArtMesh.FadeAlpha(1f));
            var previous = 1f;
            for (var t = 0f; t <= 1f; t += 0.05f)
            {
                var alpha = CardArtMesh.FadeAlpha(t);
                Assert.LessOrEqual(alpha, previous + 1e-5f);
                previous = alpha;
            }
        }

        [Test]
        public void SplitHalves_CoverTheCardBetweenThem_WithoutOverlapping()
        {
            var left = CardArtMesh.Build(CardArtPart.SplitLeft);
            var right = CardArtMesh.Build(CardArtPart.SplitRight);

            Assert.AreEqual(1f, Area(left) + Area(right), 0.001f);
            Assert.Greater(Area(left), 0.3f);
            Assert.Greater(Area(right), 0.3f);
            foreach (var p in left.Points) Assert.LessOrEqual(p.x, CardArtMesh.SplitX(p.y) + 1e-4f);
            foreach (var p in right.Points) Assert.GreaterOrEqual(p.x, CardArtMesh.SplitX(p.y) - 1e-4f);
        }

        [Test]
        public void SplitLine_RunsDiagonally()
        {
            Assert.AreNotEqual(CardArtMesh.SplitX(0f), CardArtMesh.SplitX(1f));
            Assert.AreEqual(0.5f, CardArtMesh.SplitX(0.5f), 1e-4f);
        }

        [Test]
        public void BlendedRight_IsClearAtTheLeft_AndShowsFullyAtTheRight()
        {
            var mesh = CardArtMesh.Build(CardArtPart.BlendedRight);

            for (var i = 0; i < mesh.Points.Count; i++)
            {
                var p = mesh.Points[i];
                if (p.y > 0.0001f) continue;
                if (p.x <= 0.0001f) Assert.AreEqual(0f, mesh.Alphas[i], 0.0001f);
                if (p.x >= 0.9999f) Assert.AreEqual(1f, mesh.Alphas[i], 0.0001f);
            }
        }

        [Test]
        public void CoverUv_CanSkipTheTopOfTheImage_SoTheSubjectRisesAndNothingStretches()
        {
            var rect = CardArtMesh.CoverUv(1.25f, 0.9f, 0.2f);
            Assert.AreEqual(0.8f, rect.height, 1e-4f, "the height left after the crop");
            Assert.AreEqual(0.8f, rect.yMax, 1e-4f, "starts 20% down");
            Assert.AreEqual(0.9f / (1.25f / 0.8f), rect.width, 1e-4f);

            var wide = CardArtMesh.CoverUv(1.25f, 5f, 0.2f);
            Assert.AreEqual(1f, wide.width, 1e-4f);
            Assert.AreEqual(0.8f, wide.yMax, 1e-4f);
            Assert.AreEqual(1.25f / 5f, wide.height, 1e-4f);
        }

        [Test]
        public void CoverUv_CropsTheLongSide_SoTheImageIsNeverStretched()
        {
            var narrow = CardArtMesh.CoverUv(1.25f, 0.625f);
            Assert.AreEqual(0.5f, narrow.width, 1e-4f);
            Assert.AreEqual(1f, narrow.height, 1e-4f);
            Assert.AreEqual(0.25f, narrow.x, 1e-4f);

            var wide = CardArtMesh.CoverUv(1.25f, 2.5f);
            Assert.AreEqual(1f, wide.width, 1e-4f);
            Assert.AreEqual(0.5f, wide.height, 1e-4f);
            Assert.AreEqual(1f, wide.yMax, 1e-4f, "the top of the image is kept");
        }

        [Test]
        public void CardsWithoutIllustration_FallBackToTodaysIcon()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                foreach (var zoomed in new[] { false, true })
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                    var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);
                    var card = Object.Instantiate(prefab, canvas.transform);
                    foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind != CardKind.Money))
                    {
                        var visual = library.Find(definition.Id);
                        if (visual != null && visual.Illustration != null) continue;
                        card.Show(definition, visual);
                        Assert.IsFalse(card.transform.Find("Face/ArtFirst").gameObject.activeSelf, definition.Id);
                        Assert.IsFalse(card.transform.Find("Face/ArtSecond").gameObject.activeSelf, definition.Id);
                        var expectsIcon = definition.Kind != CardKind.RegionalTaxLevy && visual != null && visual.Icon != null;
                        var icon = card.transform.Find("Face/Icon").gameObject.activeSelf;
                        Assert.AreEqual(expectsIcon, icon, definition.Id);
                    }
                }
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void Illustrations_ReplaceTheIcon_ButRegionalTaxLeviesIgnorePlanetArt()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var visuals = new CardVisual[2];
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                for (var i = 0; i < visuals.Length; i++) visuals[i] = ScriptableObject.CreateInstance<CardVisual>();

                visuals[0].EditArt(sprite, null);
                card.Show(Bounty, visuals[0]);
                Assert.IsTrue(card.transform.Find("Face/ArtFirst").gameObject.activeSelf);
                Assert.IsFalse(card.transform.Find("Face/ArtSecond").gameObject.activeSelf);
                Assert.IsFalse(card.transform.Find("Face/Icon").gameObject.activeSelf, "art replaces the icon");

                visuals[1].EditLook(CardVisualDefaults.For(Regional).Colours, sprite);
                visuals[1].EditArt(sprite, sprite);
                card.Show(Regional, visuals[1]);
                Assert.IsFalse(card.transform.Find("Face/ArtFirst").gameObject.activeSelf);
                Assert.IsFalse(card.transform.Find("Face/ArtSecond").gameObject.activeSelf);
                Assert.IsTrue(card.transform.Find("Face/TaxEmblem").gameObject.activeSelf);

                card.Show(Money5, visuals[1]);
                Assert.IsFalse(card.transform.Find("Face/ArtFirst").gameObject.activeSelf, "Crystal chips have no illustration");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                foreach (var visual in visuals) Object.DestroyImmediate(visual);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CrystalChip_ShowsOnlyNumbers_InTheValueColour(bool zoomed)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Money))
                {
                    card.Show(definition, null);
                    var texts = card.GetComponentsInChildren<TMP_Text>(false);
                    Assert.AreEqual(1, texts.Length, "only the centre chip value");
                    foreach (var text in texts)
                    {
                        text.ForceMeshUpdate(true, true);
                        var characters = text.textInfo.characterInfo.Take(text.textInfo.characterCount).ToArray();
                        Assert.AreEqual(definition.CashValue.ToString(), string.Concat(characters
                            .Where(character => character.elementType == TMP_TextElementType.Character).Select(character => character.character)));
                        Assert.AreEqual(0, characters.Count(character => character.elementType == TMP_TextElementType.Sprite),
                            "the chip has its own Cut Gem emblem");
                        Assert.AreEqual(Color.white, text.color, definition.Id);
                    }
                    Assert.IsTrue(card.transform.Find("Face/ChipFrame").gameObject.activeSelf);
                    Assert.IsTrue(card.transform.Find("Face/Chip").gameObject.activeSelf);
                }

                card.Show(Andromeda, null);
                Assert.IsFalse(card.transform.Find("Face/ChipFrame").gameObject.activeSelf);
                Assert.IsFalse(card.transform.Find("Face/Chip").gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        // A hairline drawn as hard-edged quads turns into stairs when the card is tilted (the hand's fan, a drag, the zoom), and the
        // game is drawn without multisampling. So the line is a tent: clear at its outer edges, solid along its middle.
        [Test]
        public void ChipFrameMesh_DrawsASoftThinFrameLineInsideTheEdge()
        {
            var mesh = ChipFrameMesh.Build(200f, 280f);

            Assert.AreEqual(16, mesh.Triangles.Count / 3, "a ring of two strips: four sides of two triangles each");
            Assert.AreEqual(0, mesh.Triangles.Count % 3);
            Assert.AreEqual(mesh.Points.Count, mesh.Alphas.Count);
            Assert.IsTrue(mesh.Points.All(p => p.x >= ChipFrameMesh.Inset - ChipFrameMesh.Soft - 0.001f && p.x <= 200f - ChipFrameMesh.Inset + ChipFrameMesh.Soft + 0.001f
                && p.y >= ChipFrameMesh.Inset - ChipFrameMesh.Soft - 0.001f && p.y <= 280f - ChipFrameMesh.Inset + ChipFrameMesh.Soft + 0.001f));
            Assert.IsTrue(mesh.Alphas.Any(a => a == 0f), "clear at the outer and inner edge");
            Assert.IsTrue(mesh.Alphas.Any(a => a == 1f), "solid along the middle");
            Assert.IsTrue(mesh.Alphas.All(a => a == 0f || a == 1f));
        }

        [Test]
        public void ChipFrameMesh_CanDrawAThickerLineFlushWithTheRect_ForTheFullColourCardsInnerFrame()
        {
            var mesh = ChipFrameMesh.Build(100f, 150f, 1f, 0f, 2.5f);
            Assert.AreEqual(16, mesh.Triangles.Count / 3);
            Assert.That(mesh.Points.Min(p => p.x), Is.EqualTo(0f).Within(0.001f), "the soft edge ends at the rect");
            Assert.That(mesh.Points.Where((p, i) => mesh.Alphas[i] == 1f).Min(p => p.x), Is.EqualTo(ChipFrameMesh.Soft + 2.5f / 2f).Within(0.001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheFullColourCardsInnerFrame_IsOneSoftLine_NotFourHardRectangles(bool zoomed)
        {
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath), canvasObject.transform);
            try
            {
                var inner = card.transform.Find("Face/InnerFrame");
                Assert.IsNotNull(inner);
                inner.gameObject.SetActive(true);
                Assert.AreEqual(0, inner.childCount, "no hard-edged rectangles");
                var line = inner.GetComponent<ChipFrame>();
                Assert.IsNotNull(line, "one soft line");
                Assert.IsFalse(line.raycastTarget);
                line.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);
                var colours = line.canvasRenderer.GetMesh().colors32;
                Assert.IsTrue(colours.Any(c => c.a == 0) && colours.Any(c => c.a == 255), "soft: clear edges, solid middle");
            }
            finally { Object.DestroyImmediate(canvasObject); }
        }

        [Test]
        public void IllustrationFiles_AreNamedAfterTheCardsTheyBelongTo()
        {
            var root = "Assets/_Project/Art/Cards/Illustrations";
            CollectionAssert.AreEqual(new[] { root + "/Systems/planet.orion.png" }, CardArtFiles.For(Orion));
            CollectionAssert.AreEqual(new[] { root + "/Systems/planet.phoenix.png", root + "/Systems/planet.orion.png" }, CardArtFiles.For(PhoenixOrion));
            CollectionAssert.IsEmpty(CardArtFiles.For(Regional));
            CollectionAssert.AreEqual(new[] { root + "/Special/rogue.planet.png" }, CardArtFiles.For(Rogue));
            CollectionAssert.AreEqual(new[] { root + "/Special/tax.universal.png" }, CardArtFiles.For(Universal));
            CollectionAssert.AreEqual(new[] { root + "/Actions/action.warp-jump.png" }, CardArtFiles.For(WarpJump));
            CollectionAssert.IsEmpty(CardArtFiles.For(Money5));
        }

        [Test]
        public void IllustrationShader_ExistsAndIsSupported()
        {
            var shader = Shader.Find("StarCartel/UI/Card Illustration");
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
        }

        /// <summary>Total area of the mesh's triangles, in the unit square.</summary>
        private static float Area(CardArtMesh mesh)
        {
            var area = 0f;
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var a = mesh.Points[mesh.Triangles[i]];
                var b = mesh.Points[mesh.Triangles[i + 1]];
                var c = mesh.Points[mesh.Triangles[i + 2]];
                area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / 2f;
            }
            return area;
        }
    }
}
