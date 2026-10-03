using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The fonts and the rounded sprite a screen built in code draws with, for the pages screens share.</summary>
    public sealed class UiStyle
    {
        public TMP_FontAsset HeadingFont { get; }
        public TMP_FontAsset BodyFont { get; }
        public TMP_FontAsset BoldFont { get; }
        public Sprite RoundedSprite { get; }

        public UiStyle(TMP_FontAsset headingFont, TMP_FontAsset bodyFont, TMP_FontAsset boldFont, Sprite roundedSprite)
        {
            HeadingFont = headingFont;
            BodyFont = bodyFont;
            BoldFont = boldFont;
            RoundedSprite = roundedSprite;
        }
    }
}
