using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A toggle of the Holo Arcade design system. Its box shows distinct hover, pressed and disabled tints (the
    /// <see cref="Tokens.Tint"/> of its colour), and while disabled the check mark and the label are faded as well. Built by <see cref="UiStyle"/>.
    /// </summary>
    public sealed class HoloToggle : Toggle
    {
        [SerializeField] private Graphic _label;

        internal void Setup(Graphic box, Graphic check, Graphic label)
        {
            _label = label;
            graphic = check;
            targetGraphic = box;
            transition = Transition.ColorTint;
            colors = Tokens.Tint(Tokens.Colors.SurfaceRaised);
            // Setting the colours fades the box from its white to the tint, which flashed it whenever the Settings
            // screen was built again (after a Display choice, say); the first tint is drawn at once instead.
            DoStateTransition(currentSelectionState, true);
        }

        /// <summary>The colour of the label, disabled or not.</summary>
        public static Color LabelColour(bool disabled) =>
            disabled ? Tokens.Colors.DisabledLabel(Tokens.Colors.Text) : Tokens.Colors.Text;

        /// <summary>The colour of the check mark, disabled or not.</summary>
        public static Color CheckColour(bool disabled) =>
            disabled ? Tokens.Colors.Disabled(Tokens.Colors.Accent) : Tokens.Colors.Accent;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            Apply(state);
        }

        private void Apply(SelectionState state)
        {
            if (_label != null) _label.color = LabelColour(state == SelectionState.Disabled);
            if (graphic != null) graphic.color = CheckColour(state == SelectionState.Disabled);
        }
    }

    /// <summary>
    /// A slider of the Holo Arcade design system. Its handle shows distinct hover, pressed and disabled tints (the
    /// <see cref="Tokens.Tint"/> of its colour), and while disabled the fill is faded as well. Built by <see cref="UiStyle"/>.
    /// </summary>
    public sealed class HoloSlider : Slider
    {
        internal void Setup(Graphic handle)
        {
            targetGraphic = handle;
            transition = Transition.ColorTint;
            colors = Tokens.Tint(Tokens.Colors.Text);
            DoStateTransition(currentSelectionState, true);
        }

        /// <summary>The colour of the fill, disabled or not.</summary>
        public static Color FillColour(bool disabled) =>
            disabled ? Tokens.Colors.Disabled(Tokens.Colors.Accent) : Tokens.Colors.Accent;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            Apply(state);
        }

        private void Apply(SelectionState state)
        {
            if (fillRect != null && fillRect.TryGetComponent<Graphic>(out var fill)) fill.color = FillColour(state == SelectionState.Disabled);
        }
    }
}
