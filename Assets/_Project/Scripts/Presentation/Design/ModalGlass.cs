using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The shared in-game modal surface: rounded glass, outside shadow, sheen, lit top edge and rim.</summary>
    public static class ModalGlass
    {
        /// <summary>Adds the surface before the panel's content. Anchors keep it fitted when its panel resizes.</summary>
        public static void Add(RectTransform root, Color? endColour = null)
        {
            var reach = Surfaces.GlassShadowReach;
            var shadow = Ui.Panel("Glass shadow", root, Color.white, Surfaces.GlassShadow);
            Ui.Stretch(shadow.rectTransform, -reach, -reach, -reach, -reach);
            var glass = Ui.Panel("Glass", root, Color.white, Surfaces.LedgerGlass);
            glass.raycastTarget = true;
            Ui.Stretch(glass.rectTransform);
            var sheen = Ui.Panel("Glass sheen", root, CardPalette.WithAlpha(Color.white, 0.07f), Surfaces.GlassSheen);
            sheen.type = Image.Type.Simple;
            Ui.Stretch(sheen.rectTransform, Surfaces.LedgerGlassRadius, 2f, Surfaces.LedgerGlassRadius, 2f);
            var edge = Ui.Panel("Glass top edge", root, CardPalette.WithAlpha(Color.white, 0.8f), Surfaces.EdgeFade);
            edge.type = Image.Type.Simple;
            edge.rectTransform.anchorMin = new Vector2(0f, 1f);
            edge.rectTransform.anchorMax = Vector2.one;
            edge.rectTransform.pivot = new Vector2(0.5f, 1f);
            edge.rectTransform.offsetMin = new Vector2(Surfaces.LedgerGlassRadius, -1.5f);
            edge.rectTransform.offsetMax = new Vector2(-Surfaces.LedgerGlassRadius, 0f);
            var rim = Ui.Stretch(Ui.Rect("Glass rim", root)).gameObject.AddComponent<GlassSlateRim>();
            rim.EndColour = endColour ?? CardPalette.Action;
            rim.raycastTarget = false;
        }
    }
}
