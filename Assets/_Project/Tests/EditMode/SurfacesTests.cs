using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary><see cref="Surfaces"/>: the generated table, card back and glass panel textures are real surfaces, not flat fills, and stay small.</summary>
    public class SurfacesTests
    {
        private static int DistinctColours(Texture2D texture) => texture.GetPixels32().Select(p => (p.r << 24) | (p.g << 16) | (p.b << 8) | p.a).Distinct().Count();

        [Test]
        public void TableBackdrop_HasDepth_DarkerAtTheEdgesThanTheMiddle()
        {
            var texture = Surfaces.Table.texture;
            var centre = texture.GetPixel(texture.width / 2, texture.height / 2);
            var corner = texture.GetPixel(0, 0);
            Assert.Greater(centre.grayscale, corner.grayscale + 0.02f);
            Assert.Greater(DistinctColours(texture), 200);
        }

        [Test]
        public void TableStars_AreSparseSpecksOnATransparentTile()
        {
            var pixels = Surfaces.Stars.GetPixels32();
            var lit = pixels.Count(p => p.a > 0);
            Assert.Greater(lit, 40);
            Assert.Less(lit, pixels.Length / 20);
            Assert.AreEqual(TextureWrapMode.Repeat, Surfaces.Stars.wrapMode);
        }

        [Test]
        public void CardBack_IsPatternedWithARimAndRoundedCorners_AtTheCardsAspect()
        {
            var texture = Surfaces.CardBack.texture;
            Assert.AreEqual(200f / 280f, (float)texture.width / texture.height, 0.01f);
            Assert.Greater(DistinctColours(texture), 100);
            Assert.AreEqual(0f, texture.GetPixel(0, 0).a, 0.01f, "the corner is cut away");
            Assert.AreEqual(1f, texture.GetPixel(texture.width / 2, texture.height / 2).a, 0.01f);
        }

        [Test]
        public void Glass_IsSlicedWithItsRimBrighterThanItsInterior_AndSeeThrough()
        {
            var sprite = Surfaces.Glass;
            Assert.Greater(sprite.border.x, 0f);
            var texture = sprite.texture;
            var middle = texture.GetPixel(texture.width / 2, texture.height / 2);
            var rim = texture.GetPixel(texture.width / 2, 1);
            Assert.Greater(rim.a, middle.a);
            Assert.Less(middle.a, 1f);
            Assert.Greater(middle.a, 0.5f);
            Assert.AreEqual(0f, texture.GetPixel(0, 0).a, 0.01f, "the corner is cut away");
        }

        [Test]
        public void Surfaces_AreSmall_AndBuiltOnce()
        {
            Assert.LessOrEqual(Surfaces.Table.texture.width * Surfaces.Table.texture.height, 256 * 256);
            Assert.LessOrEqual(Surfaces.Stars.width * Surfaces.Stars.height, 256 * 256);
            Assert.LessOrEqual(Surfaces.CardBack.texture.width * Surfaces.CardBack.texture.height, 256 * 256);
            Assert.AreSame(Surfaces.Glass, Surfaces.Glass);
            Assert.AreSame(Surfaces.CardBack, Surfaces.CardBack);
        }
    }
}
