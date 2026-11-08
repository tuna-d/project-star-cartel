using System.Collections.Generic;
using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The Tips setting: on by default, saved with the other settings, and a Reset that shows every Tip again.</summary>
    public class TipsSettingsTests
    {
        [Test]
        public void ByDefault_TipsAreOn_AndNoneHasBeenSeen()
        {
            var tips = new Settings().Tips;

            Assert.IsTrue(tips.On);
            foreach (Tip tip in System.Enum.GetValues(typeof(Tip))) Assert.IsFalse(tips.IsSeen(tip), tip.ToString());
        }

        [Test]
        public void LoadingFromAnEmptyStore_GivesTipsOnAndNoneSeen()
        {
            var tips = Settings.Load(new InMemorySettingsStore()).Tips;

            Assert.IsTrue(tips.On);
            Assert.IsFalse(tips.IsSeen(Tip.FirstPayment));
        }

        [Test]
        public void TipsTurnedOff_LoadBackOff()
        {
            var store = new InMemorySettingsStore();
            var settings = new Settings();
            settings.Tips.On = false;

            settings.Save(store);

            Assert.IsFalse(Settings.Load(store).Tips.On);
        }

        [Test]
        public void TipsSeen_LoadBackSeen_AndTheOthersStayUnseen()
        {
            var store = new InMemorySettingsStore();
            var settings = new Settings();
            settings.Tips.MarkSeen(Tip.DualPlanet);
            settings.Tips.MarkSeen(Tip.ShieldsWindow);

            settings.Save(store);
            var loaded = Settings.Load(store).Tips;

            Assert.IsTrue(loaded.IsSeen(Tip.DualPlanet));
            Assert.IsTrue(loaded.IsSeen(Tip.ShieldsWindow));
            Assert.IsFalse(loaded.IsSeen(Tip.FirstPayment));
        }

        [Test]
        public void AnUnreadableTipsSeenList_IsReadAsFarAsItMakesSense()
        {
            var store = new InMemorySettingsStore();
            store.Set("TipsSeen", "Nonsense,RoguePlanet,,");
            store.Set("TipsOn", "perhaps");

            var tips = Settings.Load(store).Tips;

            Assert.IsTrue(tips.IsSeen(Tip.RoguePlanet));
            Assert.IsFalse(tips.IsSeen(Tip.DualPlanet));
            Assert.IsTrue(tips.On, "An unreadable toggle keeps the default.");
        }

        [Test]
        public void ResetTips_ShowsEveryTipAgain_AndKeepsTheToggle()
        {
            var store = new InMemorySettingsStore();
            var settings = new Settings();
            settings.Tips.On = false;
            settings.Tips.MarkSeen(Tip.FirstPayment);
            settings.Tips.MarkSeen(Tip.MatchPoint);

            settings.Tips.Reset();
            settings.Save(store);
            var loaded = Settings.Load(store).Tips;

            Assert.IsFalse(loaded.IsSeen(Tip.FirstPayment));
            Assert.IsFalse(loaded.IsSeen(Tip.MatchPoint));
            Assert.IsFalse(loaded.On, "Reset tips only forgets what was shown; the toggle stays as it is.");
        }

        private sealed class InMemorySettingsStore : ISettingsStore
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public bool TryGet(string key, out string value) => _values.TryGetValue(key, out value);

            public void Set(string key, string value) => _values[key] = value;

            public void Save() { }
        }
    }
}
