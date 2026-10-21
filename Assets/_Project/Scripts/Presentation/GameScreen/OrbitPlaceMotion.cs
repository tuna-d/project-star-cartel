using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The dashed circle of an empty system place turns slowly; Reduce Motion keeps it still.</summary>
    public sealed class OrbitPlaceMotion : MonoBehaviour
    {
        private ScreenRenderer _renderer;

        private void Awake() => _renderer = GetComponentInParent<ScreenRenderer>();

        private void Update()
        {
            if (_renderer == null || _renderer.ReduceMotion) return;
            transform.Rotate(0f, 0f, Time.deltaTime * 4f);
        }
    }
}
