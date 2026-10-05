using StarCartel.GameCore;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the procedural card prefabs (uGUI + TextMeshPro, ADR-0002): Star Cartel → Cards → Build Card Prefabs.
    /// Re-running overwrites both prefabs, so change the layout here rather than in the prefab.
    /// </summary>
    public static class CardPrefabBuilder
    {
        public const string PrefabFolder = "Assets/_Project/Prefabs/Cards";
        public const string CardPath = PrefabFolder + "/Card.prefab";
        public const string ZoomedCardPath = PrefabFolder + "/CardZoomed.prefab";

        private const string FontsFolder = "Assets/_Project/Art/Fonts";
        private static readonly Vector2 CardSize = new Vector2(200f, 280f);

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
            var root = new GameObject(zoomed ? "CardZoomed" : "Card", typeof(RectTransform), typeof(Image), typeof(CardView));
            var rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = CardSize * scale;
            var frame = root.GetComponent<Image>();
            Rounded(frame, scale);

            var face = Stretch(Child("Face", root.transform, typeof(Image)), 4f * scale, 4f * scale, 4f * scale, 4f * scale);
            var faceImage = face.GetComponent<Image>();
            Rounded(faceImage, scale);
            faceImage.color = CardPalette.Surface;
            faceImage.raycastTarget = false;

            // The full-colour cards' inner frame: four thin dark lines inside the edge.
            var innerFrame = Stretch(Child("InnerFrame", face), 7f * scale, 7f * scale, 7f * scale, 7f * scale);
            var line = 2.5f * scale;
            Edge(innerFrame, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -line), Vector2.zero);
            Edge(innerFrame, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, line));
            Edge(innerFrame, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(line, 0f));
            Edge(innerFrame, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-line, 0f), Vector2.zero);

            var bands = Strip(TopStrip(Child("Bands", face, typeof(HorizontalLayoutGroup)), 10f * scale, 30f * scale, 10f * scale));

            var name = Text("Name", face, "Orbitron-ExtraBold", 18f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            TopStrip((RectTransform)name.transform, 52f * scale, 40f * scale, 12f * scale);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f * scale;
            name.fontSizeMax = 18f * scale;

            var body = Stretch(Child("Body", face, typeof(VerticalLayoutGroup)), 14f * scale, 98f * scale, 14f * scale, 34f * scale);
            var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
            bodyLayout.childAlignment = TextAnchor.UpperCenter;
            bodyLayout.spacing = 8f * scale;
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            var icon = Child("Icon", body, typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.GetComponent<LayoutElement>().preferredHeight = 64f * scale;
            icon.gameObject.SetActive(false);

            var rule = Text("Rule", body, "Rajdhani-Medium", 17f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            rule.enableAutoSizing = true;
            rule.fontSizeMin = 10f * scale;
            rule.fontSizeMax = (zoomed ? 13f : 17f) * scale;
            var ruleLayout = rule.gameObject.AddComponent<LayoutElement>();
            ruleLayout.minHeight = ruleLayout.preferredHeight = 20f * scale;
            ruleLayout.flexibleHeight = 1f;

            var taxTables = Child("TaxTables", body, typeof(HorizontalLayoutGroup));
            var tablesLayout = taxTables.GetComponent<HorizontalLayoutGroup>();
            tablesLayout.spacing = 14f * scale;
            tablesLayout.childControlWidth = tablesLayout.childControlHeight = true;
            tablesLayout.childForceExpandWidth = true;
            tablesLayout.childForceExpandHeight = false;

            // A Tax Levy's ribbon across the bottom, its levy icon on a dark disc in the middle.
            var ribbon = Strip(Child("Ribbon", face, typeof(HorizontalLayoutGroup)));
            ribbon.anchorMin = new Vector2(0f, 0f);
            ribbon.anchorMax = new Vector2(1f, 0f);
            ribbon.pivot = new Vector2(0.5f, 0f);
            ribbon.offsetMin = new Vector2(10f * scale, 36f * scale);
            ribbon.offsetMax = new Vector2(-10f * scale, 54f * scale);

            var ribbonBadge = Child("RibbonBadge", face, typeof(Image));
            ribbonBadge.anchorMin = ribbonBadge.anchorMax = new Vector2(0.5f, 0f);
            ribbonBadge.sizeDelta = new Vector2(46f, 46f) * scale;
            ribbonBadge.anchoredPosition = new Vector2(0f, 45f * scale);
            var disc = ribbonBadge.GetComponent<Image>();
            disc.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            disc.color = CardPalette.Background;
            disc.raycastTarget = false;
            var ribbonIcon = Stretch(Child("RibbonIcon", ribbonBadge, typeof(Image)), 8f * scale, 8f * scale, 8f * scale, 8f * scale).GetComponent<Image>();
            ribbonIcon.preserveAspect = true;
            ribbonIcon.raycastTarget = false;

            var category = Text("Category", face, "Rajdhani-Bold", 13f * scale, CardPalette.TextMuted, TextAlignmentOptions.Center);
            var categoryRect = (RectTransform)category.transform;
            categoryRect.anchorMin = new Vector2(0f, 0f);
            categoryRect.anchorMax = new Vector2(1f, 0f);
            categoryRect.pivot = new Vector2(0.5f, 0f);
            categoryRect.offsetMin = new Vector2(10f * scale, 8f * scale);
            categoryRect.offsetMax = new Vector2(-10f * scale, 30f * scale);
            category.fontStyle = FontStyles.UpperCase;
            category.characterSpacing = 8f;

            // Crystal cards use the M3 emblem instead of the name, rule and category layout.
            var crystalHeading = Text("CrystalHeading", face, "Orbitron-ExtraBold", 14f * scale,
                CardPalette.Background, TextAlignmentOptions.Center);
            crystalHeading.text = "CRYSTAL";
            TopStrip((RectTransform)crystalHeading.transform, 10f * scale, 30f * scale, 10f * scale);
            ((RectTransform)crystalHeading.transform).offsetMin = new Vector2(54f * scale, -40f * scale);

            var emblem = Child("CrystalEmblem", face, typeof(Image));
            emblem.anchorMin = emblem.anchorMax = new Vector2(0.5f, 0.5f);
            emblem.sizeDelta = new Vector2(168f, 168f) * scale;
            emblem.anchoredPosition = new Vector2(0f, -16f) * scale;
            var emblemImage = emblem.GetComponent<Image>();
            emblemImage.preserveAspect = true;
            emblemImage.raycastTarget = false;
            var crystalValue = Text("CrystalValue", emblem, "Orbitron-Black", 40.8f * scale,
                CardPalette.Crystal, TextAlignmentOptions.Center);
            var crystalValueRect = (RectTransform)crystalValue.transform;
            crystalValueRect.anchorMin = crystalValueRect.anchorMax = new Vector2(0.5f, 0.5f);
            // The sprite is a 140-unit square: centre the value below its y=52 girdle, around y=84.
            crystalValueRect.sizeDelta = new Vector2(67.2f, 48f) * scale;
            crystalValueRect.anchoredPosition = new Vector2(0f, -16.8f) * scale;
            crystalValue.enableAutoSizing = true;
            crystalValue.fontSizeMin = 31.2f * scale;
            crystalValue.fontSizeMax = 40.8f * scale;

            // The Cash Value badge: a crystal (a rounded square turned 45°) over the top-left corner.
            var badge = Child("CashBadge", root.transform);
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
            badge.sizeDelta = new Vector2(44f, 44f) * scale;
            badge.anchoredPosition = new Vector2(28f, -30f) * scale;
            var crystal = Stretch(Child("Crystal", badge, typeof(Image), typeof(Outline)), 5f * scale, 5f * scale, 5f * scale, 5f * scale);
            crystal.localEulerAngles = new Vector3(0f, 0f, 45f);
            var crystalImage = crystal.GetComponent<Image>();
            Rounded(crystalImage, scale * 2f);
            crystalImage.raycastTarget = false;
            var outline = crystal.GetComponent<Outline>();
            outline.effectColor = CardPalette.Background;
            outline.effectDistance = new Vector2(2f, -2f) * scale;
            var value = Text("Value", badge, "Orbitron-Black", 16f * scale, CardPalette.Background, TextAlignmentOptions.Center);
            Stretch((RectTransform)value.transform, 0f, 0f, 0f, 0f);

            var view = root.GetComponent<CardView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("frame").objectReferenceValue = frame;
            serialized.FindProperty("face").objectReferenceValue = faceImage;
            serialized.FindProperty("innerFrame").objectReferenceValue = innerFrame.gameObject;
            serialized.FindProperty("bands").objectReferenceValue = bands;
            serialized.FindProperty("ribbon").objectReferenceValue = ribbon;
            serialized.FindProperty("ribbonBadge").objectReferenceValue = ribbonBadge.gameObject;
            serialized.FindProperty("ribbonIcon").objectReferenceValue = ribbonIcon;
            serialized.FindProperty("body").objectReferenceValue = body;
            serialized.FindProperty("cashBadge").objectReferenceValue = badge.gameObject;
            serialized.FindProperty("cashBadgeFill").objectReferenceValue = crystalImage;
            serialized.FindProperty("cashValue").objectReferenceValue = value;
            serialized.FindProperty("displayName").objectReferenceValue = name;
            serialized.FindProperty("icon").objectReferenceValue = icon;
            serialized.FindProperty("ruleText").objectReferenceValue = rule;
            serialized.FindProperty("categoryLabel").objectReferenceValue = category;
            serialized.FindProperty("crystalHeading").objectReferenceValue = crystalHeading;
            serialized.FindProperty("crystalEmblem").objectReferenceValue = emblemImage;
            serialized.FindProperty("crystalValue").objectReferenceValue = crystalValue;
            serialized.FindProperty("zoomed").boolValue = zoomed;
            serialized.FindProperty("taxTables").objectReferenceValue = taxTables;
            serialized.FindProperty("scale").floatValue = scale;
            serialized.FindProperty("taxTableFontSize").floatValue = (zoomed ? 11f : 15f) * scale;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Show a sample so the prefab looks like a card when opened in the editor.
            var sample = zoomed
                ? new CardDefinition("dual.cygnus-orion", CardKind.DualPlanet, 4, new[] { StarSystemId.Cygnus, StarSystemId.Orion })
                : new CardDefinition("planet.orion", CardKind.Planet, 2, new[] { StarSystemId.Orion });
            view.Show(sample, null);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static RectTransform Child(string name, Transform parent, params System.Type[] components)
        {
            var go = new GameObject(name, typeof(RectTransform));
            foreach (var component in components) go.AddComponent(component);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>A row of colour bands sharing <paramref name="strip"/>'s width equally.</summary>
        private static RectTransform Strip(RectTransform strip)
        {
            var layout = strip.GetComponent<HorizontalLayoutGroup>();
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
            text.fontSize = size;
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
