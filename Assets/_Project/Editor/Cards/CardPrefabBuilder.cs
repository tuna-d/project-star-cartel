using System.IO;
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

            // The illustration bleeds from the card's top edge and fades at its bottom; Dual Planets without an illustration of
            // their own and Regional Tax Levies layer a second illustration over the first.
            var material = IllustrationMaterial();
            var artFirst = Illustration("ArtFirst", face, material, scale);
            var artSecond = Illustration("ArtSecond", face, material, scale);

            // A Dark Note's patterned frame.
            var noteFrame = Stretch(Child("NoteFrame", face, typeof(NoteFrame)), 0f, 0f, 0f, 0f).GetComponent<NoteFrame>();
            noteFrame.raycastTarget = false;
            noteFrame.gameObject.SetActive(false);

            // The full-colour cards' inner frame: four thin dark lines inside the edge.
            var innerFrame = Stretch(Child("InnerFrame", face), 7f * scale, 7f * scale, 7f * scale, 7f * scale);
            var line = 2.5f * scale;
            Edge(innerFrame, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -line), Vector2.zero);
            Edge(innerFrame, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, line));
            Edge(innerFrame, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(line, 0f));
            Edge(innerFrame, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-line, 0f), Vector2.zero);

            // The name plate: the card's colours across its full width, right under the illustration.
            var plate = Strip(TopStrip(Child("NamePlate", face, typeof(HorizontalLayoutGroup)), CardView.ArtHeight * scale, CardView.PlateHeight * scale, 0f));

            var name = Text("Name", face, "Orbitron-ExtraBold", 15f * scale, CardPalette.Text, TextAlignmentOptions.Center);
            NameOnPlate(name, scale);
            // A Dual Planet's plate holds a second name in its right half.
            var nameSecond = Text("NameSecond", face, "Orbitron-ExtraBold", 15f * scale, CardPalette.Text, TextAlignmentOptions.Center);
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

            // A Tax Levy's ribbon: a two-colour strip just above the label.
            var ribbon = Strip(Child("Ribbon", face, typeof(HorizontalLayoutGroup)));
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
            categoryRect.offsetMin = new Vector2(10f * scale, 7f * scale);
            categoryRect.offsetMax = new Vector2(-10f * scale, 25f * scale);
            category.fontStyle = FontStyles.UpperCase;
            category.characterSpacing = 8f;

            // A Regional Tax Levy's Tax emblem in the middle of its split art.
            var taxEmblem = Child("TaxEmblem", face, typeof(Image));
            taxEmblem.anchorMin = taxEmblem.anchorMax = new Vector2(0.5f, 1f);
            taxEmblem.sizeDelta = new Vector2(40f, 40f) * scale;
            taxEmblem.anchoredPosition = new Vector2(0f, -CardView.ArtHeight / 2f) * scale;
            var emblemDisc = taxEmblem.GetComponent<Image>();
            emblemDisc.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            emblemDisc.color = CardPalette.WithAlpha(CardPalette.Background, 0.85f);
            emblemDisc.raycastTarget = false;
            var taxEmblemIcon = Stretch(Child("TaxEmblemIcon", taxEmblem, typeof(Image)), 7f * scale, 7f * scale, 7f * scale, 7f * scale).GetComponent<Image>();
            taxEmblemIcon.preserveAspect = true;
            taxEmblemIcon.raycastTarget = false;
            taxEmblem.gameObject.SetActive(false);

            // A Dark Note's medallion: a faint glow behind a crisp ring and a dark core, the value above the Cut Gem.
            var medallion = Child("Medallion", face);
            medallion.anchorMin = medallion.anchorMax = new Vector2(0.5f, 0.5f);
            medallion.sizeDelta = new Vector2(112f, 112f) * scale;
            medallion.anchoredPosition = Vector2.zero;
            var rings = new Image[3];
            var ringSizes = new[] { 140f, 112f, 106f };
            var disc = NoteSprite(NoteDiscPath, false);
            var glow = NoteSprite(NoteGlowPath, true);
            for (var i = 0; i < rings.Length; i++)
            {
                var ring = Child(i == 0 ? "Glow" : i == 1 ? "Ring" : "Core", medallion, typeof(Image));
                ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
                ring.sizeDelta = new Vector2(ringSizes[i], ringSizes[i]) * scale;
                ring.anchoredPosition = Vector2.zero;
                rings[i] = ring.GetComponent<Image>();
                rings[i].sprite = i == 0 ? glow : disc;
                rings[i].raycastTarget = false;
            }
            rings[2].color = CardPalette.Background;
            var emblem = Child("CrystalEmblem", medallion, typeof(Image));
            emblem.anchorMin = emblem.anchorMax = new Vector2(0.5f, 0.5f);
            emblem.sizeDelta = new Vector2(26f, 26f) * scale;
            emblem.anchoredPosition = new Vector2(0f, -31f) * scale;
            var emblemImage = emblem.GetComponent<Image>();
            emblemImage.preserveAspect = true;
            emblemImage.raycastTarget = false;
            var crystalValue = Text("Value", medallion, "Orbitron-Black", 42f * scale, CardPalette.Crystal, TextAlignmentOptions.Center);
            var crystalValueRect = (RectTransform)crystalValue.transform;
            crystalValueRect.anchorMin = crystalValueRect.anchorMax = new Vector2(0.5f, 0.5f);
            crystalValueRect.sizeDelta = new Vector2(84f, 48f) * scale;
            crystalValueRect.anchoredPosition = new Vector2(0f, 8f) * scale;
            crystalValue.enableAutoSizing = true;
            crystalValue.fontSizeMin = 30f * scale;
            crystalValue.fontSizeMax = 42f * scale;
            crystalValue.textWrappingMode = TextWrappingModes.NoWrap;
            medallion.gameObject.SetActive(false);

            // Corner values: the top two upright, the bottom two turned over, inset inside the patterned frame.
            var corners = new TMP_Text[4];
            for (var i = 0; i < corners.Length; i++)
            {
                var corner = Text("Corner" + i, face, "Orbitron-Black", 13f * scale, CardPalette.Crystal, TextAlignmentOptions.Center);
                var cornerRect = (RectTransform)corner.transform;
                var right = i % 2 == 1;
                var bottom = i >= 2;
                cornerRect.anchorMin = cornerRect.anchorMax = new Vector2(right ? 1f : 0f, bottom ? 0f : 1f);
                cornerRect.sizeDelta = new Vector2(40f, 18f) * scale;
                cornerRect.anchoredPosition = new Vector2(right ? -38f : 38f, bottom ? 27f : -27f) * scale;
                cornerRect.localEulerAngles = new Vector3(0f, 0f, bottom ? 180f : 0f);
                corner.textWrappingMode = TextWrappingModes.NoWrap;
                corners[i] = corner;
            }

            // The Cash Value badge: a crystal (a rounded square turned 45Â°) over the top-left corner.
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
            serialized.FindProperty("plate").objectReferenceValue = plate;
            serialized.FindProperty("ribbon").objectReferenceValue = ribbon;
            serialized.FindProperty("body").objectReferenceValue = body;
            serialized.FindProperty("cashBadge").objectReferenceValue = badge.gameObject;
            serialized.FindProperty("cashBadgeFill").objectReferenceValue = crystalImage;
            serialized.FindProperty("cashValue").objectReferenceValue = value;
            serialized.FindProperty("displayName").objectReferenceValue = name;
            serialized.FindProperty("displayNameSecond").objectReferenceValue = nameSecond;
            serialized.FindProperty("icon").objectReferenceValue = icon;
            serialized.FindProperty("ruleText").objectReferenceValue = rule;
            serialized.FindProperty("categoryLabel").objectReferenceValue = category;
            serialized.FindProperty("artFirst").objectReferenceValue = artFirst;
            serialized.FindProperty("artSecond").objectReferenceValue = artSecond;
            serialized.FindProperty("taxEmblem").objectReferenceValue = taxEmblem.gameObject;
            serialized.FindProperty("taxEmblemIcon").objectReferenceValue = taxEmblemIcon;
            serialized.FindProperty("noteFrame").objectReferenceValue = noteFrame;
            serialized.FindProperty("medallion").objectReferenceValue = medallion.gameObject;
            serialized.FindProperty("medallionRings").arraySize = rings.Length;
            for (var i = 0; i < rings.Length; i++) serialized.FindProperty("medallionRings").GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
            serialized.FindProperty("cornerValues").arraySize = corners.Length;
            for (var i = 0; i < corners.Length; i++) serialized.FindProperty("cornerValues").GetArrayElementAtIndex(i).objectReferenceValue = corners[i];
            serialized.FindProperty("crystalEmblem").objectReferenceValue = emblemImage;
            serialized.FindProperty("crystalValue").objectReferenceValue = crystalValue;
            serialized.FindProperty("zoomed").boolValue = zoomed;
            serialized.FindProperty("taxTables").objectReferenceValue = taxTables;
            serialized.FindProperty("scale").floatValue = scale;
            serialized.FindProperty("taxTableFontSize").floatValue = (zoomed ? 9.5f : 13f) * scale;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Show a sample so the prefab looks like a card when opened in the editor.
            var sample = zoomed
                ? new CardDefinition("dual.cygnus-orion", CardKind.DualPlanet, 4, new[] { StarSystemId.Cygnus, StarSystemId.Orion })
                : new CardDefinition("planet.orion", CardKind.Planet, 2, new[] { StarSystemId.Orion });
            view.Show(sample, null);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        /// <summary>A name on the plate: its full width (a Dual Planet's first name only half of it), fitted to the plate's height.</summary>
        private static void NameOnPlate(TextMeshProUGUI name, float scale)
        {
            TopStrip(name.rectTransform, CardView.ArtHeight * scale, CardView.PlateHeight * scale, 6f * scale);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = true;
            name.fontSizeMin = 7f * scale;
            name.fontSizeMax = 15f * scale;
            name.textWrappingMode = TextWrappingModes.NoWrap;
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

        public const string NoteArtFolder = "Assets/_Project/Art/Cards/Note";
        public const string NoteDiscPath = NoteArtFolder + "/NoteDisc.png";
        public const string NoteGlowPath = NoteArtFolder + "/NoteGlow.png";
        private const int NoteSpriteSize = 256;

        /// <summary>
        /// A white anti-aliased disc (or, soft, a faint radial glow) for a Dark Note's medallion, painted once and kept in the
        /// project: the built-in knob sprite is too small to stay crisp at the enlarged size.
        /// </summary>
        private static Sprite NoteSprite(string path, bool soft)
        {
            if (!File.Exists(path))
            {
                if (!AssetDatabase.IsValidFolder(NoteArtFolder)) AssetDatabase.CreateFolder("Assets/_Project/Art/Cards", "Note");
                var pixels = new Color32[NoteSpriteSize * NoteSpriteSize];
                var radius = NoteSpriteSize / 2f;
                for (var y = 0; y < NoteSpriteSize; y++)
                    for (var x = 0; x < NoteSpriteSize; x++)
                    {
                        var distance = Mathf.Sqrt((x + 0.5f - radius) * (x + 0.5f - radius) + (y + 0.5f - radius) * (y + 0.5f - radius));
                        var alpha = soft ? Mathf.Pow(Mathf.Clamp01(1f - distance / radius), 2f) : Mathf.Clamp01(radius - distance);
                        pixels[y * NoteSpriteSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                var texture = new Texture2D(NoteSpriteSize, NoteSpriteSize, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
