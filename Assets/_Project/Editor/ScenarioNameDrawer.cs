using System.Linq;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>Shows a <see cref="ScenarioNameAttribute"/> field as a list of the named scenarios, plus "None".</summary>
    [CustomPropertyDrawer(typeof(ScenarioNameAttribute))]
    public sealed class ScenarioNameDrawer : PropertyDrawer
    {
        private const string None = "None (shuffled deck)";

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var names = Scenarios.All.Select(s => s.Name).ToList();
            var options = new[] { None }.Concat(names).ToArray();
            var index = names.IndexOf(property.stringValue) + 1;

            EditorGUI.BeginProperty(position, label, property);
            var chosen = EditorGUI.Popup(position, label.text, index, options);
            if (chosen != index) property.stringValue = chosen == 0 ? "" : names[chosen - 1];
            EditorGUI.EndProperty();
        }
    }
}
