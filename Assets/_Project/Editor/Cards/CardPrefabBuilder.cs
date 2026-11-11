using StarCartel.GameCore;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the procedural card prefabs (uGUI + TextMeshPro, ADR-0002): Star Cartel â†’ Cards â†’ Build Card Prefabs.
    /// Re-running overwrites both prefabs, so change the layout here rather than in the prefab.
    /// </summary>
    public static class CardPrefabBuilder
    {
        public const string PrefabFolder = "Assets/_Project/Prefabs/Cards";
        public const string CardPath = PrefabFolder + "/Card.prefab";
        public const string ZoomedCardPath = PrefabFolder + "/CardZoomed.prefab";

        public const string IllustrationShaderName = "StarCartel/UI/Card Illustration";
        public const string MaterialFolder = "Assets/_Project/Materials";
        public const string IllustrationMaterialPath = MaterialFolder + "/CardIllustration.mat";

        private const string FontsFolder = "Assets/_Project/Art/Fonts";
        private static readonly Vector2 CardSize = new Vector2(200f, 280f);

        /// <summary>How wide the card's frame is and how round its corners are at table size (the face sprite's corner is 5 units).</summary>
        private const float FrameThickness = 4f;
        private const float CornerRadius = 5f;

        [MenuItem("Star Cartel/Cards/Build Card Prefabs", priority = 1)]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Cards");
            Build(CardPath, 1f, false);
            Build(ZoomedCardPath, 2f, true);
            Debug.Log($"[Star Cartel] Card prefabs built in {PrefabFolder}");
        }

        public static TMP_FontAsset Font(string name) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontsFolder}/{name} SDF.asset");

        private static void Build(string path, float scale, bool zoomed)
        {
            var root = new GameObject(zoomed ? "CardZoomed" : "Card", typeof(RectTransform), typeof(CardEdge), typeof(CardView));
            var rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = zoomed ? new Vector2(480f, 760f) : CardSize * scale;
            // The frame and, over the face, a rim in its colour draw the card's edges soft (CardEdgeMesh): a card tilted in the
            // hand's fan, dragged or enlarged shows no stairs, and the game is drawn without multisampling.
            var frame = root.GetComponent<CardEdge>();
            frame.Configure(CardEdge.Part.Frame, FrameThickness * scale, CornerRadius * scale);

            var face = Stretch(Child("Face", root.transform, typeof(Image)), FrameThickness * scale, FrameThickness * scale, FrameThickness * scale, FrameThickness * scale);
            var faceImage = face.GetComponent<Image>();
            Rounded(faceImage, scale);
            faceImage.color = CardPalette.Surface;
            faceImage.raycastTarget = false;
            var rimRect = Stretch(Child("Rim", root.transform, typeof(CardEdge)), 0f, 0f, 0f, 0f);
            var rim = rimRect.GetComponent<CardEdge>();
            rim.Configure(CardEdge.Part.Rim, FrameThickness * scale, (CornerRadius + FrameThickness) * scale);
            rim.raycastTarget = false;

            // The illustration bleeds from the card's top edge and fades at its bottom; Dual Planets without an illustration of
            // their own layer a second illustration over the first.
            var material = IllustrationMaterial();
            var artFirst = Illustration("ArtFirst", face, material, scale);
            var artSecond = Illustration("ArtSecond", face, material, scale);
            var taxFieldRect = Child("TaxField", face, typeof(RegionalTaxField));
            taxFieldRect.anchorMin = new Vector2(0f, 1f);
            taxFieldRect.anchorMax = Vector2.one;
            taxFieldRect.offsetMin = new Vector2(0f, -CardView.ArtHeight * scale);
            taxFieldRect.offsetMax = Vector2.zero;
            var taxField = taxFieldRect.GetComponent<RegionalTaxField>();
            taxField.raycastTarget = false;
            taxField.gameObject.SetActive(false);

            // A money card's sheen (the value colour fading diagonally into the dark face) and its thin frame line.
            var chipSheen = Stretch(Child("ChipSheen", face, typeof(Image)), 0f, 0f, 0f, 0f).GetComponent<Image>();
            chipSheen.sprite = CardDetailSprites.SheenSprite();
            chipSheen.raycastTarget = false;
            chipSheen.gameObject.SetActive(false);
            var chipFrame = Stretch(Child("ChipFrame", face, typeof(ChipFrame)), 0f, 0f, 0f, 0f).GetComponent<ChipFrame>();
            chipFrame.raycastTarget = false;
            chipFrame.gameObject.SetActive(false);

            // The full-colour cards' inner frame: four thin dark lines inside the edge.
            var innerFrame = Stretch(Child("InnerFrame", face), 7f * scale, 7f * scale, 7f * scale, 7f * scale);
            var line = 2.5f * scale;
            Edge(innerFrame, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -line), Vector2.zero);
            Edge(innerFrame, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, line));
            Edge(innerFrame, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(line, 0f));
            Edge(innerFrame, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-line, 0f), Vector2.zero);

            // The name plate: the card's colours across its full width, right under the illustration.
            var plate = Strip(TopStrip(Child("NamePlate", face, typeof(HorizontalLayoutGroup), typeof(StripEdge)), CardView.ArtHeight * scale, CardView.PlateHeight * scale, 0f));

            var name = Text("Name", face, "Orbitron-ExtraBold", 13.5f / Tokens.Type.CardScale * scale, CardPalette.Text, TextAlignmentOptions.Center);
            NameOnPlate(name, scale);
            // A Dual Planet's plate holds a second name in its right half.
            var nameSecond = Text("NameSecond", face, "Orbitron-ExtraBold", 13.5f / Tokens.Type.CardScale * scale, CardPalette.Text, TextAlignmentOptions.Center);
            NameOnPlate(nameSecond, scale);
            nameSecond.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            nameSecond.gameObject.SetActive(false);

            // The card's icon where there is no illustration: centred in the art area, its size set by the card.
            var icon = Child("Icon", face, typeof(Image)).GetComponent<Image>();
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -CardView.ArtHeight / 2f * scale);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.gameObject.SetActive(false);

            var body = Stretch(Child("Body", face, typeof(VerticalLayoutGroup)), 14f * scale, (CardView.ArtHeight + CardView.PlateHeight + CardView.BodyGap) * scale, 14f * scale, CardView.BodyBottom * scale);
            var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
            bodyLayout.childAlignment = TextAnchor.UpperCenter;
            bodyLayout.spacing = 4f * scale;
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            var rule = Text("Rule", body, "Rajdhani-Medium", 17f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            rule.enableAutoSizing = false;
            rule.fontSize = (zoomed ? 13f : 17f) * scale * Tokens.Type.CardScale;
            rule.fontSizeMin = 10f * scale * Tokens.Type.CardScale;
            rule.fontSizeMax = (zoomed ? 13f : 17f) * scale * Tokens.Type.CardScale;
            var ruleLayout = rule.gameObject.AddComponent<LayoutElement>();
            ruleLayout.minHeight = ruleLayout.preferredHeight = 20f * scale;
            ruleLayout.flexibleHeight = 1f;

            var taxTables = Child("TaxTables", body, typeof(HorizontalLayoutGroup));
            var tablesLayout = taxTables.GetComponent<HorizontalLayoutGroup>();
            tablesLayout.spacing = 14f * scale;
            tablesLayout.childControlWidth = tablesLayout.childControlHeight = true;
            tablesLayout.childForceExpandWidth = true;
            tablesLayout.childForceExpandHeight = false;

            // A Tax Levy's ribbon: a two-colour strip just above the label.
            var ribbon = Strip(Child("Ribbon", face, typeof(HorizontalLayoutGroup), typeof(StripEdge)));
            ribbon.anchorMin = new Vector2(0f, 0f);
            ribbon.anchorMax = new Vector2(1f, 0f);
            ribbon.pivot = new Vector2(0.5f, 0f);
            ribbon.offsetMin = new Vector2(10f * scale, 28f * scale);
            ribbon.offsetMax = new Vector2(-10f * scale, 36f * scale);

            var category = Text("Category", face, "Rajdhani-Bold", 12f * scale, CardPalette.TextMuted, TextAlignmentOptions.Center);
            var categoryRect = (RectTransform)category.transform;
            categoryRect.anchorMin = new Vector2(0f, 0f);
            categoryRect.anchorMax = new Vector2(1f, 0f);
            categoryRect.pivot = new Vector2(0.5f, 0f);
            categoryRect.offsetMax = new Vector2(-6f * scale, 27f * scale);
            categoryRect.offsetMin = new Vector2(6f * scale, 5f * scale);
            category.fontStyle = FontStyles.UpperCase;
            category.characterSpacing = 8f;

            // A large Tax emblem centred over the Regional Tax Levy's two-tone field.
            var taxEmblem = Child("TaxEmblem", face);
            taxEmblem.anchorMin = taxEmblem.anchorMax = new Vector2(0.5f, 1f);
            taxEmblem.sizeDelta = new Vector2(72f, 72f) * scale;
            taxEmblem.anchoredPosition = new Vector2(0f, -CardView.ArtHeight / 2f) * scale;
            var taxEmblemIcon = Stretch(Child("TaxEmblemIcon", taxEmblem, typeof(Image)), 0f, 0f, 0f, 0f).GetComponent<Image>();
            taxEmblemIcon.preserveAspect = true;
            taxEmblemIcon.raycastTarget = false;
            taxEmblem.gameObject.SetActive(false);

            // A money card's Crystal chip: a glow, a ring in the value colour with light notches, a dark disc with a light rim,
            // the value above the Cut Gem.
            var chipContainer = Child("Chip", face);
            chipContainer.anchorMin = chipContainer.anchorMax = new Vector2(0.5f, 0.5f);
            chipContainer.sizeDelta = new Vector2(ChipSize, ChipSize) * scale;
            chipContainer.anchoredPosition = Vector2.zero;
            var chipGlow = ChipLayer("Glow", chipContainer, CardDetailSprites.GlowSprite(), ChipSize * 1.3f, scale);
            var chipRing = ChipLayer("Ring", chipContainer, CardDetailSprites.ChipRingSprite(), ChipSize, scale);
            var chipNotches = ChipLayer("Notches", chipContainer, CardDetailSprites.ChipNotchesSprite(), ChipSize, scale);
            var discSize = ChipSize * CardDetailSprites.RingInner;
            var chipDisc = ChipLayer("Disc", chipContainer, CardDetailSprites.ChipDiscSprite(), discSize, scale);
            var chipRim = ChipLayer("Rim", chipContainer, CardDetailSprites.ChipRimSprite(), discSize, scale);
            var emblem = Child("CrystalEmblem", chipContainer, typeof(Image));
            emblem.anchorMin = emblem.anchorMax = new Vector2(0.5f, 0.5f);
            emblem.sizeDelta = new Vector2(26f, 26f) * scale;
            emblem.anchoredPosition = new Vector2(0f, -30f) * scale;
            var emblemImage = emblem.GetComponent<Image>();
            emblemImage.sprite = CardDetailSprites.CutGemSprite();
            emblemImage.preserveAspect = true;
            emblemImage.raycastTarget = false;
            var crystalValue = Text("Value", chipContainer, "Orbitron-Black", 38f * scale, Color.white, TextAlignmentOptions.Center);
            var crystalValueRect = (RectTransform)crystalValue.transform;
            crystalValueRect.anchorMin = crystalValueRect.anchorMax = new Vector2(0.5f, 0.5f);
            crystalValueRect.sizeDelta = new Vector2(96f, 60f) * scale;
            crystalValueRect.anchoredPosition = new Vector2(0f, 20f) * scale;
            crystalValue.enableAutoSizing = false;
            crystalValue.fontSizeMin = 28f * scale * Tokens.Type.CardScale;
            crystalValue.fontSizeMax = 38f * scale * Tokens.Type.CardScale;
            crystalValue.textWrappingMode = TextWrappingModes.NoWrap;
            chipContainer.gameObject.SetActive(false);

            // The Cash Value badge: a glass pill over the top-left corner, as wide as its text. Its border, its glow and its gem
            // take the value colour; the Fill is the dark translucent glass.
            var badge = Child("CashBadge", root.transform);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0f, 1f);
            badge.sizeDelta = new Vector2(52f, CardView.BadgeHeight) * scale;
            badge.anchoredPosition = new Vector2(CardView.BadgeInset, -CardView.BadgeInset) * scale;
            var badgeGlow = new[] { PillLayer("GlowOuter", badge, CardDetailSprites.PillFillSprite(), 5f, scale), PillLayer("GlowInner", badge, CardDetailSprites.PillFillSprite(), 2.5f, scale) };
            var badgeFill = PillLayer("Fill", badge, CardDetailSprites.PillFillSprite(), 0f, scale);
            badgeFill.color = CardPalette.WithAlpha(CardPalette.Background, 0.72f);
            var badgeBorder = PillLayer("Border", badge, CardDetailSprites.PillRingSprite(), 0f, scale);
            var value = Text("Value", badge, "Orbitron-Black", 15f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            Stretch((RectTransform)value.transform, 9f * scale, 0f, 11f * scale, 0f);
            value.textWrappingMode = TextWrappingModes.NoWrap;

            var view = root.GetComponent<CardView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("frame").objectReferenceValue = frame;
            serialized.FindProperty("rim").objectReferenceValue = rim;
            serialized.FindProperty("face").objectReferenceValue = faceImage;
            serialized.FindProperty("innerFrame").objectReferenceValue = innerFrame.gameObject;
            serialized.FindProperty("plate").objectReferenceValue = plate;
            serialized.FindProperty("ribbon").objectReferenceValue = ribbon;
            serialized.FindProperty("body").objectReferenceValue = body;
            serialized.FindProperty("cashBadge").objectReferenceValue = badge.gameObject;
            serialized.FindProperty("cashBadgeRect").objectReferenceValue = badge;
            serialized.FindProperty("cashBadgeBorder").objectReferenceValue = badgeBorder;
            serialized.FindProperty("cashBadgeGlow").arraySize = badgeGlow.Length;
            for (var i = 0; i < badgeGlow.Length; i++) serialized.FindProperty("cashBadgeGlow").GetArrayElementAtIndex(i).objectReferenceValue = badgeGlow[i];
            serialized.FindProperty("cashValue").objectReferenceValue = value;
            serialized.FindProperty("displayName").objectReferenceValue = name;
            serialized.FindProperty("displayNameSecond").objectReferenceValue = nameSecond;
            serialized.FindProperty("icon").objectReferenceValue = icon;
            serialized.FindProperty("ruleText").objectReferenceValue = rule;
            serialized.FindProperty("categoryLabel").objectReferenceValue = category;
            serialized.FindProperty("artFirst").objectReferenceValue = artFirst;
            serialized.FindProperty("artSecond").objectReferenceValue = artSecond;
            serialized.FindProperty("taxField").objectReferenceValue = taxField;
            serialized.FindProperty("taxEmblem").objectReferenceValue = taxEmblem.gameObject;
            serialized.FindProperty("taxEmblemIcon").objectReferenceValue = taxEmblemIcon;
            serialized.FindProperty("chipFrame").objectReferenceValue = chipFrame;
            serialized.FindProperty("chipContainer").objectReferenceValue = chipContainer.gameObject;
            serialized.FindProperty("chipSheen").objectReferenceValue = chipSheen;
            serialized.FindProperty("chipGlow").objectReferenceValue = chipGlow;
            serialized.FindProperty("chipRing").objectReferenceValue = chipRing;
            serialized.FindProperty("chipNotches").objectReferenceValue = chipNotches;
            serialized.FindProperty("chipDisc").objectReferenceValue = chipDisc;
            serialized.FindProperty("chipRim").objectReferenceValue = chipRim;
            serialized.FindProperty("crystalEmblem").objectReferenceValue = emblemImage;
            serialized.FindProperty("crystalValue").objectReferenceValue = crystalValue;
            serialized.FindProperty("zoomed").boolValue = zoomed;
            serialized.FindProperty("taxTables").objectReferenceValue = taxTables;
            serialized.FindProperty("scale").floatValue = scale;
            serialized.FindProperty("taxTableFontSize").floatValue = (zoomed ? 9.5f : 13f) * scale * Tokens.Type.CardScale;
            serialized.FindProperty("dualTaxTableFontSize").floatValue = DualTaxFontSize(
                (body.rect.width - tablesLayout.spacing) / 2f, (zoomed ? 9.5f : 13f) * scale * Tokens.Type.CardScale);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Show a sample so the prefab looks like a card when opened in the editor.
            var sample = zoomed
                ? new CardDefinition("dual.cygnus-orion", CardKind.DualPlanet, 4, new[] { StarSystemId.Cygnus, StarSystemId.Orion })
                : new CardDefinition("planet.orion", CardKind.Planet, 2, new[] { StarSystemId.Orion });
            view.Show(sample, null);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        /// <summary>The chip's outer diameter at table size.</summary>
        private const float ChipSize = 150f;

        /// <summary>One layer of a Crystal chip: a centred image <paramref name="size"/> wide at table size.</summary>
        private static Image ChipLayer(string name, RectTransform parent, Sprite sprite, float size, float scale)
        {
            var rect = Child(name, parent, typeof(Image));
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size) * scale;
            rect.anchoredPosition = Vector2.zero;
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// A capsule filling the Cash Value pill, <paramref name="grow"/> table-size pixels larger all round. The sprite's 24-pixel
        /// slice border is shown as the capsule's half-height, so its ring is 1.5 table-size pixels thick.
        /// </summary>
        private static Image PillLayer(string name, RectTransform parent, Sprite sprite, float grow, float scale)
        {
            var rect = Stretch(Child(name, parent, typeof(Image)), -grow * scale, -grow * scale, -grow * scale, -grow * scale);
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 24f / ((CardView.BadgeHeight / 2f + grow) * scale);
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A name on the plate: its full width (a Dual Planet's first name only half of it), fitted to the plate's height.</summary>
        private static void NameOnPlate(TextMeshProUGUI name, float scale)
        {
            TopStrip(name.rectTransform, CardView.ArtHeight * scale, CardView.PlateHeight * scale, 6f * scale);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = false;
            name.fontSizeMin = 7f * scale * Tokens.Type.CardScale;
            name.fontSizeMax = 13.5f * scale;
            name.textWrappingMode = TextWrappingModes.Normal;
        }

        // Bake one size for every dual card, measured with the same fonts and content as CardView's rows.
        private static float DualTaxFontSize(float columnWidth, float maximum)
        {
            var measurement = new GameObject("Tax row measurement");
            var planets = Text("Planets", measurement.transform, "Rajdhani-Medium", maximum / Tokens.Type.CardScale,
                CardPalette.Text, TextAlignmentOptions.Left);
            var tax = Text("Tax", measurement.transform, "Rajdhani-Bold", maximum / Tokens.Type.CardScale,
                CardPalette.Text, TextAlignmentOptions.Right);
            planets.textWrappingMode = tax.textWrappingMode = TextWrappingModes.NoWrap;
            var widest = 0f;
            foreach (var definition in DeckFactory.CreateDeck())
            {
                if (definition.Kind != CardKind.DualPlanet) continue;
                foreach (var id in definition.Systems)
                {
                    var system = StarSystems.Get(id);
                    widest = Mathf.Max(widest, tax.GetPreferredValues(system.Name).x * 0.8f);
                    foreach (var row in CardVisualDefaults.TaxTable(system))
                        widest = Mathf.Max(widest, planets.GetPreferredValues(row.Planets).x + tax.GetPreferredValues(row.Tax).x);
                }
            }
            Object.DestroyImmediate(measurement);
            // A small inset keeps glyph rounding inside the two columns, including the Crystal sprite.
            return maximum * Mathf.Min(1f, (columnWidth - 0.5f) / widest);
        }

        /// <summary>A card's illustration layer: from the card's top edge, <see cref="CardView.ArtHeight"/> tall, the shader's material on it.</summary>
        private static CardIllustration Illustration(string name, RectTransform face, Material material, float scale)
        {
            var rect = Child(name, face, typeof(CardIllustration));
            TopStrip(rect, 0f, CardView.ArtHeight * scale, 0f);
            var art = rect.GetComponent<CardIllustration>();
            art.raycastTarget = false;
            art.material = material;
            rect.gameObject.SetActive(false);
            return art;
        }

        /// <summary>The material every card illustration shares (created once, kept in the project).</summary>
        public static Material IllustrationMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(IllustrationMaterialPath);
            if (material != null) return material;
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/_Project", "Materials");
            material = new Material(Shader.Find(IllustrationShaderName));
            AssetDatabase.CreateAsset(material, IllustrationMaterialPath);
            return material;
        }

        private static RectTransform Child(string name, Transform parent, params System.Type[] components)
        {
            var go = new GameObject(name, typeof(RectTransform));
            foreach (var component in components) go.AddComponent(component);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>A row of colour strips sharing <paramref name="strip"/>'s width equally, their top and bottom edges soft.</summary>
        private static RectTransform Strip(RectTransform strip)
        {
            var layout = strip.GetComponent<HorizontalLayoutGroup>();
            // The bands stop short of the strip's top and bottom; the StripEdge draws those edges soft (a rotated hard edge is stairs).
            layout.padding = new RectOffset(0, 0, (int)StripEdge.Inset, (int)StripEdge.Inset);
            var edge = strip.GetComponent<StripEdge>();
            edge.raycastTarget = false;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            return strip;
        }

        private static void Edge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var edge = Child(name, parent, typeof(Image));
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.offsetMin = offsetMin;
            edge.offsetMax = offsetMax;
            var image = edge.GetComponent<Image>();
            image.color = CardPalette.Background;
            image.raycastTarget = false;
        }

        private static RectTransform Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        private static RectTransform TopStrip(RectTransform rect, float top, float height, float inset)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(inset, -top - height);
            rect.offsetMax = new Vector2(-inset, -top);
            return rect;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string font, float size, Color colour, TextAlignmentOptions alignment)
        {
            var text = Child(name, parent, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.font = Font(font);
            text.fontSize = size * Tokens.Type.CardScale;
            text.color = colour;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static void Rounded(Image image, float scale)
        {
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / scale;
        }
    }
}
