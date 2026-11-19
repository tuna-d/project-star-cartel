using System;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The single editable source of the Credits screen's attributions.</summary>
    [CreateAssetMenu(menuName = "Star Cartel/Credits", fileName = "Credits")]
    public sealed class CreditsData : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string section;
            public string item;
            [TextArea] public string authorOrSource;
            public string sourceUrl;
            [TextArea] public string licence;
        }

        public Entry[] entries = Array.Empty<Entry>();
    }
}
