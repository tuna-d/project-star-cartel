using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>Keeps the <see cref="Settings"/> in PlayerPrefs, so they last between runs of the game.</summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        /// <summary>Set before every key, so the settings never clash with other PlayerPrefs.</summary>
        private const string Prefix = "Settings.";

        public bool TryGet(string key, out string value)
        {
            value = PlayerPrefs.HasKey(Prefix + key) ? PlayerPrefs.GetString(Prefix + key) : null;
            return value != null;
        }

        public void Set(string key, string value) => PlayerPrefs.SetString(Prefix + key, value);

        public void Save() => PlayerPrefs.Save();
    }
}
