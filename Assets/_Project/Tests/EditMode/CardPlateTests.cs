using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using StarCartel.EditorTools;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The name plate under a card's illustration: its colours, its split for Dual Planets and the ink of its text.</summary>
    public class CardPlateTests
    {
        private static CardFace Face(CardDefinition definition, CardPlacement placement = default) =>
            CardFace.For(definition, CardVisualDefaults.For(definition).Colours, placement);

        private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);

        [Test]
        public void Luminance_IsZeroForBlack_AndOneForWhite()
        {
            Assert.AreEqual(0f, CardPalette.Luminance(Color.black), 1e-4f);
            Assert.AreEqual(1f, CardPalette.Luminance(Color.white), 1e-4f);
            Assert.Greater(CardPalette.Luminance(CardPalette.Hex("#4CC9F0")), CardPalette.Luminance(CardPalette.Hex("#4361EE")));
        }

        [TestCase("#F1F4FA", true)] // Orion
        [TestCase("#4CC9F0", true)] // Cygnus
        [TestCase("#2ECC71", true)] // Andromeda
        [TestCase("#FFD43B", true)] // Centaurus
        [TestCase("#FFB547", true)] // Tax Levy
        [TestCase("#4361EE", false)] // Draco
        [TestCase("#A0683A", false)] // Lyra
        [TestCase("#FF3B47", false)] // Attack
        [TestCase("#6B7A99", false)] // Utility
        public void PlateInk_IsDarkOnLightColours_AndLightOnDarkOnes(string plate, bool darkInk)
        {
            var ink = CardPalette.InkFor(CardPalette.Hex(plate));

            Assert.AreEqual(Hex(darkInk ? CardPalette.Background : CardPalette.Text), Hex(ink), plate);
        }

        [Test]
        public void PlateInk_OfAFadedColour_FollowsWhatShowsOverTheCardFace()
        {
            var faded = CardPalette.WithAlpha(CardPalette.Hex("#F1F4FA"), 0.3f);

            Assert.AreEqual(CardPalette.Text, CardPalette.InkFor(faded));
        }

        [Test]
        public void Planet_HasASingleSystemColourPlate()
        {
            var face = Face(Draco);

            CollectionAssert.AreEqual(new[] { "#4361EE" }, face.PlateColours.Select(Hex));
            Assert.IsFalse(face.PlateSplit);
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Text) }, face.PlateInks.Select(Hex));
        }

        [Test]
        public void DualPlanet_HasAPlateSplitInTwo_LeftIsTheFirstSystem_EachHalfWithItsOwnInk()
        {
            var face = Face(PhoenixOrion);

            Assert.IsTrue(face.PlateSplit);
            CollectionAssert.AreEqual(new[] { "#B5E61D", "#F1F4FA" }, face.PlateColours.Select(Hex));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Background), Hex(CardPalette.Background) }, face.PlateInks.Select(Hex));

            var dark = CardFace.For(PhoenixOrion, new CardColours(CardPalette.Hex("#4361EE"),
                new[] { CardPalette.Hex("#4361EE"), CardPalette.Hex("#F1F4FA") }, null));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Text), Hex(CardPalette.Background) }, dark.PlateInks.Select(Hex));
        }

        [Test]
        public void RoguePlanet_HasARainbowPlate_WithDarkInk_UntilItIsPlaced()
        {
            var face = Face(Rogue);

            Assert.IsTrue(face.PlateRainbow);
            Assert.IsFalse(Face(Rogue, CardPlacement.Unassigned).PlateRainbow);
            Assert.IsFalse(Face(Rogue, CardPlacement.WildcardIn(StarSystemId.Draco)).PlateRainbow);
            Assert.IsFalse(Face(Rogue, CardPlacement.CapturedIn(StarSystemId.Draco)).PlateRainbow);
            Assert.IsFalse(Face(Orion).PlateRainbow);
            Assert.AreEqual(StarSystems.All.Count, face.PlateColours.Count);
            Assert.IsFalse(face.PlateSplit);
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Background) }, face.PlateInks.Select(Hex));
        }

        [Test]
        public void UnassignedRoguePlanet_HasAFadedPlate_WithLightInk()
        {
            var face = Face(Rogue, CardPlacement.Unassigned);

            Assert.AreEqual(CardPalette.Text, face.PlateInks.Single());
        }

        [Test]
        public void TaxLevies_AndActions_HaveAPlateInTheirCategoryColour()
        {
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.TaxLevy) }, Face(Regional).PlateColours.Select(Hex));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.TaxLevy) }, Face(Universal).PlateColours.Select(Hex));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Attack) }, Face(Bounty).PlateColours.Select(Hex));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Shield) }, Face(RaiseShields).PlateColours.Select(Hex));
        }

        [Test]
        public void Money_HasNoPlate()
        {
            CollectionAssert.IsEmpty(Face(Money5).PlateColours);
        }

        [Test]
        public void Money_IsACrystalChip_WithNoPlateSegmentsAndNoRainbow_AndItsLightAndDiscColoursComeFromThePalette()
        {
            var face = Face(Money5);

            Assert.IsTrue(face.CrystalChip);
            CollectionAssert.IsEmpty(face.PlateSegments);
            Assert.IsFalse(face.PlateEndsInRainbow);
            Assert.AreEqual(Color.Lerp(face.ChipColour, Color.white, 0.4f), face.ChipLight);
            Assert.AreEqual(Color.Lerp(face.ChipColour, CardPalette.Background, 0.35f), face.ChipDisc);
            Assert.AreEqual(CardPalette.ChipLight(face.ChipColour), face.ChipLight);
            Assert.AreEqual(CardPalette.ChipDisc(face.ChipColour), face.ChipDisc);
        }

        [Test]
        public void PlateSegments_AreThePlateColours_AndAWildcardRoguePlanetsPlateIsAllRainbow()
        {
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.SystemColour(StarSystemId.Orion)) }, Face(Orion).PlateSegments.Select(Hex));
            Assert.AreEqual(2, Face(PhoenixOrion).PlateSegments.Count, "a Dual Planet's plate is cut in two");
            Assert.IsFalse(Face(Orion).PlateEndsInRainbow);

            var wildcard = Face(Rogue);
            CollectionAssert.IsEmpty(wildcard.PlateSegments);
            Assert.IsTrue(wildcard.PlateEndsInRainbow, "all of it rainbow");

            var placed = Face(Rogue, CardPlacement.WildcardIn(StarSystemId.Draco));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.SystemColour(StarSystemId.Draco)) }, placed.PlateSegments.Select(Hex), "left half its system");
            Assert.IsTrue(placed.PlateEndsInRainbow, "right half rainbow");
        }

        [Test]
        public void NameInk_IsThePlatesInkPerHalf_OrTheCardsOwnInkWhenTheNameLiesOnTheFace()
        {
            var dual = Face(DracoAndromeda);
            Assert.AreEqual(dual.PlateInks[0], dual.NameInk(0, false));
            Assert.AreEqual(dual.PlateInks[1], dual.NameInk(1, false));
            var single = Face(Draco);
            Assert.AreEqual(single.PlateInks[0], single.NameInk(1, false), "a plate in one piece has one ink");
            var shields = Face(RaiseShields);
            Assert.AreEqual(shields.TextColour, shields.NameInk(0, true));
        }

        [Test]
        public void DedicatedDualIllustration_IsNamedAfterTheDualPlanet_AndOnlyDualPlanetsHaveOne()
        {
            Assert.AreEqual("Assets/_Project/Art/Cards/Illustrations/Duals/dual.phoenix-orion.png", CardArtFiles.DualFile(PhoenixOrion));
            Assert.IsNull(CardArtFiles.DualFile(Orion));
            Assert.IsNull(CardArtFiles.DualFile(Regional));
            Assert.IsNull(CardArtFiles.DualFile(Money5));
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheCardFace_StacksArtPlateBodyAndLabel_WithoutOverlap(bool zoomed)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var visual = ScriptableObject.CreateInstance<CardVisual>();
            try
            {
                visual.EditArt(sprite, sprite);
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind != CardKind.Money))
                {
                    card.Show(definition, visual);
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.transform);
                    var art = Bounds((RectTransform)card.transform.Find("Face/ArtFirst"));
                    var plate = Bounds((RectTransform)card.transform.Find("Face/NamePlate"));
                    var body = Bounds((RectTransform)card.transform.Find("Face/Body"));
                    var label = Bounds((RectTransform)card.transform.Find("Face/Category"));
                    var cardRect = Bounds((RectTransform)card.transform);

                    Assert.That(art.yMin, Is.GreaterThanOrEqualTo(plate.yMax - 0.01f), definition.Id + ": art ends where the plate starts");
                    Assert.That(art.height / cardRect.height, Is.InRange(0.2f, 0.5f), definition.Id + ": art yields room to larger rules while remaining visible");
                    Assert.That(plate.yMin, Is.GreaterThanOrEqualTo(body.yMax - 0.01f), definition.Id + ": body under the plate");
                    Assert.That(body.yMin, Is.GreaterThanOrEqualTo(label.yMax - 0.01f), definition.Id + ": label under the body");
                    foreach (var text in card.GetComponentsInChildren<TMP_Text>(false))
                    {
                        var isName = text.name.StartsWith("Name");
                        text.ForceMeshUpdate();
                        var bounds = Bounds(text.rectTransform);
                        if (isName) Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(plate.yMin - 0.01f), definition.Id + ": name inside the plate");
                        if (isName) Assert.That(bounds.yMax, Is.LessThanOrEqualTo(plate.yMax + 0.01f), definition.Id);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(visual);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void DualPlanet_PrintsOneStarSystemNameInEachHalfOfThePlate_InItsInk()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath), canvas.transform);
                card.Show(new CardDefinition("dual.draco-andromeda", CardKind.DualPlanet, 4, new[] { StarSystemId.Draco, StarSystemId.Andromeda }), null);
                var first = card.transform.Find("Face/Name").GetComponent<TMP_Text>();
                var second = card.transform.Find("Face/NameSecond").GetComponent<TMP_Text>();

                Assert.IsTrue(second.gameObject.activeSelf);
                Assert.AreEqual("Draco", first.text);
                Assert.AreEqual("Andromeda", second.text);
                Assert.AreEqual(CardPalette.Text, first.color);
                Assert.AreEqual(CardPalette.Background, second.color);
                Assert.AreEqual(0.5f, first.rectTransform.anchorMax.x);
                Assert.AreEqual(0.5f, second.rectTransform.anchorMin.x);

                card.Show(Draco, null);
                Assert.IsFalse(card.transform.Find("Face/NameSecond").gameObject.activeSelf);
                Assert.AreEqual(1f, first.rectTransform.anchorMax.x);
                Assert.AreEqual(CardPalette.Text, first.color);
                card.Show(Orion, null);
                Assert.AreEqual(CardPalette.Background, first.color, "dark ink on Orion's light plate");
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void PlateOnTop_PutsTheNameAtTheTopOfTheCard_ForCardsThatFanDownwards()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var visual = ScriptableObject.CreateInstance<CardVisual>();
            try
            {
                visual.EditArt(sprite);
                var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath), canvas.transform);
                card.Show(Orion, visual);
                var cardRect = Bounds((RectTransform)card.transform);
                var plate = (RectTransform)card.transform.Find("Face/NamePlate");
                var art = (RectTransform)card.transform.Find("Face/ArtFirst");
                var body = (RectTransform)card.transform.Find("Face/Body");
                Assert.Less(Bounds(plate).yMax, Bounds(art).yMin + 0.01f, "under the art by default");
                var bodyTop = Bounds(body).yMax;

                card.PlateOnTop = true;
                Assert.That(Bounds(plate).yMax, Is.GreaterThan(cardRect.yMax - 8f), "the plate is at the top edge");
                Assert.That(Bounds(art).yMax, Is.EqualTo(Bounds(plate).yMin).Within(0.01f), "the art lies under the plate");
                Assert.That(Bounds(art).yMin, Is.EqualTo(Bounds(plate).yMin - Bounds(art).height).Within(0.01f));
                Assert.That(Bounds(body).yMax, Is.EqualTo(bodyTop).Within(0.01f), "the body stays where it was");
                Assert.That(Bounds((RectTransform)card.transform.Find("Face/Name")).yMax, Is.EqualTo(Bounds(plate).yMax).Within(0.01f));

                card.Show(Draco, visual);
                Assert.That(Bounds(plate).yMax, Is.GreaterThan(cardRect.yMax - 8f), "it stays on top when the card shows another");
                card.PlateOnTop = false;
                Assert.Less(Bounds(plate).yMax, Bounds(art).yMin + 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(visual);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
