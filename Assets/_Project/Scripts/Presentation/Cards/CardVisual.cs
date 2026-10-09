using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// How one Card Definition looks: its display name, colours, rule texts and icon. Generated per Card Definition id
    /// by Star Cartel → Cards → Generate Card Visuals; the texts, colours and icon may be edited by hand afterwards.
    /// </summary>
    [CreateAssetMenu(menuName = "Star Cartel/Card Visual", fileName = "CardVisual")]
    public sealed class CardVisual : ScriptableObject
    {
        /// <summary>
        /// The card layout the colours and icon were made for; a visual from an older layout gets the current defaults
        /// when generated again. 3: Semantic palette, with Crystal gold separate from Cash Value badge colours.
        /// </summary>
        public const int CurrentLayout = 3;

        public const int SmallIconMaxSize = 64;

        [SerializeField] private string cardId;
        [SerializeField] private int layoutVersion;
        [SerializeField] private string displayName;
        [SerializeField] private Color themeColour = Color.white;
        [SerializeField] private List<Color> topBand = new List<Color>();
        [SerializeField] private List<Color> ribbon = new List<Color>();
        [SerializeField, TextArea(2, 4)] private string ruleText;
        [SerializeField, TextArea(3, 8)] private string fullRuleText;
        [SerializeField] private Sprite icon;
        [SerializeField] private Sprite smallIcon;
        [SerializeField] private Sprite illustration;
        [SerializeField] private Sprite secondIllustration;

        public string CardId => cardId;
        public int LayoutVersion => layoutVersion;

        /// <summary>Whether the colours and icon were made for the current card layout.</summary>
        public bool HasCurrentLayout => layoutVersion >= CurrentLayout;
        public string DisplayName => displayName;

        /// <summary>The card's Star System colour, or its category or action family colour for other cards.</summary>
        public Color ThemeColour => themeColour;

        public CardColours Colours => new CardColours(themeColour, topBand, ribbon);

        /// <summary>The short rule text printed on the card.</summary>
        public string RuleText => ruleText;

        /// <summary>The rule text of the zoomed card.</summary>
        public string FullRuleText => fullRuleText;

        /// <summary>A white icon, tinted by the card: an action card's own icon, or the Tax Levies' icon.</summary>
        public Sprite Icon => icon;

        /// <summary>Optional simplified icon for small views; otherwise the regular icon is used.</summary>
        public Sprite SmallIcon => smallIcon;

        /// <summary>
        /// The card's illustration: its own for a Star System, Rogue Planet, Universal Tax Levy or action card; the first
        /// Star System's for a Dual Planet or Regional Tax Levy. Null until the art exists; the card then shows its icon.
        /// </summary>
        public Sprite Illustration => illustration;

        /// <summary>The second Star System's illustration of a Dual Planet or Regional Tax Levy.</summary>
        public Sprite SecondIllustration => secondIllustration;

        public Sprite IconForSize(float pixels) => smallIcon != null && pixels <= SmallIconMaxSize ? smallIcon : icon;

        public void Initialise(string id) => cardId = id;

        public void Edit(string newDisplayName, string newRuleText, string newFullRuleText)
        {
            displayName = newDisplayName;
            ruleText = newRuleText;
            fullRuleText = newFullRuleText;
        }

        /// <summary>Links the illustrations (the second only for a Dual Planet and a Regional Tax Levy).</summary>
        public void EditArt(Sprite first, Sprite second = null)
        {
            illustration = first;
            secondIllustration = second;
        }

        /// <summary>Sets the colours and icon, made for the current card layout.</summary>
        public void EditLook(CardColours colours, Sprite newIcon, Sprite newSmallIcon = null)
        {
            themeColour = colours.Theme;
            topBand = new List<Color>(colours.TopBand);
            ribbon = new List<Color>(colours.Ribbon);
            icon = newIcon;
            smallIcon = newSmallIcon;
            layoutVersion = CurrentLayout;
        }
    }
}
