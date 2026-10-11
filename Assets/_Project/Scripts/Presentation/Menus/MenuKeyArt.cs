using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The three key art layers, back to front, as a screen's scene builder wires them in.</summary>
    [Serializable]
    public sealed class MenuKeyArtSprites
    {
        public Sprite background;
        public Sprite mid;
        public Sprite foreground;

        /// <summary>Whether all three layers are there.</summary>
        public bool Complete => background != null && mid != null && foreground != null;
    }

    /// <summary>
    /// The layered key art behind the main menu and the splash: a background, a mid and a foreground layer that shift at
    /// different speeds, which reads as depth (parallax). On a desktop the layers follow the mouse pointer; with no mouse
    /// (a touch device) or no pointer they drift slowly instead. Reduce Motion holds them still. The shift is a cheap
    /// per-frame offset on three rects, eased so it never jumps. The layers are drawn a little larger than the screen
    /// (the art keeps a 12.5 % margin for this), so no edge shows at the largest shift. A dark scrim between the
    /// background and the mid layer keeps the wordmark and the buttons readable over the art.
    /// </summary>
    public sealed class MenuKeyArt : MonoBehaviour
    {
        /// <summary>The size of the view the art was drawn for; the layers are 12.5 % larger.</summary>
        public static readonly Vector2 ViewSize = new Vector2(2560f, 1440f);

        /// <summary>The size of a layer image, in pixels.</summary>
        public static readonly Vector2 LayerSize = new Vector2(2880f, 1620f);

        /// <summary>How far, in canvas units, each layer (background, mid, foreground) moves at the largest shift. The nearer, the further.</summary>
        public static readonly float[] Reach = { 10f, 24f, 48f };

        /// <summary>How opaque the background colour is over the background layer, 0 clear to 1 solid, to keep the text readable.</summary>
        public const float ScrimAlpha = 0.4f;

        /// <summary>The share of the way to the target a layer eases per second (higher is snappier).</summary>
        private const float Ease = 4f;

        /// <summary>How fast the idle drift goes round, in radians per second; a full circuit takes over a minute.</summary>
        private const float DriftSpeed = 0.09f;

        private RectTransform[] _layers;
        private Vector2 _current;

        /// <summary>The shift now, -1 to 1 on each axis, which the layers are at (eased towards the target).</summary>
        public Vector2 Shift => _current;

        /// <summary>
        /// Draws the key art as the first child of <paramref name="root"/> (the scrim included), sized to cover it, and
        /// returns the component moving it.
        /// </summary>
        public static MenuKeyArt Build(RectTransform root, MenuKeyArtSprites sprites)
        {
            var holder = Ui.Stretch(Ui.Rect("Key art", root));
            var scale = Mathf.Max(root.rect.width / ViewSize.x, root.rect.height / ViewSize.y);
            var size = LayerSize * scale;
            var layers = new RectTransform[3];
            layers[0] = Layer("Key art background", holder, sprites.background, size);
            var background = Tokens.Colors.Background;
            Ui.Stretch(Ui.Panel("Key art scrim", holder, new Color(background.r, background.g, background.b, ScrimAlpha)).rectTransform);
            layers[1] = Layer("Key art mid", holder, sprites.mid, size);
            layers[2] = Layer("Key art foreground", holder, sprites.foreground, size);
            var art = holder.gameObject.AddComponent<MenuKeyArt>();
            art._layers = layers;
            holder.SetAsFirstSibling();
            return art;
        }

        private static RectTransform Layer(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var image = Ui.Panel(name, parent, Color.white);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        /// <summary>
        /// Where the layers head, as a vector in -1 to 1 on each axis: nothing under Reduce Motion; away from the pointer
        /// (<paramref name="pointer"/>, -1 to 1 across the window from its centre) when there is one; otherwise a slow
        /// drift along a lopsided circle at <paramref name="time"/>.
        /// </summary>
        public static Vector2 Target(Vector2? pointer, float time, bool reduceMotion)
        {
            if (reduceMotion) return Vector2.zero;
            if (pointer is Vector2 at) return -new Vector2(Mathf.Clamp(at.x, -1f, 1f), Mathf.Clamp(at.y, -1f, 1f));
            return new Vector2(Mathf.Sin(time * DriftSpeed), Mathf.Cos(time * DriftSpeed * 0.7f) * 0.6f);
        }

        /// <summary>The offset of layer <paramref name="layer"/> (0 background, 1 mid, 2 foreground) for a shift of <paramref name="shift"/>.</summary>
        public static Vector2 Offset(int layer, Vector2 shift) => shift * Reach[layer];

        private void Update()
        {
            var reduce = GameLaunch.Settings.ReduceMotion;
            var target = Target(PointerPosition(), Time.unscaledTime, reduce);
            _current = reduce ? Vector2.zero : Vector2.Lerp(_current, target, 1f - Mathf.Exp(-Ease * Time.unscaledDeltaTime));
            for (var i = 0; i < _layers.Length; i++) _layers[i].anchoredPosition = Offset(i, _current);
        }

        /// <summary>The mouse pointer across the window from its centre, -1 to 1, or none with no mouse or with the pointer outside the window.</summary>
        private static Vector2? PointerPosition()
        {
            var mouse = Mouse.current;
            if (mouse == null || Screen.width <= 0 || Screen.height <= 0) return null;
            var position = mouse.position.ReadValue();
            var x = position.x / Screen.width * 2f - 1f;
            var y = position.y / Screen.height * 2f - 1f;
            return Mathf.Abs(x) > 1f || Mathf.Abs(y) > 1f ? (Vector2?)null : new Vector2(x, y);
        }
    }
}
