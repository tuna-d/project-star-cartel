using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    public class CrystalsTests
    {
        [Test]
        public void TmpAmountsUseTheNamedCutGemSpriteAndInheritTextColour()
        {
            Assert.AreEqual("5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", Crystals.Format(5));
        }

        [Test]
        public void GemFirstAmountsTintOnlyTheGem()
        {
            Assert.AreEqual("<color=#8C7BFF><sprite=\"CutGem\" name=\"cut-gem\" tint=1></color>4", Crystals.FormatGemFirst(4, "8C7BFF"));
        }

        [Test]
        public void PlainTextAmountsKeepTheSymbolAndAsciiFallbacks()
        {
            Assert.AreEqual("5◆", Crystals.FormatPlainText(5));
            Assert.AreEqual("5 Cr", Crystals.FormatPlainText(5, false));
        }

        [Test]
        public void ExistingCardTextUsesCutGemsWithoutChangingItsWordsOrAlreadyFormattedAmounts()
        {
            Assert.AreEqual("Pay 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> or 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.",
                Crystals.ToTmp("Pay 5 Cr or 2◆."));
            Assert.AreEqual(Crystals.Format(5), Crystals.ToTmp(Crystals.Format(5)));
            Assert.AreEqual("Crystal 5, Player 2", Crystals.ToTmp("Crystal 5, Player 2"));
        }
    }
}
