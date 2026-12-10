using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Holo Arcade design system for screens built in code: the fonts and the rounded sprite they draw with, and the
    /// components (panel, headings and text, primary / secondary / danger / icon buttons, toggle, slider) made of the
    /// <see cref="Tokens"/>. The menu screens use these only, so a look changes in one place.
    /// </summary>
    public sealed class UiStyle
    {
        public TMP_FontAsset HeadingFont { get; }
        public TMP_FontAsset BodyFont { get; }
        public TMP_FontAsset BoldFont { get; }
        public Sprite RoundedSprite { get; }
        private readonly bool _inGameModals;

        public UiStyle(TMP_FontAsset headingFont, TMP_FontAsset bodyFont, TMP_FontAsset boldFont, Sprite roundedSprite,
            bool inGameModals = false)
        {
            HeadingFont = headingFont;
            BodyFont = bodyFont;
            BoldFont = boldFont;
            RoundedSprite = roundedSprite;
            _inGameModals = inGameModals;
        }

        /// <summary>A glass panel tinted <see cref="Tokens.Colors.Surface"/>, with a raised tint or an opaque body when requested.</summary>
        public Image Panel(string name, Transform parent, bool raised = false, bool catchesClicks = false, bool opaque = false)
        {
            var image = Ui.Panel(name, parent, raised ? Tokens.Colors.SurfaceRaised : Tokens.Colors.Surface,
                opaque ? Surfaces.OpaqueGlass : RoundedSprite);
            image.pixelsPerUnitMultiplier = raised ? Tokens.Radius.Control : Tokens.Radius.Panel;
            image.raycastTarget = catchesClicks;
            if (!opaque) image.gameObject.AddComponent<GlassSkin>();
            return image;
        }

        /// <summary>A panel of the given size in the middle of <paramref name="parent"/>, catching clicks.</summary>
        public RectTransform CentredPanel(string name, RectTransform parent, float width, float height, bool opaque = false)
        {
            if (_inGameModals)
            {
                var root = Ui.Place(Ui.Rect(name, parent), (parent.rect.width - width) / 2f, (parent.rect.height - height) / 2f, width, height);
                ModalGlass.Add(root);
                return root;
            }
            var panel = Panel(name, parent, catchesClicks: true, opaque: opaque);
            return Ui.Place(panel.rectTransform, (parent.rect.width - width) / 2f, (parent.rect.height - height) / 2f, width, height);
        }

        /// <summary>A line in the heading font (Orbitron), in the accent colour unless another is given.</summary>
        public TMP_Text Heading(string name, Transform parent, string text, float size = Tokens.Type.Heading,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, Color? colour = null) =>
            Ui.Text(name, parent, HeadingFont, size, colour ?? Tokens.Colors.Accent, alignment, text);

        /// <summary>A line of body text (Rajdhani), in the text colour unless another is given.</summary>
        public TMP_Text Body(string name, Transform parent, string text, float size = Tokens.Type.Body,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, Color? colour = null) =>
            Ui.Text(name, parent, BodyFont, size, colour ?? Tokens.Colors.Text, alignment, text);

        /// <summary>A small spaced-out muted caption in bold, for naming a group of controls.</summary>
        public TMP_Text SectionLabel(string name, Transform parent, string text)
        {
            var label = Ui.Text(name, parent, BoldFont, Tokens.Type.Label, Tokens.Colors.TextMuted, TextAlignmentOptions.Left, text);
            label.characterSpacing = 6f;
            return label;
        }

        /// <summary>The accent-coloured button of the choice that goes on.</summary>
        public HoloButton PrimaryButton(Transform parent, string label, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Body, TMP_FontAsset font = null) =>
            MakeButton(ButtonKind.Primary, parent, label, clicked, interactable, size, font);

        /// <summary>The raised-surface button of any other choice.</summary>
        public HoloButton SecondaryButton(Transform parent, string label, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Body, TMP_FontAsset font = null) =>
            MakeButton(ButtonKind.Secondary, parent, label, clicked, interactable, size, font);

        /// <summary>The red button of a choice that leaves or destroys.</summary>
        public HoloButton DangerButton(Transform parent, string label, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Body, TMP_FontAsset font = null) =>
            MakeButton(ButtonKind.Danger, parent, label, clicked, interactable, size, font);

        /// <summary>A button in a colour of its own (the primary look in <paramref name="colour"/>), for a choice that stands for something, such as paying in Crystal gold.</summary>
        public HoloButton TintedButton(Transform parent, string label, Color colour, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Body, TMP_FontAsset font = null) =>
            MakeButton(ButtonKind.Tinted, parent, label, clicked, interactable, size, font, colour);

        /// <summary>A button with no fill, only its label: for a low-key action such as Undo.</summary>
        public HoloButton QuietButton(Transform parent, string label, UnityAction clicked, bool interactable = true, float size = Tokens.Type.Body) =>
            MakeButton(ButtonKind.Quiet, parent, label, clicked, interactable, size, null);

        /// <summary>A button drawn as a thin frame and a label in <paramref name="colour"/>, ranking under a filled button.</summary>
        public HoloButton OutlinedButton(Transform parent, string label, Color colour, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Body)
        {
            var button = MakeButton(ButtonKind.Outlined, parent, label, clicked, interactable, size, null, colour);
            var frame = Ui.Panel("Frame", button.transform, colour, Surfaces.StampFrame);
            frame.raycastTarget = false;
            Ui.Stretch(frame.rectTransform);
            frame.transform.SetAsFirstSibling();
            button.SetFrame(frame);
            return button;
        }

        /// <summary>A small button with a glyph (<c>X</c>, <c>&lt;</c>, <c>&gt;</c>) in the accent colour.</summary>
        public HoloButton IconButton(Transform parent, string glyph, UnityAction clicked, bool interactable = true,
            float size = Tokens.Type.Lead) =>
            MakeButton(ButtonKind.Icon, parent, glyph, clicked, interactable, size, null);

        private HoloButton MakeButton(ButtonKind kind, Transform parent, string label, UnityAction clicked, bool interactable, float size,
            TMP_FontAsset font, Color? tint = null)
        {
            var image = Ui.Panel(label, parent, Tokens.Colors.SurfaceRaised, RoundedSprite);
            image.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<HoloButton>();
            var text = Ui.Text("Label", image.transform, font != null ? font : HeadingFont, size, Tokens.Colors.Text, TextAlignmentOptions.Center, label);
            Ui.Stretch(text.rectTransform, Tokens.Space.S, 0f, Tokens.Space.S, 0f);
            button.Setup(kind, image, text, tint, interactable);
            if (clicked != null) button.onClick.AddListener(clicked);
            return button;
        }

        /// <summary>A checkbox with a label; <paramref name="changed"/> runs when it is switched.</summary>
        public Toggle Toggle(Transform parent, string label, bool on, UnityAction<bool> changed, float height = Tokens.Size.Row)
        {
            const float boxSize = Tokens.Size.CheckBox;
            var rect = Ui.Rect(label, parent);
            // Keep the frame outside the tinted box so the unchecked state retains its contrast.
            var frame = Ui.Panel("Frame", rect, Tokens.Colors.TextMuted, RoundedSprite);
            Ui.Place(frame.rectTransform, 0f, (height - boxSize) / 2f, boxSize, boxSize);
            var box = Panel("Box", rect, raised: true, catchesClicks: true);
            box.color = Color.white; // the toggle's tints are the box's colours in full, not multiplied into SurfaceRaised again
            Ui.Place(box.rectTransform, 2f, (height - boxSize) / 2f + 2f, boxSize - 4f, boxSize - 4f);
            var check = Ui.Panel("Check", box.transform, Tokens.Colors.Accent, RoundedSprite);
            Ui.Stretch(check.rectTransform, Tokens.Space.S - 1f, Tokens.Space.S - 1f, Tokens.Space.S - 1f, Tokens.Space.S - 1f);
            var text = Ui.Text("Label", rect, BodyFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left, label);
            Ui.Stretch(text.rectTransform, boxSize + Tokens.Space.L, 0f, 0f, 0f);

            var toggle = rect.gameObject.AddComponent<HoloToggle>();
            toggle.Setup(box, check, text);
            toggle.toggleTransition = UnityEngine.UI.Toggle.ToggleTransition.None; // the check is drawn at once, not faded in or out as the toggle is built
            toggle.isOn = on;
            toggle.toggleTransition = UnityEngine.UI.Toggle.ToggleTransition.Fade;
            if (changed != null) toggle.onValueChanged.AddListener(changed);
            return toggle;
        }

        /// <summary>A horizontal slider between <paramref name="min"/> and <paramref name="max"/>; <paramref name="changed"/> runs as it is dragged or clicked along its track.</summary>
        public Slider Slider(Transform parent, float min, float max, float value, UnityAction<float> changed)
        {
            const float trackHeight = Tokens.Size.SliderTrack;
            const float handleSize = Tokens.Size.SliderHandle;
            var rect = Ui.Rect("Slider", parent);
            var hitArea = rect.gameObject.AddComponent<Image>(); // the whole row catches clicks, so a click on the track moves the handle there
            hitArea.color = Color.clear;

            var track = Panel("Track", rect, raised: true);
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, trackHeight);
            track.rectTransform.anchoredPosition = Vector2.zero;

            // The fill spans the whole track. The separate handle slide area keeps the handle inside it.
            var fillArea = Ui.Stretch(Ui.Rect("Fill Area", track.transform));
            var fill = Ui.Panel("Fill", fillArea, Tokens.Colors.Accent, RoundedSprite);
            Ui.Stretch(fill.rectTransform);
            fill.pixelsPerUnitMultiplier = Tokens.Radius.Control;

            var handleArea = Ui.Rect("Handle Slide Area", rect);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.sizeDelta = new Vector2(-handleSize, 0f);
            handleArea.anchoredPosition = Vector2.zero;
            var handle = Ui.Panel("Handle", handleArea, Color.white, RoundedSprite); // tinted by the slider's states (see HoloSlider)
            handle.raycastTarget = true;
            handle.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.sizeDelta = new Vector2(handleSize, handleSize);

            var slider = rect.gameObject.AddComponent<HoloSlider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.Setup(handle);
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            if (changed != null) slider.onValueChanged.AddListener(changed);
            return slider;
        }
    }
}
