using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A silent, in-place UI burst, usable on any canvas without Sky Traffic or a game screen.</summary>
    public sealed class ShipBurst : MonoBehaviour
    {
        public const float Duration = 0.8f;
        private Image _flash, _ring;
        private readonly List<Image> _sparks = new List<Image>();
        private float _age, _scale;

        /// <summary>
        /// Plays at a bottom-left-relative position in the parent's rect. Scale is pixels per stage pixel.
        /// Reduce Motion draws only a stationary white flash fading out. Elapsed stages a deterministic frame.
        /// Disable this component and call Advance when a caller owns the animation clock.
        /// </summary>
        public static ShipBurst Play(RectTransform parent, Sprite glow, Vector2 position, float scale = 1f,
            bool reduceMotion = false, float elapsed = 0f)
        {
            var root = Ui.Rect("Ship burst", parent);
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.anchoredPosition = position;
            root.sizeDelta = Vector2.zero;
            var burst = root.gameObject.AddComponent<ShipBurst>();
            burst._scale = scale;
            burst._flash = burst.Light("Burst flash", glow);
            if (!reduceMotion)
            {
                burst._ring = Ui.Rect("Shockwave", root).gameObject.AddComponent<BurstShockwave>();
                burst._ring.raycastTarget = false;
                for (var i = 0; i < 26; i++) burst._sparks.Add(burst.Light("Burst spark", glow));
            }
            burst.Advance(elapsed);
            return burst;
        }

        private Image Light(string label, Sprite glow)
        {
            var image = Ui.Panel(label, transform, Color.white, glow);
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return image;
        }

        private void Update() => Advance(Time.deltaTime);

        /// <summary>Advances the effect without moving its origin; removes it after 0.8 seconds.</summary>
        public void Advance(float deltaTime)
        {
            _age += Mathf.Max(0f, deltaTime);
            if (_age >= Duration)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Paint(_flash, Vector2.zero, Vector2.one * 120f * _scale, Color.white, 1f - _age / 0.16f);
            if (_ring == null) return;
            var progress = _age / Duration;
            Paint(_ring, Vector2.zero, Vector2.one * (18f + 190f * progress) * _scale,
                new Color(1f, 0.9f, 0.63f), (1f - progress) * 0.85f);
            for (var i = 0; i < _sparks.Count; i++)
            {
                // Fixed angular jitter and alternating speeds keep staged frames deterministic without global RNG.
                var angle = i * 2.39996f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var speed = 100f + i % 7 * 28f;
                var distance = speed * (1f - Mathf.Exp(-2.45f * _age)) / 2.45f * _scale;
                Paint(_sparks[i], direction * distance, Vector2.one * (14f + i % 3 * 2f) * _scale,
                    i % 2 == 0 ? Color.white : new Color(1f, 0.7f, 0.3f), 1f - progress);
            }
        }

        private static void Paint(Image image, Vector2 position, Vector2 size, Color colour, float alpha)
        {
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            colour.a = Mathf.Clamp01(alpha);
            image.color = colour;
        }
    }
}
