using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The words of the speed-up hint shown during AI turns.</summary>
    public class SpeedUpHintTextTests
    {
        [Test]
        public void WithAKeyboard_NamesTheKey()
        {
            Assert.AreEqual("Hold SPACE to speed up", SpeedUpHint.Text("Space", touch: false));
        }

        [Test]
        public void OnATouchScreen_NamesNoKey()
        {
            Assert.AreEqual("Hold to speed up", SpeedUpHint.Text("Space", touch: true));
        }

        [Test]
        public void WithoutAKeyBinding_ItNamesNoKeyEither()
        {
            Assert.AreEqual("Hold to speed up", SpeedUpHint.Text("", touch: false));
            Assert.AreEqual("Hold to speed up", SpeedUpHint.Text(null, touch: false));
        }
    }
}
