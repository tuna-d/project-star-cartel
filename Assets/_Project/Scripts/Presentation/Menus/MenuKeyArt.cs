using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The six replaceable Horizon Arena images, in depth order.</summary>
    [Serializable]
    public sealed class MenuKeyArtSprites
    {
        public Sprite background, station, gasGiant, moon, horizon, foreground;
        public bool Complete => background != null && station != null && gasGiant != null && moon != null && horizon != null && foreground != null;
    }

    /// <summary>The Horizon Arena's painted layers, slow drift and pointer parallax. Reduce Motion freezes the scene.</summary>
    public sealed class MenuKeyArt : MonoBehaviour
    {
        /// <summary>The size of the view the art was drawn for; the layers are 12.5 % larger.</summary>
        public static readonly Vector2 ViewSize = new Vector2(2560f, 1440f);

        /// <summary>The size of a layer image, in pixels.</summary>
        public static readonly Vector2 LayerSize = new Vector2(2880f, 1620f);

        /// <summary>How far, in canvas units, each layer in depth order moves at the largest shift. The nearer, the further.</summary>
        public static readonly float[] Reach = { 4f, 8f, 12f, 20f, 32f, 48f };

        /// <summary>How opaque the background colour is over the background layer, 0 clear to 1 solid, to keep the text readable.</summary>
        public const float ScrimAlpha = 0.4f;

        /// <summary>The share of the way to the target a layer eases per second (higher is snappier).</summary>
        private const float Ease = 4f;

        /// <summary>How fast the idle drift goes round, in radians per second; a full circuit takes over a minute.</summary>
        private const float DriftSpeed = 0.09f;

        private RectTransform[] _layers;
        private Vector2 _current;
        private Vector2[] _origins;
        private Image[] _beacons;
        private Image _horizon;

        /// <summary>The eased pointer shift plus a small idle drift, which the layers are at (eased towards the target).</summary>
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
            var layers = new RectTransform[6];
            layers[0] = Layer("Key art background", holder, sprites.background, size);
            var background = Tokens.Colors.Background;
            Ui.Stretch(Ui.Panel("Key art scrim", holder, new Color(background.r, background.g, background.b, ScrimAlpha)).rectTransform);
            // Place objects from their own edge in portrait, so a centre crop never loses them.
            var view = root.rect.size;
            var stageScale = Mathf.Min(view.x / 1920f, view.y / 1080f);
            if (view.y > view.x) stageScale = view.x / 1080f;
            layers[1] = Layer("Key art station", holder, sprites.station, new Vector2(220, 110) * stageScale);
            layers[1].anchoredPosition = new Vector2(-view.x / 2 + 200 * stageScale, view.y / 2 - 315 * stageScale);
            layers[2] = Layer("Key art gas giant", holder, sprites.gasGiant, new Vector2(640, 400) * stageScale);
            layers[2].anchoredPosition = new Vector2(view.x / 2 - 280 * stageScale, view.y / 2 - 360 * stageScale);
            if (view.y > view.x)
            {
                // Below the title and beside the crew controls, with room for the full parallax/drift reach.
                layers[2].sizeDelta = new Vector2(320, 200) * stageScale;
                layers[2].anchoredPosition = new Vector2(view.x / 2 - 20 * stageScale, view.y / 2 - 340 - 100 * stageScale);
            }
            layers[3] = Layer("Key art moon", holder, sprites.moon, new Vector2(104, 104) * stageScale);
            layers[3].anchoredPosition = new Vector2(-view.x / 2 + 190 * stageScale, view.y / 2 - 550 * stageScale);
            var horizonWidth = Mathf.Max(view.x * 1.5f, view.y * 1.3f);
            layers[4] = Layer("Key art horizon", holder, sprites.horizon, new Vector2(horizonWidth, horizonWidth / 4));
            layers[4].anchoredPosition = new Vector2(0, -view.y / 2 + horizonWidth / 8 - 40 * stageScale);
            layers[5] = Layer("Key art foreground", holder, sprites.foreground, view + Vector2.one * 120f);
            var art = holder.gameObject.AddComponent<MenuKeyArt>();
            art._layers = layers;
            art._origins = new Vector2[6];
            for (var i = 0; i < layers.Length; i++) art._origins[i] = layers[i].anchoredPosition;
            art._horizon = layers[4].GetComponent<Image>();
            art._beacons = new Image[3];
            var positions = new[] { new Vector2(-90, 0), new Vector2(90, 0), new Vector2(0, 46) };
            var colours = new[] { new Color(1f, 0.3f, 0.4f), Tokens.Colors.Accent, new Color(1f, 0.72f, 0.29f) };
            for (var i = 0; i < 3; i++)
            {
                var beacon = Ui.Panel("Station beacon " + i, layers[1], colours[i]);
                beacon.rectTransform.anchorMin = beacon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                beacon.rectTransform.sizeDelta = new Vector2(3, 3) * stageScale;
                beacon.rectTransform.anchoredPosition = positions[i] * stageScale;
                art._beacons[i] = beacon;
            }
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

        /// <summary>The offset of layer <paramref name="layer"/> (0 background through 5 foreground) for a shift of <paramref name="shift"/>.</summary>
        public static Vector2 Offset(int layer, Vector2 shift) => shift * Reach[layer];

        private void Update()
        {
            var reduce = GameLaunch.Settings.ReduceMotion;
            var target = Target(PointerPosition(), Time.unscaledTime, reduce) + (reduce ? Vector2.zero : Target(null, Time.unscaledTime, false) * 0.15f);
            _current = reduce ? Vector2.zero : Vector2.Lerp(_current, target, 1f - Mathf.Exp(-Ease * Time.unscaledDeltaTime));
            for (var i = 0; i < _layers.Length; i++) _layers[i].anchoredPosition = _origins[i] + Offset(i, _current);
            for (var i = 0; i < _beacons.Length; i++)
            {
                var colour = _beacons[i].color;
                colour.a = reduce ? 0.8f : 0.35f + 0.65f * Mathf.Pow((Mathf.Sin(Time.unscaledTime * 3f + i * 2f) + 1f) / 2f, 3f);
                _beacons[i].color = colour;
            }
            var brightness = reduce ? 1f : 0.96f + 0.04f * Mathf.Sin(Time.unscaledTime * 0.7f);
            _horizon.color = new Color(brightness, brightness, brightness, 1f);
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
