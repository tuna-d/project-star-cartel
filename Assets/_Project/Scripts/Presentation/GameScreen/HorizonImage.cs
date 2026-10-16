using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Resolves replaceable art when the generated scene loads, without serializing transient sprites.</summary>
    public sealed class HorizonImage : MonoBehaviour
    {
        public string AssetName;
        private void Awake()
        {
            if (!string.IsNullOrEmpty(AssetName)) GetComponent<Image>().sprite = HorizonArt.Sprite(AssetName);
        }
    }
}
