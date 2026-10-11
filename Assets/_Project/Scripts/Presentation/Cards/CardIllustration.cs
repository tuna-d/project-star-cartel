using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// One card illustration, cover-fitted into its rectangle (never stretched) and drawn with <see cref="CardArtMesh"/>, so it
    /// fades into the card body. Its material is the card illustration shader: a slow drift of stars and a glint.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardIllustration : MaskableGraphic
    {
        private static readonly Dictionary<(CardArtPart, CardArtFade), CardArtMesh> Meshes = new Dictionary<(CardArtPart, CardArtFade), CardArtMesh>();
        private static readonly int MotionOffId = Shader.PropertyToID("_CardMotionOff");

        [SerializeField] private Sprite sprite;
        [SerializeField] private CardArtPart part;
        [SerializeField] private CardArtFade fade;

        /// <summary>
        /// Whether the stars drift and the glint sweeps. Off for Reduce Motion: the shader reads one global, so every card follows.
        /// </summary>
        public static bool MotionEnabled
        {
            get => Shader.GetGlobalFloat(MotionOffId) < 0.5f;
            set => Shader.SetGlobalFloat(MotionOffId, value ? 0f : 1f);
        }

        public Sprite Sprite => sprite;
        public CardArtPart Part => part;

        public override Texture mainTexture => sprite != null ? sprite.texture : null;

        public void Set(Sprite newSprite, CardArtPart newPart, CardArtFade newFade = CardArtFade.Standard)
        {
            sprite = newSprite;
            part = newPart;
            fade = newFade;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (sprite == null) return;

            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            if (!Meshes.TryGetValue((part, fade), out var mesh)) Meshes[(part, fade)] = mesh = CardArtMesh.Build(part, fade);

            var texture = sprite.texture;
            var area = sprite.textureRect;
            var cover = CardArtMesh.CoverUv(area.width / area.height, rect.width / rect.height, CardArtMesh.CropTop);
            var uvMin = new Vector2((area.x + cover.x * area.width) / texture.width, (area.y + cover.y * area.height) / texture.height);
            var uvSize = new Vector2(cover.width * area.width / texture.width, cover.height * area.height / texture.height);

            for (var i = 0; i < mesh.Points.Count; i++)
            {
                var point = mesh.Points[i];
                var position = new Vector2(rect.xMin + point.x * rect.width, rect.yMax - point.y * rect.height);
                var uv = new Vector2(uvMin.x + point.x * uvSize.x, uvMin.y + (1f - point.y) * uvSize.y);
                var tint = color;
                tint.a *= mesh.Alphas[i];
                vertices.AddVert(position, tint, uv);
            }
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
                vertices.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
