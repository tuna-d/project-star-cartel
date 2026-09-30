using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>Every <see cref="CardVisual"/>, looked up by Card Definition id. Kept up to date by the generator.</summary>
    [CreateAssetMenu(menuName = "Star Cartel/Card Visual Library", fileName = "CardVisualLibrary")]
    public sealed class CardVisualLibrary : ScriptableObject
    {
        [SerializeField] private List<CardVisual> visuals = new List<CardVisual>();

        public IReadOnlyList<CardVisual> Visuals => visuals;

        /// <summary>The visual of the Card Definition <paramref name="cardId"/>, or null if there is none.</summary>
        public CardVisual Find(string cardId)
        {
            foreach (var visual in visuals)
                if (visual != null && visual.CardId == cardId) return visual;
            return null;
        }

        public void SetVisuals(IEnumerable<CardVisual> all)
        {
            visuals.Clear();
            visuals.AddRange(all);
        }
    }
}
