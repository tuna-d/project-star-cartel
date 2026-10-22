using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Decorations behind the game screen. One motion clock lets Reduce Motion freeze every drift and light.</summary>
    public sealed class HorizonAmbient : MonoBehaviour
    {
        private RectTransform _planet, _moon, _satellite, _horizon;
        private readonly RectTransform[] _asteroids = new RectTransform[3];
        private readonly RectTransform[] _comets = new RectTransform[2];
        private readonly Vector3[] _titleCorners = new Vector3[4];
        private Image _light;
        private ScreenRenderer _renderer;
        private DeviceLayout _layout;
        private float _elapsed;
        private bool _portrait;

        public void Build(Sprite planet, Sprite moon, Sprite asteroid, Sprite satellite, Sprite glow)
        {
            _renderer = GetComponentInParent<ScreenRenderer>();
            _layout = _renderer != null ? _renderer.GetComponent<DeviceLayout>() : null;
            _planet = Picture("Ringed planet", planet, new Color(0.62f, 0.45f, 0.95f, 0.7f));
            _moon = Picture("Ambient moon", moon, new Color(0.7f, 0.8f, 1f, 0.8f));
            for (var i = 0; i < _asteroids.Length; i++)
                _asteroids[i] = Picture($"Asteroid {i + 1}", asteroid, new Color(0.5f, 0.6f, 0.76f, 0.65f));
            for (var i = 0; i < _comets.Length; i++)
            {
                _comets[i] = Picture($"Comet {i + 1}", glow, new Color(0.8f, 0.95f, 1f, 0.75f));
                _comets[i].sizeDelta = new Vector2(8f, 8f);
                var trail = Ui.Panel("Comet trail", _comets[i], new Color(0.55f, 0.85f, 1f, 0.32f), glow);
                trail.type = Image.Type.Simple;
                trail.rectTransform.anchorMin = trail.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                trail.rectTransform.pivot = new Vector2(1f, 0.5f);
                trail.rectTransform.sizeDelta = new Vector2(110f, 3f);
                trail.rectTransform.anchoredPosition = Vector2.zero;
                _comets[i].localRotation = Quaternion.Euler(0f, 0f, 22f);
            }
            _satellite = Picture("Satellite", satellite, new Color(0.65f, 0.8f, 0.95f, 0.75f));
            _light = Ui.Panel("Satellite light", _satellite, Tokens.Colors.Accent, glow);
            _light.type = Image.Type.Simple;
            _light.rectTransform.anchorMin = _light.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _light.rectTransform.sizeDelta = new Vector2(6f, 6f);
            _light.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            _horizon = Picture("Horizon glow", glow, new Color(0.2f, 0.7f, 1f, 0.24f));
            Fit();
        }

        private RectTransform Picture(string name, Sprite sprite, Color colour)
        {
            var image = Ui.Panel(name, transform, colour, sprite);
            image.type = Image.Type.Simple;
            image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return image.rectTransform;
        }

        private static void Place(RectTransform part, float x, float y, float width, float height)
        {
            part.anchorMin = part.anchorMax = new Vector2(x, y);
            part.anchoredPosition = Vector2.zero;
            part.sizeDelta = new Vector2(width, height);
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (_horizon == null) return;
            var rect = ((RectTransform)transform).rect;
            _portrait = LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait;
            var scale = _portrait ? 0.6f : 1f;
            Place(_planet, 0.88f, 0.66f, 210f * scale, 210f * scale);
            Place(_moon, 0.21f, 0.62f, 32f * scale, 32f * scale);
            for (var i = 0; i < _asteroids.Length; i++)
                Place(_asteroids[i], i == 1 ? 0.81f : 0.14f + i * 0.05f, 0.47f - i * 0.035f,
                    (18f + i * 4f) * scale, (16f + i * 4f) * scale);
            Place(_satellite, 0f, 0f, 62f * scale, 38f * scale);
            Place(_horizon, 0.5f, _portrait ? 0.24f : 0.33f, rect.width * 1.2f, rect.height * 0.14f);
            DrawMotion();
        }

        private void Update()
        {
            if (_horizon == null) return;
            if (_renderer != null && _renderer.ReduceMotion)
            {
                PositionSatellite();
                return;
            }
            _elapsed += Time.deltaTime;
            DrawMotion();
        }

        private void DrawMotion()
        {
            for (var i = 0; i < _asteroids.Length; i++)
            {
                _asteroids[i].anchoredPosition = new Vector2(Mathf.Sin(_elapsed * 0.12f + i) * 14f,
                    Mathf.Cos(_elapsed * 0.09f + i) * 8f);
                _asteroids[i].localRotation = Quaternion.Euler(0f, 0f, _elapsed * (i + 1) + i * 45f);
            }
            for (var i = 0; i < _comets.Length; i++)
            {
                var phase = Mathf.Repeat(_elapsed / (18f + i * 7f) + i * 0.55f, 1f);
                _comets[i].anchorMin = _comets[i].anchorMax = new Vector2(0.08f + phase * 0.78f, 0.61f + phase * 0.09f);
                _comets[i].anchoredPosition = Vector2.zero;
            }
            PositionSatellite();
            var colour = Tokens.Colors.Accent;
            colour.a = 0.25f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_elapsed * 3f), 3f);
            _light.color = colour;
        }

        private void PositionSatellite()
        {
            // Keep the pass below the pods; fit its whole footprint and a small sweep beside the actual title.
            var rect = (RectTransform)transform;
            var safe = _layout != null ? _layout.SafeArea : null;
            var topLeft = safe != null
                ? (Vector2)rect.InverseTransformPoint(safe.TransformPoint(new Vector2(safe.rect.xMin, safe.rect.yMax)))
                : new Vector2(rect.rect.xMin, rect.rect.yMax);
            _satellite.localScale = Vector3.one;
            var size = _satellite.rect.size;
            var centre = topLeft + new Vector2(_portrait ? 36f : 114f, -226f - 12f - size.y / 2f - 4f);
            var drift = 8f;
            var title = _renderer != null ? _renderer.TurnText : null;
            if (title != null && title.gameObject.activeInHierarchy)
            {
                title.GetWorldCorners(_titleCorners);
                var left = float.PositiveInfinity;
                var right = float.NegativeInfinity;
                foreach (var corner in _titleCorners)
                {
                    var point = rect.InverseTransformPoint(corner);
                    left = Mathf.Min(left, point.x);
                    right = Mathf.Max(right, point.x);
                }
                var reach = _satellite.rect.width / 2f + 8f + 12f;
                if (centre.x + reach > left && centre.x - reach < right)
                {
                    var gutter = left - 12f - rect.rect.xMin;
                    const float minimumDrift = 2f;
                    var scale = Mathf.Min(1f, (gutter - minimumDrift * 2f) / size.x);
                    _satellite.localScale = Vector3.one * scale;
                    size *= scale;
                    drift = Mathf.Clamp((gutter - size.x) / 2f, 0f, drift);
                    centre.x = rect.rect.xMin + size.x / 2f + drift;
                }
            }
            centre += new Vector2((Mathf.PingPong(_elapsed / 8f, 1f) * 2f - 1f) * drift, Mathf.Sin(_elapsed * 0.08f) * 4f);
            _satellite.anchoredPosition = centre - rect.rect.min;
        }
    }
}
