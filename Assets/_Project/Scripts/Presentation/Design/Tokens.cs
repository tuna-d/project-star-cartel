using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Holo Arcade design tokens: the one set of colours, spacing, type sizes, radii, glow strengths and motion timings the
    /// menu screens (and the components in <see cref="UiStyle"/>) draw with. Colours come from <see cref="CardPalette"/>
    /// (CLAUDE.md and docs/rules.md); the screens ask here for them so a look changes in one place.
    /// </summary>
    public static class Tokens
    {
        /// <summary>The colours of the interface; the state tints are worked out from a component's own colour.</summary>
        public static class Colors
        {
            public static readonly Color Background = CardPalette.Background;
            public static readonly Color Surface = CardPalette.Surface;
            public static readonly Color SurfaceRaised = CardPalette.SurfaceRaised;
            public static readonly Color Accent = CardPalette.Accent;
            public static readonly Color Text = CardPalette.Text;
            public static readonly Color TextMuted = CardPalette.TextMuted;
            public static readonly Color Danger = CardPalette.Attack;

            /// <summary>The amber of a counter running low, such as the draw pile's below twelve cards.</summary>
            public static readonly Color Warning = CardPalette.TaxLevy;

            /// <summary>The deep navy under an art field, such as a Regional Tax Levy's, and the dark of a mockup's well.</summary>
            public static readonly Color Deep = CardPalette.Hex("#0A0F22");

            /// <summary>The dark inside a disc or a well, a step above <see cref="Deep"/> (an avatar's inner disc).</summary>
            public static readonly Color Well = CardPalette.Hex("#0D1428");

            /// <summary>The slate of an empty seat, an unlit chip or a table that is not chosen.</summary>
            public static readonly Color Slate = CardPalette.Hex("#3A4870");

            /// <summary>The lit top of the shared modal glass, before its opacity.</summary>
            public static readonly Color GlassTop = CardPalette.Hex("#3C5082");

            /// <summary>The middle of the shared modal glass, before its opacity.</summary>
            public static readonly Color GlassMiddle = CardPalette.Hex("#141C38");

            /// <summary>The foot of the shared modal glass, before its opacity.</summary>
            public static readonly Color GlassBottom = CardPalette.Hex("#0E1428");

            /// <summary>The dimmed layer under a menu panel.</summary>
            public static readonly Color Overlay = CardPalette.WithAlpha(CardPalette.Background, 0.85f);

            /// <summary>The highlight of selected text in a field.</summary>
            public static readonly Color Selection = CardPalette.WithAlpha(CardPalette.Accent, 0.35f);

            /// <summary>The share of white a hovered component's colour is mixed with.</summary>
            public const float HoverLighten = 0.15f;

            /// <summary>The share of black a pressed component's colour is mixed with.</summary>
            public const float PressDarken = 0.25f;

            /// <summary>The share of the background a disabled component's colour is mixed with.</summary>
            public const float DisabledFade = 0.6f;

            /// <summary>Opacity of a disabled label.</summary>
            public const float DisabledLabelAlpha = 0.5f;

            public static Color Hovered(Color colour) => Color.Lerp(colour, Color.white, HoverLighten);

            public static Color Pressed(Color colour) => Color.Lerp(colour, Color.black, PressDarken);

            public static Color Disabled(Color colour) => Color.Lerp(colour, Background, DisabledFade);

            public static Color DisabledLabel(Color colour) => CardPalette.WithAlpha(Color.Lerp(colour, TextMuted, 0.5f), DisabledLabelAlpha);

            /// <summary>Opacity of a disabled button's label.</summary>
            public const float DisabledButtonLabelAlpha = 0.7f;

            /// <summary>
            /// The label of a disabled button: light text whatever the button's colour, so it stays readable on the faded fill
            /// (a dark label, as on primary and tinted buttons, sank into it).
            /// </summary>
            public static readonly Color DisabledButtonLabel = CardPalette.WithAlpha(Text, DisabledButtonLabelAlpha);
        }

        /// <summary>The spacing scale, in canvas pixels.</summary>
        public static class Space
        {
            public const float Xs = 4f;
            public const float S = 8f;
            public const float M = 12f;
            public const float L = 16f;
            public const float Xl = 24f;
            public const float Xxl = 32f;
            public const float Xxxl = 40f;
        }

        /// <summary>The type scale, in canvas pixels.</summary>
        public static class Type
        {
            public const float InterfaceScale = 1.1f;
            public const float CardScale = 1.2f;

            /// <summary>Scales a specialised interface size with the shared type scale.</summary>
            public static float Interface(float size) => size * InterfaceScale;

            /// <summary>
            /// The player's Text Size as a factor (1, 1.15 or 1.3), which every interface text except card faces is drawn at.
            /// Set when the game starts and when the Settings screen changes it; <see cref="ScaleVersion"/> counts the changes
            /// so a screen drawn at another size can draw again.
            /// </summary>
            public static float UserScale { get; private set; } = 1f;

            /// <summary>Counts the changes of <see cref="UserScale"/>.</summary>
            public static int ScaleVersion { get; private set; }

            /// <summary>Makes interface texts drawn from now on <paramref name="scale"/> times their size.</summary>
            public static void SetUserScale(float scale)
            {
                if (Mathf.Approximately(scale, UserScale)) return;
                UserScale = scale;
                ScaleVersion++;
            }

            /// <summary>A font size as the player's Text Size draws it; card faces keep their size and do not use this.</summary>
            public static float Scaled(float size) => size * UserScale;

            /// <summary>A second, smaller line under a caption, such as the Tax under a Star System's name.</summary>
            public const float Small = 13f * InterfaceScale;

            public const float Caption = 18f * InterfaceScale;
            public const float Label = 22f * InterfaceScale;
            public const float Body = 24f * InterfaceScale;
            public const float Lead = 28f * InterfaceScale;
            public const float Subheading = 32f * InterfaceScale;
            public const float Heading = 40f * InterfaceScale;
            public const float Display = 88f * InterfaceScale;
        }

        /// <summary>The sizes of controls and rows, in canvas pixels.</summary>
        public static class Size
        {
            /// <summary>The height of a row of controls (a toggle, a slider, a row of choices).</summary>
            public const float Row = 56f;

            /// <summary>The height of a large button.</summary>
            public const float BigButton = 64f;

            /// <summary>The side of a toggle's box.</summary>
            public const float CheckBox = 36f;

            /// <summary>The thickness of a slider's track.</summary>
            public const float SliderTrack = 12f;

            /// <summary>The side of a slider's handle.</summary>
            public const float SliderHandle = 32f;
        }

        /// <summary>Corner radii of the rounded sprite: its slice scales by 1 / the multiplier, so a larger multiplier is a tighter corner.</summary>
        public static class Radius
        {
            public const float Panel = 1f;
            public const float Control = 1.5f;
        }

        /// <summary>Glow strengths: the opacity of the outline around a component and how far it reaches.</summary>
        public static class Glow
        {
            public const float Rest = 0f;
            public const float Hover = 0.55f;
            public const float Pressed = 0.25f;
            public const float Distance = 3f;
        }

        /// <summary>The arcade press: a button sinks by <see cref="PressDepth"/> in <see cref="PressDuration"/> and springs back in <see cref="ReleaseDuration"/>.</summary>
        public static class Motion
        {
            public const float PressDepth = 5f;
            public const float PressDuration = 0.06f;
            public const float ReleaseDuration = 0.14f;
            public const float FadeDuration = 0.1f;

            /// <summary>Half a scene change: the screen fades to the background colour in this time, and the next scene fades in over the same.</summary>
            public const float SceneFadeDuration = 0.25f;

            /// <summary>A panel (Settings, How to Play, Pause) opens: it fades in while growing from <see cref="PanelScaleFrom"/> to full size.</summary>
            public const float PanelOpenDuration = 0.16f;

            /// <summary>A panel closes: it fades out while shrinking back to <see cref="PanelScaleFrom"/>.</summary>
            public const float PanelCloseDuration = 0.12f;

            public const float PanelScaleFrom = 0.96f;
        }

        /// <summary>The colour states of a selectable made of one coloured graphic (a toggle's box, a slider's handle).</summary>
        public static ColorBlock Tint(Color colour) => new ColorBlock
        {
            normalColor = colour,
            highlightedColor = Colors.Hovered(colour),
            pressedColor = Colors.Pressed(colour),
            selectedColor = colour,
            disabledColor = Colors.Disabled(colour),
            colorMultiplier = 1f,
            fadeDuration = Motion.FadeDuration,
        };
    }
}
