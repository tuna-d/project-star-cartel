using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Picking a card of the Table to pay with shows its "+N◆" in the viewer's Ledger row: the value, whether the card was
    /// hovered first (mouse) or not (touch), rises beside "Selected x / owes y" and fades, always inside that row and never
    /// over a column heading. With Reduce Motion it appears there and fades without rising. The values lie over the Ledger and
    /// end themselves; they go at once when the viewer stops paying.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float PickRiseTime = 0.6f, PickHold = 0.9f, PickRise = 10f, PickGap = 12f, PickHeight = 44f;

        /// <summary>The name of the "+N◆" in the air.</summary>
        internal const string PickValueName = "Pick value";

        private RectTransform _pickLayer;

        /// <summary>The layer the picked values rise on: right over the Ledger, so they stay in view beside its total.</summary>
        private RectTransform PickLayer()
        {
            var parent = (RectTransform)tableArea.parent;
            if (_pickLayer == null) _pickLayer = Ui.Stretch(Ui.Rect("Payment picks", parent));
            _pickLayer.SetSiblingIndex(Mathf.Min(parent.childCount - 1, LedgerLayer.GetSiblingIndex() + 1));
            return _pickLayer;
        }

        /// <summary>
        /// After the screen is drawn: sends the value of every card <paramref name="screen"/> has picked that <paramref name="previous"/>
        /// had not, while the same viewer pays in both, rising beside the Ledger row's total.
        /// </summary>
        private void PlayPickRises(ScreenModel previous, ScreenModel screen)
        {
            if (!screen.ViewerPays)
            {
                if (_pickLayer != null) Ui.Clear(_pickLayer);
                return;
            }
            if (previous == null || !previous.ViewerPays || previous.Viewer != screen.Viewer || Ledger == null || Ledger.ViewerRow == null) return;
            var total = Ledger.ViewerRow.GetComponentsInChildren<TMP_Text>().FirstOrDefault(t => t.name == "Selected");
            if (total == null) return;
            var row = screen.Ledger.RowOf(screen.Viewer);
            foreach (var card in row.Chosen.Where(c => !previous.ChosenCards.Contains(c.InstanceId)))
            {
                RiseValue("+" + Crystals.Format(card.Definition.CashValue), total);
            }
        }

        /// <summary>
        /// A "+N◆" that rises a little and fades, gone once it has, beside <paramref name="total"/>: just after where its text
        /// ends, never on the text itself, and inside the box the text has.
        /// </summary>
        private void RiseValue(string text, TMP_Text total)
        {
            total.ForceMeshUpdate();
            var box = total.rectTransform;
            var glyphRight = total.textBounds.max.x;
            var room = box.rect.xMax - glyphRight;
            if (room <= 0f) return;
            var left = glyphRight + Mathf.Min(PickGap, room / 4f);
            var at = box.TransformPoint(new Vector3(left, box.rect.center.y, 0f));
            var right = box.TransformPoint(new Vector3(box.rect.xMax, box.rect.center.y, 0f));
            var label = Ui.Text(PickValueName, PickLayer(), boldFont, Tokens.Type.Lead, CardPalette.Crystal, TextAlignmentOptions.Left, text);
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var width = Mathf.Ceil(label.GetPreferredValues(text).x);
            var rect = label.rectTransform;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, PickHeight);
            var available = rect.parent.InverseTransformVector(right - at).x;
            rect.localScale = Vector3.one * Mathf.Min(1f, available / width);
            var group = label.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var move = !ReduceMotion;
            rect.position = at;
            var rise = rect.parent.TransformVector(Vector3.up * PickRise);
            var length = move ? PickRiseTime : PickHold;
            Tween.Custom(0f, 1f, length, k =>
            {
                if (label == null) return;
                if (move)
                {
                    rect.position = at + rise * CardReveal.Shape(k, reduceMotion: false);
                    group.alpha = 1f - Mathf.Clamp01((k - 0.5f) / 0.5f);
                }
                else group.alpha = 1f - Mathf.Clamp01((k - 0.4f) / 0.6f);
            }, Ease.Linear, useUnscaledTime: true).OnComplete(() =>
            {
                if (label != null) Destroy(label.gameObject);
            });
        }
    }
}
