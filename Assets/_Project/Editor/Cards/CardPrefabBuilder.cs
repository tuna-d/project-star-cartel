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

            var bands = TopStrip(Child("Bands", face, typeof(HorizontalLayoutGroup)), 10f * scale, 34f * scale, 10f * scale);
            var bandLayout = bands.GetComponent<HorizontalLayoutGroup>();
            bandLayout.childControlWidth = bandLayout.childControlHeight = true;
            bandLayout.childForceExpandWidth = bandLayout.childForceExpandHeight = true;

            var name = Text("Name", face, "Orbitron-ExtraBold", 18f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            TopStrip((RectTransform)name.transform, 52f * scale, 40f * scale, 12f * scale);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f * scale;
            name.fontSizeMax = 18f * scale;

            var body = Stretch(Child("Body", face, typeof(VerticalLayoutGroup)), 14f * scale, 98f * scale, 14f * scale, 34f * scale);
            var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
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

            RectTransform taxTables = null;
            if (zoomed)
            {
                taxTables = Child("TaxTables", body, typeof(HorizontalLayoutGroup));
                var tablesLayout = taxTables.GetComponent<HorizontalLayoutGroup>();
                tablesLayout.spacing = 16f * scale;
                tablesLayout.childControlWidth = tablesLayout.childControlHeight = true;
                tablesLayout.childForceExpandWidth = true;
                tablesLayout.childForceExpandHeight = false;
            }

            var category = Text("Category", face, "Rajdhani-Bold", 13f * scale, CardPalette.TextMuted, TextAlignmentOptions.Center);
            var categoryRect = (RectTransform)category.transform;
            categoryRect.anchorMin = new Vector2(0f, 0f);
            categoryRect.anchorMax = new Vector2(1f, 0f);
            categoryRect.pivot = new Vector2(0.5f, 0f);
            categoryRect.offsetMin = new Vector2(10f * scale, 8f * scale);
            categoryRect.offsetMax = new Vector2(-10f * scale, 30f * scale);
            category.fontStyle = FontStyles.UpperCase;
            category.characterSpacing = 8f;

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
            serialized.FindProperty("bands").objectReferenceValue = bands;
            serialized.FindProperty("cashBadge").objectReferenceValue = badge.gameObject;
            serialized.FindProperty("cashBadgeFill").objectReferenceValue = crystalImage;
            serialized.FindProperty("cashValue").objectReferenceValue = value;
            serialized.FindProperty("displayName").objectReferenceValue = name;
            serialized.FindProperty("icon").objectReferenceValue = icon;
            serialized.FindProperty("ruleText").objectReferenceValue = rule;
            serialized.FindProperty("categoryLabel").objectReferenceValue = category;
            serialized.FindProperty("zoomed").boolValue = zoomed;
            serialized.FindProperty("taxTables").objectReferenceValue = taxTables;
            serialized.FindProperty("taxTableFontSize").floatValue = 10f * scale;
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
