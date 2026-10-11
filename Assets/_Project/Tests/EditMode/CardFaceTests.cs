using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using StarCartel.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardFace"/>: how each card family is laid out and coloured, from its default colours.</summary>
    public class CardFaceTests
    {
        [Test]
        public void StoredCardRulesRenderCutGemsAndKeepTheirEditedWords()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var visual = ScriptableObject.CreateInstance<CardVisual>();
            try
            {
                visual.Initialise(Bounty.Id);
                visual.Edit("Wanted", "Someone pays 5 Cr.", "Choose anyone. They pay 5 Cr.");
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.ZoomedCardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                card.Show(Bounty, visual);
                Assert.AreEqual("Choose anyone. They pay 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.",
                    card.transform.Find("Face/Body/Rule").GetComponent<TMP_Text>().text);
                Assert.AreEqual("Choose anyone. They pay 5 Cr.", visual.FullRuleText);
            }
            finally { Object.DestroyImmediate(canvas); Object.DestroyImmediate(visual); }
        }

        private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);

        private static CardFace Face(CardDefinition definition, CardPlacement placement = default) =>
            CardFace.For(definition, CardVisualDefaults.For(definition).Colours, placement);

        private static string[] Hexes(IEnumerable<Color> colours) => colours.Select(Hex).ToArray();

        private static readonly CardDefinition[] Attacks = { SpySatellite, PlanetSwap, Bounty, GalacticGala, DoubleTax };
        private static readonly CardDefinition[] Utilities = { WarpJump, SpaceStation, OrbitalColony };

        [Test]
        public void Planet_ShowsItsStarSystemAsATopBand_AndItsTaxTable()
        {
            var face = Face(Andromeda);

            Assert.AreEqual(CardLayout.Planet, face.Layout);
            CollectionAssert.AreEqual(new[] { "#2ECC71" }, Hexes(face.TopBand));
            CollectionAssert.IsEmpty(face.Ribbon);
            CollectionAssert.AreEqual(new[] { StarSystemId.Andromeda }, face.TaxTables);
            Assert.AreEqual(CardIcon.None, face.Icon);
        }

        [Test]
        public void EveryPlanetCard_ShowsTheTaxTablesOfItsStarSystems()
        {
            foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Planet || d.Kind == CardKind.DualPlanet))
                CollectionAssert.AreEqual(definition.Systems, Face(definition).TaxTables, definition.Id);
        }

        [Test]
        public void DualPlanet_ShowsBothStarSystemsAsATopBand_AndBothTaxTables()
        {
            var face = Face(PhoenixOrion);

            Assert.AreEqual(CardLayout.Planet, face.Layout);
            CollectionAssert.AreEqual(new[] { "#B5E61D", "#F1F4FA" }, Hexes(face.TopBand));
            CollectionAssert.IsEmpty(face.Ribbon);
            CollectionAssert.AreEqual(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, face.TaxTables);
        }

        [TestCase(StarSystemId.Phoenix, "#B5E61D")]
        [TestCase(StarSystemId.Orion, "#F1F4FA")]
        public void PlacedDualPlanet_ShowsItsCurrentStarSystemFrame_AndKeepsBothBands(StarSystemId system, string colour)
        {
            var card = new Card(1, PhoenixOrion);
            var face = Face(PhoenixOrion, CardPlacement.In(new PlanetGroup(system, new[] { card }), card));

            Assert.AreEqual(colour, Hex(face.FrameColour));
            CollectionAssert.AreEqual(new[] { "#B5E61D", "#F1F4FA" }, Hexes(face.TopBand));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DualPlanetView_UpdatesItsFrameWhenMoved_AndRestoresNeutralWhenUnplaced(bool zoomed)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                var neutral = Face(PhoenixOrion).FrameColour;
                card.Show(PhoenixOrion, null);
                Assert.AreEqual(neutral, card.GetComponent<Image>().color);

                card.Show(PhoenixOrion, null, CardPlacement.WildcardIn(StarSystemId.Phoenix));
                Assert.AreEqual("#B5E61D", Hex(card.GetComponent<Image>().color));
                card.Show(PhoenixOrion, null, CardPlacement.WildcardIn(StarSystemId.Orion));
                Assert.AreEqual("#F1F4FA", Hex(card.GetComponent<Image>().color));

                card.Show(PhoenixOrion, null);
                Assert.AreEqual(neutral, card.GetComponent<Image>().color, "Hand, hand zoom and discard use no placement.");
                CollectionAssert.AreEqual(new[] { "#B5E61D", "#F1F4FA" },
                    card.transform.Find("Face/NamePlate").GetComponentsInChildren<Image>().Select(i => Hex(i.color)));
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void RegionalTaxLevy_ShowsItsStarSystemsAsARibbonAtTheBottom_WithTheLevyIcon()
        {
            var face = Face(Regional);

            Assert.AreEqual(CardLayout.TaxLevy, face.Layout);
            CollectionAssert.IsEmpty(face.TopBand);
            CollectionAssert.AreEqual(new[] { "#4361EE", "#2ECC71" }, Hexes(face.Ribbon));
            Assert.AreEqual(CardIcon.TaxLevy, face.Icon);
            CollectionAssert.IsEmpty(face.TaxTables);
        }

        [Test]
        public void UniversalTaxLevy_ShowsEveryStarSystemAsARibbon_WithTheLevyIcon()
        {
            var face = Face(Universal);

            Assert.AreEqual(CardLayout.TaxLevy, face.Layout);
            CollectionAssert.IsEmpty(face.TopBand);
            CollectionAssert.AreEqual(Hexes(StarSystems.All.Select(s => CardPalette.SystemColour(s.Id))), Hexes(face.Ribbon));
            Assert.AreEqual(CardIcon.TaxLevy, face.Icon);
        }

        [Test]
        public void DualPlanetAndTaxLevyForTheSameSystems_DifferInLayoutHeaderAndIcon()
        {
            var dual = CardFace.For(PhoenixOrion, CardVisualDefaults.For(PhoenixOrion).Colours);
            var levy = CardFace.For(new CardDefinition("tax.regional.phoenix-orion", CardKind.RegionalTaxLevy, 1,
                new[] { StarSystemId.Phoenix, StarSystemId.Orion }), CardVisualDefaults.For(Regional).Colours);

            Assert.AreNotEqual(dual.Layout, levy.Layout);
            Assert.AreNotEqual(dual.TopBand.Count, levy.TopBand.Count);
            Assert.AreNotEqual(dual.Ribbon.Count, levy.Ribbon.Count);
            Assert.AreNotEqual(dual.Icon, levy.Icon);
        }

        [Test]
        public void EveryActionCard_HasItsOwnIcon()
        {
            var actions = CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Action).ToList();
            var icons = actions.Select(d => Face(d).Icon).ToList();

            CollectionAssert.DoesNotContain(icons, CardIcon.None);
            CollectionAssert.DoesNotContain(icons, CardIcon.TaxLevy);
            CollectionAssert.AllItemsAreUnique(icons);
            Assert.AreEqual(10, icons.Count);
        }

        [Test]
        public void AttackActions_AreDarkWithARedTopBand_AndARedIcon()
        {
            foreach (var definition in Attacks)
            {
                var face = Face(definition);
                Assert.AreEqual(CardLayout.Action, face.Layout, definition.Id);
                Assert.AreEqual(Hex(CardPalette.Background), Hex(face.FaceColour), definition.Id);
                CollectionAssert.AreEqual(new[] { Hex(CardPalette.Attack) }, Hexes(face.TopBand), definition.Id);
                Assert.AreEqual(Hex(CardPalette.Attack), Hex(face.IconColour), definition.Id);
            }
        }

        [Test]
        public void UtilityActions_AreDarkWithAGreyTopBand_AndAGreyIcon()
        {
            foreach (var definition in Utilities)
            {
                var face = Face(definition);
                Assert.AreEqual(CardLayout.Action, face.Layout, definition.Id);
                CollectionAssert.AreEqual(new[] { Hex(CardPalette.Utility) }, Hexes(face.TopBand), definition.Id);
                Assert.AreEqual(Hex(CardPalette.Utility), Hex(face.IconColour), definition.Id);
            }
        }

        [Test]
        public void SystemInvasion_IsAFullRedCard_WithALargeEmblemAndAnInnerFrame()
        {
            var face = Face(SystemInvasion);

            Assert.AreEqual(CardLayout.FullColourAction, face.Layout);
            Assert.AreEqual(Hex(CardPalette.Attack), Hex(face.FaceColour));
            Assert.IsTrue(face.LargeIcon);
            Assert.IsTrue(face.InnerFrame);
            CollectionAssert.IsEmpty(face.TopBand);
            Assert.AreEqual(Hex(CardPalette.Background), Hex(face.TextColour));
        }

        [Test]
        public void RaiseShields_IsAFullTealCard_WithALargeEmblemAndAnInnerFrame()
        {
            var face = Face(RaiseShields);

            Assert.AreEqual(CardLayout.FullColourAction, face.Layout);
            Assert.AreEqual(Hex(CardPalette.Shield), Hex(face.FaceColour));
            Assert.IsTrue(face.LargeIcon);
            Assert.IsTrue(face.InnerFrame);
        }

        [Test]
        public void OnlyTheFullColourCards_HaveALargeEmblemOrAnInnerFrame()
        {
            var fullColour = new[] { SystemInvasion.Id, RaiseShields.Id };
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                var face = Face(definition);
                var full = fullColour.Contains(definition.Id);
                Assert.AreEqual(full, face.LargeIcon, definition.Id);
                Assert.AreEqual(full, face.InnerFrame, definition.Id);
            }
        }

        [Test]
        public void Crystals_ShowAGoldTopBand()
        {
            var face = Face(Money5);

            Assert.AreEqual(CardLayout.Money, face.Layout);
            CollectionAssert.AreEqual(new[] { "#F2C14E" }, Hexes(face.TopBand));
        }

        [TestCase(false, 1f)]
        [TestCase(false, 0.5f)]
        [TestCase(false, 0.3f)]
        [TestCase(true, 1f)]
        public void MoneyCards_ShowTheirValueOnACrystalChipWithTheCutGem_AndRestoreOtherCardLayouts(bool zoomed, float scale)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                card.transform.localScale = Vector3.one * scale;
                foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Money))
                {
                    card.Show(definition, library.Find(definition.Id));
                    var emblem = card.transform.Find("Face/Medallion/CrystalEmblem");
                    Assert.IsNotNull(emblem, "The Cut Gem sits in the medallion in both generated prefabs");
                    Assert.IsTrue(emblem.gameObject.activeSelf);
                    var image = emblem.GetComponent<Image>();
                    Assert.AreEqual("CutGem", image.sprite.name, "the brilliant-cut Cut Gem");
                    var colour = CardPalette.ValueColour(definition.CashValue);
                    Assert.AreEqual(Color.Lerp(colour, Color.white, 0.4f), image.color);
                    var value = card.transform.Find("Face/Medallion/Value").GetComponent<TMP_Text>();
                    Assert.AreEqual(definition.CashValue.ToString(), value.text, "the Cut Gem is the emblem under the value, not a second one in the text");
                    var cornerTexts = card.GetComponentsInChildren<TMP_Text>().Where(text => text.name.StartsWith("Corner")).ToArray();
                    Assert.AreEqual(2, cornerTexts.Length, "top-left and bottom-right");
                    foreach (var corner in cornerTexts)
                    {
                        Assert.AreEqual(0f, corner.transform.localEulerAngles.z, "upright, not turned over");
                        Assert.AreEqual(Crystals.Format(definition.CashValue), corner.text);
                        corner.ForceMeshUpdate(true, true);
                        Assert.AreEqual(TMP_TextElementType.Sprite, corner.textInfo.characterInfo[corner.textInfo.characterCount - 1].elementType);
                    }
                    Assert.AreEqual(Color.white, value.color, "the value is white");
                    var chip = card.transform.Find("Face/Medallion");
                    Assert.AreEqual(colour, chip.Find("Ring").GetComponent<Image>().color, "the ring is the value colour");
                    Assert.AreEqual(CardPalette.Text, chip.Find("Notches").GetComponent<Image>().color, "with light segments");
                    Assert.AreEqual(Color.Lerp(colour, CardPalette.Background, 0.35f), chip.Find("Disc").GetComponent<Image>().color, "the disc is the darkened value colour");
                    Assert.AreEqual(Color.Lerp(colour, Color.white, 0.4f), chip.Find("Rim").GetComponent<Image>().color, "with a light inner rim");
                    Assert.Less(chip.Find("Glow").GetComponent<Image>().color.a, 0.5f, "at most a subtle glow");
                    Assert.AreEqual(colour, card.transform.Find("Face/NoteSheen").GetComponent<Image>().color, "the face's sheen");
                    Assert.AreEqual(colour, card.GetComponent<Image>().color, "the border is the value colour");
                    StringAssert.StartsWith("Orbitron", value.font.name);
                    Assert.IsFalse(card.transform.Find("CashBadge").gameObject.activeSelf, "the corner values replace the badge");
                    Assert.IsFalse(card.transform.Find("Face/Name").gameObject.activeSelf);
                    Assert.IsFalse(card.transform.Find("Face/Body").gameObject.activeSelf);
                    Assert.IsFalse(card.transform.Find("Face/Category").gameObject.activeSelf);
                }

                card.Show(Andromeda, library.Find(Andromeda.Id));
                Assert.IsFalse(card.transform.Find("Face/Medallion").gameObject.activeSelf);
                Assert.IsTrue(card.transform.Find("CashBadge").gameObject.activeSelf);
                var badgeText = card.transform.Find("CashBadge/Value").GetComponent<TMP_Text>();
                var badgeColour = CardPalette.ValueColour(Andromeda.CashValue);
                Assert.AreEqual(Crystals.FormatGemFirst(Andromeda.CashValue, ColorUtility.ToHtmlStringRGB(badgeColour)), badgeText.text, "the gem, then the value");
                Assert.AreEqual(CardPalette.Text, badgeText.color, "the value is in light text");
                Assert.AreEqual(badgeColour, card.transform.Find("CashBadge/Border").GetComponent<Image>().color);
                Assert.AreEqual(0.72f, card.transform.Find("CashBadge/Fill").GetComponent<Image>().color.a, 0.001f, "dark translucent glass");
                Assert.IsTrue(card.transform.Find("Face/Name").gameObject.activeSelf);
                Assert.IsTrue(card.transform.Find("Face/Body").gameObject.activeSelf);
                Assert.IsTrue(card.transform.Find("Face/Category").gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CrystalChip_KeepsItsValuesApart_AndInsideTheFrameLine(bool zoomed)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath);
                var card = Object.Instantiate(prefab, canvas.transform);
                var money = CardVisualDefaults.DistinctDefinitions().First(d => d.Kind == CardKind.Money);
                card.Show(money, null);
                var face = (RectTransform)card.transform.Find("Face");
                var faceRect = new Rect(0f, 0f, face.rect.width, face.rect.height);
                var value = LocalRect(face, (RectTransform)card.transform.Find("Face/Medallion/Value"));
                var emblem = LocalRect(face, (RectTransform)card.transform.Find("Face/Medallion/CrystalEmblem"));
                Assert.IsFalse(value.Overlaps(emblem), "the value and the Cut Gem do not overlap");

                // The frame line lies a few table-size pixels in from the face edge; the face is 192 wide at table size.
                var pixel = faceRect.width / 192f;
                var inner = (NoteFrameMesh.Inset + NoteFrameMesh.Line) * pixel;
                var corners = card.GetComponentsInChildren<TMP_Text>().Where(t => t.name.StartsWith("Corner")).ToArray();
                Assert.AreEqual(2, corners.Length);
                foreach (var corner in corners)
                {
                    var rect = LocalRect(face, (RectTransform)corner.transform);
                    Assert.Greater(rect.xMin, inner + 2f * pixel, corner.name);
                    Assert.Less(rect.xMax, faceRect.xMax - inner - 2f * pixel, corner.name);
                    Assert.Greater(rect.yMin, inner + 2f * pixel, corner.name);
                    Assert.Less(rect.yMax, faceRect.yMax - inner - 2f * pixel, corner.name);
                }
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        /// <summary>The rectangle of <paramref name="rect"/> in <paramref name="space"/>'s coordinates, from its bottom-left corner.</summary>
        private static Rect LocalRect(RectTransform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var xs = corners.Select(c => space.InverseTransformPoint(c).x).ToArray();
            var ys = corners.Select(c => space.InverseTransformPoint(c).y).ToArray();
            var origin = space.rect.min;
            return Rect.MinMaxRect(xs.Min() - origin.x, ys.Min() - origin.y, xs.Max() - origin.x, ys.Max() - origin.y);
        }

        [Test]
        public void WildcardRoguePlanet_ShowsEveryStarSystemAsATopBand()
        {
            var face = Face(Rogue);

            Assert.AreEqual(CardLayout.RoguePlanet, face.Layout);
            CollectionAssert.AreEqual(Hexes(StarSystems.All.Select(s => CardPalette.SystemColour(s.Id))), Hexes(face.TopBand));
            Assert.AreEqual("Rogue Planet", face.Label);
            Assert.IsFalse(face.HasRogueStripe);
        }

        [TestCase(StarSystemId.Orion)]
        [TestCase(StarSystemId.Andromeda)]
        [TestCase(StarSystemId.Cassiopeia)]
        [TestCase(StarSystemId.Centaurus)]
        [TestCase(StarSystemId.Pegasus)]
        [TestCase(StarSystemId.Aquila)]
        [TestCase(StarSystemId.Cygnus)]
        [TestCase(StarSystemId.Draco)]
        [TestCase(StarSystemId.Lyra)]
        [TestCase(StarSystemId.Phoenix)]
        public void RoguePlanetInAPlanetGroup_ShowsItsStarSystemBand(StarSystemId system)
        {
            var rogue = new Card(1, Rogue);
            var planet = new Card(2, new CardDefinition("planet", CardKind.Planet, 1, new[] { system }));
            var group = new PlanetGroup(system, new[] { planet, rogue });

            var face = Face(Rogue, CardPlacement.In(group, rogue));

            CollectionAssert.AreEqual(new[] { CardPalette.SystemColour(system) }, face.TopBand);
            Assert.IsTrue(face.HasRogueStripe);
            Assert.AreEqual("Rogue Planet", face.Label);
        }

        [Test]
        public void UnassignedRoguePlanet_LooksDifferentFromAWildcardOne()
        {
            var wildcard = Face(Rogue);
            var unassigned = Face(Rogue, CardPlacement.Unassigned);

            Assert.AreEqual("Unassigned", unassigned.Label);
            Assert.IsFalse(unassigned.HasRogueStripe);
            Assert.AreNotEqual(Hex(wildcard.FrameColour), Hex(unassigned.FrameColour));
            Assert.IsTrue(unassigned.TopBand.All(c => c.a < 1f), "its bands are faded");
        }

        [Test]
        public void CapturedRoguePlanet_ShowsOnlyItsStarSystem_AndSaysItWasCaptured()
        {
            var wildcard = Face(Rogue);
            var rogue = new Card(1, Rogue);
            var group = new PlanetGroup(StarSystemId.Cygnus, new[] { rogue }, capturedRoguePlanets: new[] { rogue });
            var captured = Face(Rogue, CardPlacement.In(group, rogue));

            CollectionAssert.AreEqual(new[] { "#4CC9F0" }, Hexes(captured.TopBand));
            Assert.AreEqual("#4CC9F0", Hex(captured.FrameColour));
            Assert.AreEqual("Captured", captured.Label);
            Assert.IsFalse(captured.HasRogueStripe);
            Assert.AreNotEqual(wildcard.Label, captured.Label);
        }

        [Test]
        public void APlacementOnlyChangesARoguePlanet()
        {
            var planet = Face(Orion);
            var unassigned = Face(Orion, CardPlacement.Unassigned);

            Assert.AreEqual(planet.Label, unassigned.Label);
            Assert.AreEqual(Hex(planet.FrameColour), Hex(unassigned.FrameColour));
            Assert.IsFalse(Face(Orion, CardPlacement.WildcardIn(StarSystemId.Orion)).HasRogueStripe);
        }

        [TestCase(false, 1f)]
        [TestCase(false, 0.5f)]
        [TestCase(true, 1f)]
        public void PlacedRoguePlanet_DrawsHalfSystemHalfRainbow_AndClearsTheStripeWhenItsStateChanges(bool zoomed, float scale)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var path = zoomed ? CardPrefabBuilder.ZoomedCardPath : CardPrefabBuilder.CardPath;
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>(path);
                Assert.IsNotNull(prefab);
                var card = Object.Instantiate(prefab, canvas.transform);
                card.transform.localScale = Vector3.one * scale;
                card.Show(Rogue, null, CardPlacement.WildcardIn(StarSystemId.Cygnus));
                var bands = (RectTransform)card.transform.Find("Face/NamePlate");
                LayoutRebuilder.ForceRebuildLayoutImmediate(bands);
                var solid = bands.GetComponentInChildren<Image>();
                var rainbow = bands.GetComponentInChildren<RainbowBand>();
                Assert.IsNotNull(rainbow);
                Assert.AreEqual("#4CC9F0", Hex(solid.color));
                Assert.That(solid.rectTransform.rect.width, Is.EqualTo(bands.rect.width / 2f).Within(0.01f));
                Assert.That(rainbow.rectTransform.rect.width, Is.EqualTo(bands.rect.width / 2f).Within(0.01f));
                Assert.IsFalse(rainbow.raycastTarget);

                rainbow.Rebuild(CanvasUpdate.PreRender);
                var mesh = rainbow.canvasRenderer.GetMesh();
                CollectionAssert.AreEqual(new[]
                {
                    "#FF4D4D", "#FFB547", "#FFE14D", "#5FD36A", "#4CC9F0", "#8C7BFF", "#E257C8",
                }, mesh.colors32.Select(c => Hex(c)).Distinct());
                Assert.That(mesh.bounds.size.x, Is.EqualTo(rainbow.rectTransform.rect.width).Within(0.01f));

                foreach (var placement in new[] { CardPlacement.Unassigned, CardPlacement.CapturedIn(StarSystemId.Cygnus) })
                {
                    card.Show(Rogue, null, placement);
                    Assert.IsEmpty(bands.GetComponentsInChildren<RainbowBand>());
                }
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void EditedColours_AreTheOnesShown()
        {
            var colours = new CardColours(CardPalette.Hex("#123456"), new[] { CardPalette.Hex("#654321") }, new Color[0]);

            var face = CardFace.For(Bounty, colours);

            Assert.AreEqual("#123456", Hex(face.FrameColour));
            Assert.AreEqual("#123456", Hex(face.IconColour));
            CollectionAssert.AreEqual(new[] { "#654321" }, Hexes(face.TopBand));
        }
    }
}
