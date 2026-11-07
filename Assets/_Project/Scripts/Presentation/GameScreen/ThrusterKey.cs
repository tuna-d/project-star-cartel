using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The END TURN key: remaining plays, ready sweep and hand-limit refusal feedback.</summary>
    public sealed class ThrusterKey : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private ThrusterKeyGraphic face;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image[] pips;
        private TurnTimerDisplay _timer;
        private ScreenModel _screen;
        private bool _reduceMotion, _hover, _ready, _quiet = true;
        private float _refusedUntil;
        private float _tipUntil;
        private int _refusals;
        private string _lockReason;
        private string _tipReason;
        private RectTransform _lock;
        private RectTransform _tip;
        private float _tipWidth;

        /// <summary>How long a tap on the locked key keeps its tooltip open, as a touch screen has no hover.</summary>
        private const float TapTipSeconds = 2.5f;

        /// <summary>Whether the lock tooltip is showing: the key is locked and the pointer is over it, or it was just pressed.</summary>
        public bool ShowsLockTip => _tip != null && _tip.gameObject.activeSelf;

        public static void Build(Button button, TMP_FontAsset font)
        {
            var key = button.gameObject.AddComponent<ThrusterKey>();
            button.transition = Selectable.Transition.None;
            key.content = Ui.Stretch(Ui.Rect("Thruster", button.transform));
            key.face = Ui.Rect("Key", key.content, typeof(ThrusterKeyGraphic)).GetComponent<ThrusterKeyGraphic>();
            Ui.Stretch(key.face.rectTransform);
            key.face.raycastTarget = false;
            key.label = Ui.Text("Label", key.content, font, 18f, Tokens.Colors.Accent, TextAlignmentOptions.Center, "END TURN");
            key.label.enableAutoSizing = true;
            key.label.fontSizeMin = 12f;
            key.label.fontSizeMax = Tokens.Type.Scaled(18f);
            key.label.rectTransform.anchorMin = new Vector2(0.1f, 0.18f);
            key.label.rectTransform.anchorMax = new Vector2(0.78f, 0.58f);
            key.label.rectTransform.offsetMin = key.label.rectTransform.offsetMax = Vector2.zero;
            var plays = Ui.Stretch(Ui.Rect("Plays", key.content));
            key.pips = new Image[3];
            for (var i = 0; i < 3; i++)
            {
                var pip = key.pips[i] = Ui.Panel("Play", plays, Tokens.Colors.Accent);
                pip.rectTransform.anchorMin = new Vector2(0.57f + i * 0.14f, 0.66f);
                pip.rectTransform.anchorMax = new Vector2(0.68f + i * 0.14f, 0.70f);
                pip.rectTransform.offsetMin = pip.rectTransform.offsetMax = Vector2.zero;
            }
        }

        public void Show(ScreenModel screen, bool reduceMotion)
        {
            _reduceMotion = reduceMotion;
            _quiet = !(screen.CanEndTurn || screen.EndTurnBlocked);
            _ready = !_quiet && screen.PlaysLeft == 0;
            // Each refused press raises the screen's refusal count; timer refreshes and other redraws leave it alone.
            // A key shown for the first time only adopts the count, so a rebuilt screen does not replay an old refusal.
            var refused = _screen != null && screen.EndTurnRefusals > _refusals;
            _refusals = screen.EndTurnRefusals;
            if (!_quiet && screen.EndTurnBlocked && refused)
            {
                _refusedUntil = Time.unscaledTime + 0.45f;
                _tipUntil = Time.unscaledTime + TapTipSeconds;
            }
            if (_quiet || !screen.EndTurnBlocked) _refusedUntil = 0f;
            _screen = screen;
            _lockReason = _quiet ? null : screen.EndTurnLockReason;
            ShowLock();
            Paint();
        }

        public void ShowTimer(ScreenModel screen, bool reduceMotion)
        {
            _reduceMotion = reduceMotion;
            if (_timer == null) _timer = TurnTimerDisplay.Build(transform, label.font);
            _timer.Show(screen);
        }

        /// <summary>
        /// While End Turn is locked: a padlock on the key and, hovered (or just pressed, for a touch screen), a tooltip
        /// with the reason above it, with the key's left edge and width.
        /// </summary>
        private void ShowLock()
        {
            if (_lockReason == null)
            {
                if (_lock != null) _lock.gameObject.SetActive(false);
                if (_tip != null) _tip.gameObject.SetActive(false);
                return;
            }
            if (_lock == null)
            {
                _lock = LockGlyph.Create(content, Tokens.Colors.Warning, 14f);
                _lock.anchoredPosition = new Vector2(10f, 0f);
            }
            _lock.gameObject.SetActive(true);

            var width = ((RectTransform)transform).rect.width;
            if (_tip == null || _tipReason != _lockReason || !Mathf.Approximately(width, _tipWidth))
            {
                if (_tip != null) Destroy(_tip.gameObject);
                _tipWidth = width;
                _tipReason = _lockReason;
                _tip = LockTip.Create(transform, label.font, _lockReason, width);
                _tip.anchorMin = _tip.anchorMax = new Vector2(0f, 1f);
                _tip.pivot = new Vector2(0f, 0f);
                _tip.anchoredPosition = new Vector2(0f, 4f);
            }
            _tip.gameObject.SetActive(_hover || Time.unscaledTime < _tipUntil);
        }

        public void OnPointerEnter(PointerEventData eventData) => _hover = true;
        public void OnPointerExit(PointerEventData eventData) => _hover = false;

        private void Update()
        {
            if (face != null && _screen != null)
            {
                if (_lockReason != null) ShowLock();
                Paint();
            }
        }

        private void Paint()
        {
            var remaining = Mathf.Max(0f, _refusedUntil - Time.unscaledTime);
            var refused = remaining > 0f;
            content.anchoredPosition = !_reduceMotion && refused
                ? new Vector2(Mathf.Sin(remaining * 85f) * 7f * remaining / 0.45f, 0f) : Vector2.zero;
            var ink = _quiet ? (Color)new Color32(86, 98, 138, 255)
                : refused ? Tokens.Colors.Warning : Tokens.Colors.Accent;
            if (_timer != null && _timer.Warning)
                ink = _reduceMotion ? Tokens.Colors.Warning
                    : Color.Lerp(Tokens.Colors.Warning, Tokens.Colors.SurfaceRaised,
                        (1f + Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f)) * 0.25f);
            face.Draw(ink, _ready, !_quiet && _hover, refused, _quiet,
                _ready && !_reduceMotion ? Mathf.Repeat(Time.unscaledTime / 2.6f, 1f) : -1f);
            label.color = _ready && !refused ? Tokens.Colors.Background : ink;
            for (var i = 0; i < pips.Length; i++)
                pips[i].color = !_quiet && i < _screen.PlaysLeft ? ink : new Color32(42, 52, 86, 255);
        }

        private void OnDisable()
        {
            _hover = false;
            _refusedUntil = _tipUntil = 0f;
            if (_tip != null) _tip.gameObject.SetActive(false);
            if (content != null) content.anchoredPosition = Vector2.zero;
        }
    }
}
