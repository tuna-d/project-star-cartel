using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The shared countdown on END TURN for turns, payments and discards.</summary>
    public sealed class TurnTimerDisplay : MonoBehaviour
    {
        private RectTransform _area;
        private Image _ring;
        private TMP_Text _seconds;
        private int? _left;
        private TMP_Text _stamp;
        private CanvasGroup _stampAlpha;
        private int? _expirations;
        private float _stampUntil;

        public bool Warning => _left.HasValue && _left > 0 && _left < HotSeatSession.TurnTimerWarningSeconds;

        public static TurnTimerDisplay Build(Transform key, TMP_FontAsset font)
        {
            var display = key.gameObject.AddComponent<TurnTimerDisplay>();
            display._area = Ui.Rect("Turn timer", key);
            display._area.anchorMin = display._area.anchorMax = new Vector2(0f, 0.38f);
            display._area.sizeDelta = new Vector2(52f, 52f);
            display._area.anchoredPosition = new Vector2(-24f, 0f);
            var core = Ui.Panel("Core", display._area, Tokens.Colors.Surface, Surfaces.Disc);
            Ui.Stretch(core.rectTransform);
            var track = Ui.Panel("Track", display._area, Tokens.Colors.SurfaceRaised, Surfaces.Ring);
            Ui.Stretch(track.rectTransform);
            display._ring = Ui.Panel("Ring", display._area, Tokens.Colors.Accent, Surfaces.Ring);
            Ui.Stretch(display._ring.rectTransform);
            display._ring.type = Image.Type.Filled;
            display._ring.fillMethod = Image.FillMethod.Radial360;
            display._ring.fillOrigin = (int)Image.Origin360.Top;
            display._seconds = Ui.Text("Seconds", display._area, font, 18f, Tokens.Colors.Accent,
                TextAlignmentOptions.Center);
            Ui.Stretch(display._seconds.rectTransform);
            foreach (var graphic in display._area.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            var plate = Ui.Panel("Time up", key.parent, Tokens.Colors.Surface);
            plate.raycastTarget = false;
            plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            plate.rectTransform.sizeDelta = new Vector2(260f, 64f);
            plate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            var rim = plate.gameObject.AddComponent<Outline>();
            rim.effectColor = Tokens.Colors.Warning;
            rim.effectDistance = new Vector2(2f, -2f);
            display._stamp = Ui.Text("Label", plate.transform, font, 28f, Tokens.Colors.Warning,
                TextAlignmentOptions.Center, "TIME UP");
            Ui.Stretch(display._stamp.rectTransform);
            display._stamp.raycastTarget = false;
            display._stampAlpha = plate.gameObject.AddComponent<CanvasGroup>();
            display._stampAlpha.blocksRaycasts = false;
            plate.gameObject.SetActive(false);
            return display;
        }

        private void Update()
        {
            if (!_stampAlpha.gameObject.activeSelf) return;
            var left = _stampUntil - Time.unscaledTime;
            _stampAlpha.alpha = Mathf.Clamp01(left / 0.35f);
            if (left <= 0f) _stampAlpha.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_stampAlpha != null) Destroy(_stampAlpha.gameObject);
        }

        public void Show(ScreenModel screen)
        {
            if (_expirations.HasValue && screen.TurnTimerExpirations > _expirations.Value)
            {
                _stampUntil = Time.unscaledTime + 1.5f;
                _stampAlpha.alpha = 1f;
                _stampAlpha.gameObject.SetActive(true);
                _stampAlpha.transform.SetAsLastSibling();
            }
            _expirations = screen.TurnTimerExpirations;
            var previous = _left;
            _left = screen.TurnTimeLeft;
            // Placeholder tick: reuse the short UI hover cue until the final timer sound is supplied.
            if (Warning && previous.HasValue && previous != _left) AudioService.Play(SoundCue.ButtonHover);
            _area.gameObject.SetActive(_left.HasValue);
            if (!_left.HasValue) return;
            _seconds.text = _left.Value.ToString();
            if (_seconds.enableAutoSizing) _seconds.fontSizeMax = Tokens.Type.Scaled(Warning ? 24f : 18f);
            else _seconds.fontSize = Warning ? 24f : 18f;
            _ring.color = _seconds.color = Warning ? Tokens.Colors.Warning : Tokens.Colors.Accent;
            _ring.fillAmount = Mathf.Clamp01(_left.Value / Mathf.Max(1f, screen.TurnTimeLimit ?? _left.Value));
        }
    }
}
