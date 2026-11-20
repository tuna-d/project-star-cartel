using PrimeTween;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The kinds of button the design system has.</summary>
    public enum ButtonKind
    {
        /// <summary>The choice that goes on: the accent colour.</summary>
        Primary,

        /// <summary>Any other choice: the raised surface colour.</summary>
        Secondary,

        /// <summary>A choice that leaves or destroys: red.</summary>
        Danger,

        /// <summary>A small button with a glyph instead of a word.</summary>
        Icon,

        /// <summary>A choice with a colour of its own, such as the Crystal gold of paying: the primary look in that colour.</summary>
        Tinted,

        /// <summary>A text-only choice with no fill: a low-key action such as Undo, greyed when it cannot be used.</summary>
        Quiet,

        /// <summary>A choice drawn as a thin frame in its colour on no fill, so it ranks under the filled button beside it.</summary>
        Outlined,
    }

    /// <summary>The looks a <see cref="HoloButton"/> has.</summary>
    public enum ButtonState
    {
        Normal,
        Hovered,
        Pressed,
        Disabled,
    }

    /// <summary>
    /// A button of the Holo Arcade design system. It shows distinct hover, pressed and disabled looks (fill, label and glow
    /// from the <see cref="Tokens"/>), sinks under the pointer when pressed and springs back with a short PrimeTween motion.
    /// A <see cref="Chosen"/> button (one of a row of options) wears the primary look. It plays a hover and a press sound through the <see cref="AudioService"/>. Built by <see cref="UiStyle"/>.
    /// </summary>
    public sealed class HoloButton : Button
    {
        [SerializeField] private ButtonKind _kind;
        [SerializeField] private Graphic _fill;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Outline _glow;
        private bool _chosen;
        private Graphic _frame;
        private Color? _chosenLabel;
        [SerializeField] private Color _tint = Tokens.Colors.Accent;
        private bool _sunk;
        private float _restY;
        private Tween _fillTween;
        private Tween _labelTween;
        private Tween _glowTween;
        private Tween _moveTween;

        /// <summary>How a button looks in a selection state: the fill and label colours, the opacity of the glow and whether it is sunk.</summary>
        public readonly struct Look
        {
            public readonly Color Fill;
            public readonly Color Label;
            public readonly float Glow;
            public readonly bool Sunk;

            public Look(Color fill, Color label, float glow, bool sunk)
            {
                Fill = fill;
                Label = label;
                Glow = glow;
                Sunk = sunk;
            }
        }

        public ButtonKind Kind => _kind;

        /// <summary>Whether the button is the picked one of a row of options, which gives it the primary look.</summary>
        public bool Chosen
        {
            get => _chosen;
            set
            {
                if (_chosen == value) return;
                _chosen = value;
                Apply(StateOf(currentSelectionState), true);
            }
        }

        /// <summary>The colour of a <see cref="ButtonKind.Tinted"/> button.</summary>
        public Color Tint => _tint;

        /// <summary>
        /// Sets the button up. <paramref name="interactable"/> is applied before the first look is drawn, so a disabled
        /// button is born disabled instead of fading to it from the enabled look, which showed as an enabled flash.
        /// <paramref name="chosenLabel"/> allows outlined choices with a dark fill to retain a readable accent label.
        /// </summary>
        internal void Setup(ButtonKind kind, Graphic fill, TMP_Text label, Color? tint = null, bool interactable = true, Color? chosenLabel = null)
        {
            _chosenLabel = chosenLabel;
            _kind = kind;
            if (tint != null) _tint = tint.Value;
            _fill = fill;
            _label = label;
            _glow = fill.gameObject.AddComponent<Outline>();
            _glow.effectDistance = new Vector2(Tokens.Glow.Distance, -Tokens.Glow.Distance);
            _glow.useGraphicAlpha = false;
            targetGraphic = fill;
            transition = Transition.None;
            base.interactable = interactable;
            Apply(StateOf(currentSelectionState), true);
        }

        /// <summary>The frame an <see cref="ButtonKind.Outlined"/> button draws over its fill, recoloured with its state.</summary>
        internal void SetFrame(Graphic frame)
        {
            _frame = frame;
            _frame.color = FrameFor(StateOf(currentSelectionState));
        }

        /// <summary>The look of the button in <paramref name="state"/>.</summary>
        public Look LookFor(ButtonState state)
        {
            var (fill, label, _) = Base();
            if (_kind == ButtonKind.Quiet || _kind == ButtonKind.Outlined) return LightLook(state, label);
            switch (state)
            {
                case ButtonState.Hovered:
                    return new Look(Tokens.Colors.Hovered(fill), label, Tokens.Glow.Hover, false);
                case ButtonState.Pressed:
                    return new Look(Tokens.Colors.Pressed(fill), label, Tokens.Glow.Pressed, true);
                case ButtonState.Disabled:
                    var disabledLabel = _kind == ButtonKind.Icon
                        ? CardPalette.WithAlpha(Tokens.Colors.TextMuted, Tokens.Colors.DisabledLabelAlpha)
                        : Tokens.Colors.DisabledButtonLabel;
                    return new Look(Tokens.Colors.Disabled(fill), disabledLabel, Tokens.Glow.Rest, false);
                default:
                    return new Look(fill, label, Tokens.Glow.Rest, false);
            }
        }

        /// <summary>The colour of the frame of an <see cref="ButtonKind.Outlined"/> button in <paramref name="state"/>.</summary>
        public Color FrameFor(ButtonState state) => state == ButtonState.Disabled ? CardPalette.WithAlpha(_tint, 0.3f) : _tint;

        private static readonly Color QuietDisabledLabel = CardPalette.Hex("#4A5370");

        /// <summary>The looks of a button with no fill of its own: a faint wash under the pointer, the label dimmed when disabled.</summary>
        private Look LightLook(ButtonState state, Color label)
        {
            var wash = _kind == ButtonKind.Outlined ? _tint : Color.white;
            var none = CardPalette.WithAlpha(wash, 0f);
            switch (state)
            {
                case ButtonState.Hovered: return new Look(CardPalette.WithAlpha(wash, 0.12f), label, 0f, false);
                case ButtonState.Pressed: return new Look(CardPalette.WithAlpha(wash, 0.2f), label, 0f, true);
                case ButtonState.Disabled:
                    return new Look(none, _kind == ButtonKind.Outlined ? CardPalette.WithAlpha(_tint, Tokens.Colors.DisabledButtonLabelAlpha) : QuietDisabledLabel, 0f, false);
                default: return new Look(none, label, 0f, false);
            }
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsActive() && interactable) AudioService.Play(Feedback.ForButton(ButtonInteraction.Hover));
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (IsActive() && interactable && eventData.button == PointerEventData.InputButton.Left) AudioService.Play(Feedback.ForButton(ButtonInteraction.Press));
        }

        protected override void DoStateTransition(SelectionState state, bool instant) => Apply(StateOf(state), instant);

        private static ButtonState StateOf(SelectionState state)
        {
            switch (state)
            {
                case SelectionState.Highlighted: return ButtonState.Hovered;
                case SelectionState.Pressed: return ButtonState.Pressed;
                case SelectionState.Disabled: return ButtonState.Disabled;
                default: return ButtonState.Normal;
            }
        }

        private (Color fill, Color label, Color glow) Base()
        {
            if (_chosen) return (Tokens.Colors.Accent, _chosenLabel ?? Tokens.Colors.Background, Tokens.Colors.Accent);
            switch (_kind)
            {
                case ButtonKind.Primary: return (Tokens.Colors.Accent, Tokens.Colors.Background, Tokens.Colors.Accent);
                case ButtonKind.Tinted: return (_tint, Tokens.Colors.Background, _tint);
                case ButtonKind.Quiet: return (CardPalette.WithAlpha(Color.white, 0f), Tokens.Colors.Text, Color.clear);
                case ButtonKind.Outlined: return (CardPalette.WithAlpha(_tint, 0f), _tint, Color.clear);
                case ButtonKind.Danger: return (Tokens.Colors.Danger, Tokens.Colors.Text, Tokens.Colors.Danger);
                case ButtonKind.Icon: return (Tokens.Colors.SurfaceRaised, Tokens.Colors.Accent, Tokens.Colors.Accent);
                default: return (Tokens.Colors.SurfaceRaised, Tokens.Colors.Text, Tokens.Colors.Accent);
            }
        }

        private void Apply(ButtonState state, bool instant)
        {
            if (_fill == null) return;
            var look = LookFor(state);
            var glow = CardPalette.WithAlpha(Base().glow, look.Glow);
            if (_frame != null) _frame.color = FrameFor(state);
            var rect = (RectTransform)transform;

            if (look.Sunk && !_sunk)
            {
                _sunk = true;
                _restY = rect.anchoredPosition.y;
            }
            var settle = _sunk && !look.Sunk;
            if (settle) _sunk = false;
            // A button sinks from under a pointer on its top edge. Its hit area keeps that edge while it is down, so releasing
            // there is still a click and not a release outside the button.
            _fill.raycastPadding = _sunk ? new Vector4(0f, 0f, 0f, -Tokens.Motion.PressDepth) : Vector4.zero;
            var targetY = _restY - (look.Sunk ? Tokens.Motion.PressDepth : 0f);

            // Hover/selection changes recolour the button without interrupting its spring back.
            Stop(stopMotion: look.Sunk || settle);
            if (instant || !Application.isPlaying || !isActiveAndEnabled)
            {
                _fill.color = look.Fill;
                _label.color = look.Label;
                _glow.effectColor = glow;
                if (look.Sunk || settle) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, targetY);
                return;
            }

            // A tween to the value a graphic already has only draws a PrimeTween warning, so it is left out.
            if (_fill.color != look.Fill) _fillTween = Tween.Color(_fill, look.Fill, Tokens.Motion.FadeDuration, useUnscaledTime: true);
            if (_label.color != look.Label) _labelTween = Tween.Color(_label, look.Label, Tokens.Motion.FadeDuration, useUnscaledTime: true);
            if (_glow.effectColor != glow) _glowTween = Tween.Color(_glow, glow, Tokens.Motion.FadeDuration, useUnscaledTime: true);
            if (look.Sunk && !Mathf.Approximately(rect.anchoredPosition.y, targetY)) _moveTween = Tween.UIAnchoredPositionY(rect, targetY, Tokens.Motion.PressDuration, Ease.OutCubic, useUnscaledTime: true);
            else if (settle && !Mathf.Approximately(rect.anchoredPosition.y, targetY)) _moveTween = Tween.UIAnchoredPositionY(rect, targetY, Tokens.Motion.ReleaseDuration, Ease.OutBack, useUnscaledTime: true);
        }

        private void Stop(bool stopMotion = true)
        {
            if (_fillTween.isAlive) _fillTween.Stop();
            if (_labelTween.isAlive) _labelTween.Stop();
            if (_glowTween.isAlive) _glowTween.Stop();
            if (stopMotion && _moveTween.isAlive) _moveTween.Stop();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Stop();
            if (!_sunk) return;
            _sunk = false;
            if (_fill != null) _fill.raycastPadding = Vector4.zero;
            var rect = (RectTransform)transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, _restY);
        }
    }
}
