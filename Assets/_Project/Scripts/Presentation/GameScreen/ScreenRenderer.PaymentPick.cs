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
        private const float PickFlight = 0.6f, PickHold = 0.9f, PickRise = 10f, PickWidth = 160f, PickHeight = 44f;

        /// <summary>The name of the "+N◆" in the air.</summary>
        internal const string PickValueName = "Pick value";

        private RectTransform _pickLayer;

        /// <summary>The layer the picked values fly on: right over the Ledger, so they stay in view when they land in it.</summary>
        private RectTransform PickLayer()
        {
            var parent = (RectTransform)tableArea.parent;
            if (_pickLayer == null) _pickLayer = Ui.Stretch(Ui.Rect("Payment picks", parent));
            _pickLayer.SetSiblingIndex(Mathf.Min(parent.childCount - 1, LedgerLayer.GetSiblingIndex() + 1));
            return _pickLayer;
        }

        /// <summary>
        /// After the screen is drawn: sends the value of every card <paramref name="screen"/> has picked that <paramref name="previous"/>
        /// had not, while the same viewer pays in both, to the Ledger row's total.
        /// </summary>
        private void PlayPickFlights(ScreenModel previous, ScreenModel screen)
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
                // Over the total's start, where the number it adds to is.
                var into = total.rectTransform;
                var at = into.TransformPoint(new Vector3(into.rect.xMin + Mathf.Min(into.rect.width / 2f, 90f), into.rect.center.y, 0f));
                RiseValue("+" + Crystals.Format(card.Definition.CashValue), at);
            }
        }

        /// <summary>A "+N◆" at <paramref name="at"/> (a world point) that rises a little and fades, gone once it has.</summary>
        private void RiseValue(string text, Vector3 at)
        {
            var label = Ui.Text(PickValueName, PickLayer(), boldFont, Tokens.Type.Lead, CardPalette.Crystal, TextAlignmentOptions.Center, text);
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var rect = label.rectTransform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(PickWidth, PickHeight);
            var group = label.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var move = !ReduceMotion;
            rect.position = at;
            var rise = rect.parent.TransformVector(Vector3.up * PickRise);
            var length = move ? PickFlight : PickHold;
            Tween.Custom(0f, 1f, length, k =>
            {
                if (label == null) return;
                if (move)
                {
                    rect.position = at + rise * (1f - (1f - k) * (1f - k));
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
