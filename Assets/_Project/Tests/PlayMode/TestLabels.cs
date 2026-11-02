using TMPro;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary>Reading what a control says, for tests that find buttons and panels by their label.</summary>
    public static class TestLabels
    {
        /// <summary>The text of the first <see cref="TMP_Text"/> under <paramref name="component"/>, or null when it has none.</summary>
        public static string LabelText(this Component component)
        {
            var text = component.GetComponentInChildren<TMP_Text>();
            return text != null ? text.text : null;
        }
    }
}
