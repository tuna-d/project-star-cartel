using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// How one Card Definition looks: its display name, theme colour, rule texts and an optional icon. Generated per
    /// Card Definition id by Star Cartel → Cards → Generate Card Visuals; the texts may be edited by hand afterwards.
    /// </summary>
    [CreateAssetMenu(menuName = "Star Cartel/Card Visual", fileName = "CardVisual")]
    public sealed class CardVisual : ScriptableObject
    {
        [SerializeField] private string cardId;
        [SerializeField] private string displayName;
        [SerializeField] private Color themeColour = Color.white;
        [SerializeField, TextArea(2, 4)] private string ruleText;
        [SerializeField, TextArea(3, 8)] private string fullRuleText;
        [SerializeField] private Sprite icon;

        public string CardId => cardId;
        public string DisplayName => displayName;

        /// <summary>The card's Star System colour, or its category colour for cards outside the Star Systems.</summary>
        public Color ThemeColour => themeColour;

        /// <summary>The short rule text printed on the card.</summary>
        public string RuleText => ruleText;

        /// <summary>The rule text of the zoomed card.</summary>
        public string FullRuleText => fullRuleText;

        public Sprite Icon => icon;

        public void Initialise(string id, Color colour)
        {
            cardId = id;
            themeColour = colour;
        }

        public void Edit(string newDisplayName, string newRuleText, string newFullRuleText)
        {
            displayName = newDisplayName;
            ruleText = newRuleText;
            fullRuleText = newFullRuleText;
        }
    }
}
