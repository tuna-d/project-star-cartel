using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A scrollable design-system panel whose attributions come only from the credits asset.</summary>
    public sealed class CreditsPanel
    {
        private readonly UiStyle _style;
        private readonly CreditsData _data;
        private readonly Action _close;
        private readonly Action<string> _openUrl;

        public CreditsPanel(UiStyle style, CreditsData data, Action close, Action<string> openUrl = null)
        {
            _style = style;
            _data = data;
            _close = close;
            _openUrl = openUrl ?? Application.OpenURL;
        }

        public void Build(RectTransform parent)
        {
            Ui.Backdrop(parent);
            var width = Mathf.Min(1120f, parent.rect.width - 64f);
            var height = Mathf.Min(880f, parent.rect.height - 48f);
            var panel = _style.CentredPanel("Credits", parent, width, height);
            var title = _style.Heading("Heading", panel, "CREDITS");
            Ui.Place(title.rectTransform, Tokens.Space.Xxxl, 32f, width - 160f, 60f);
            var close = _style.IconButton(panel, "X", () => _close());
            close.name = "Close";
            Ui.Place((RectTransform)close.transform, width - 96f, 32f, 56f, 56f);

            var viewport = Ui.Stretch(Ui.Rect("Viewport", panel, typeof(Image), typeof(RectMask2D)), 40f, 112f, 40f, 40f);
            viewport.GetComponent<Image>().color = Color.clear;
            var content = Ui.Rect("Entries", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var top = 0f;
            string section = null;
            if (_data != null)
            {
                foreach (var entry in _data.entries)
                {
                    if (entry.section != section)
                    {
                        section = entry.section;
                        var heading = _style.SectionLabel("Section", content, section);
                        Ui.Place(heading.rectTransform, 0f, top, width - 80f, 40f);
                        top += 56f;
                    }
                    var item = _style.Heading("Item", content, entry.item, Tokens.Type.Subheading, colour: Tokens.Colors.Text);
                    Ui.Place(item.rectTransform, 0f, top, width - 80f, 44f);
                    top += 48f;
                    top = string.IsNullOrEmpty(entry.sourceUrl)
                        ? AddText(content, "Source", entry.authorOrSource, width - 80f, top)
                        : AddLink(content, entry, width - 80f, top);
                    if (!string.IsNullOrEmpty(entry.licence))
                        top = AddText(content, "Licence", entry.licence, width - 80f, top);
                    top += Tokens.Space.Xl;
                }
            }
            content.sizeDelta = new Vector2(0f, top);
            scroll.verticalNormalizedPosition = 1f;
        }

        private float AddLink(RectTransform parent, CreditsData.Entry entry, float width, float top)
        {
            var link = _style.QuietButton(parent, entry.authorOrSource, () => _openUrl(entry.sourceUrl));
            var label = link.GetComponentInChildren<TMP_Text>();
            var preferred = label.GetPreferredValues(entry.authorOrSource);
            var height = preferred.y + 2f * Tokens.Space.S;
            Ui.Place((RectTransform)link.transform, 0f, top, Mathf.Min(width, preferred.x + 2f * Tokens.Space.S), height);
            return top + height + Tokens.Space.S;
        }

        private float AddText(RectTransform parent, string name, string value, float width, float top)
        {
            var label = _style.Body(name, parent, value, alignment: TextAlignmentOptions.TopLeft);
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            var height = label.GetPreferredValues(value, width, Mathf.Infinity).y;
            Ui.Place(label.rectTransform, 0f, top, width, height);
            return top + height + Tokens.Space.S;
        }
    }
}
