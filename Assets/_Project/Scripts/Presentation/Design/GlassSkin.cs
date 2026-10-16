using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Gives the <see cref="Image"/> it sits on the glass panel sprite when the scene starts. The sprite is generated in
    /// code, so a scene built in the Editor cannot keep it; this component puts it on at runtime.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class GlassSkin : MonoBehaviour
    {
        private void Awake()
        {
            var image = GetComponent<Image>();
            image.sprite = Surfaces.Glass;
            image.type = Image.Type.Sliced;
        }
    }
}
