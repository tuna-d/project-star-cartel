using System.Collections.Generic;
using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The player's settings: their defaults, and saving them to a store and loading them back.</summary>
    public class SettingsTests
    {
        [Test]
        public void ActionSummary_DefaultsToOn_EvenWithTipsOffInAnOlderSave()
        {
            var store = new InMemorySettingsStore();
            store.Set("TipsOn", "False");

            var loaded = Settings.Load(store);
            Assert.IsTrue(new Settings().ActionSummaryOn);
            Assert.IsTrue(loaded.ActionSummaryOn);
            Assert.IsFalse(loaded.Tips.On);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ActionSummary_LoadsBackAsSaved(bool on)
        {
            var store = new InMemorySettingsStore();
            new Settings { ActionSummaryOn = !on }.Save(store);
            var settings = Settings.Load(store);

            settings.ActionSummaryOn = on;
            settings.Save(store);

            Assert.AreEqual(on, Settings.Load(store).ActionSummaryOn);
        }

        [Test]
        public void ByDefault_ThePlayerNameIsBlank()
        {
            Assert.AreEqual("", new Settings().PlayerName);
        }

        [Test]
        public void LoadingFromAnEmptyStore_GivesTheDefaults()
        {
            Assert.AreEqual("", Settings.Load(new InMemorySettingsStore()).PlayerName);
        }

        [Test]
        public void SavedSettings_LoadBackTheSame()
        {
            var store = new InMemorySettingsStore();

            new Settings { PlayerName = "Ada" }.Save(store);

            Assert.AreEqual("Ada", Settings.Load(store).PlayerName);
            Assert.AreEqual(1, store.Saves, "Saving writes the store out once.");
        }

        [Test]
        public void ByDefault_AutoEndTurnIsOn()
        {
            Assert.IsTrue(new Settings().AutoEndTurn);
            Assert.IsTrue(Settings.Load(new InMemorySettingsStore()).AutoEndTurn);
        }

        [Test]
        public void AutoEndTurn_TurnedOff_LoadsBackOff()
        {
            var store = new InMemorySettingsStore();

            new Settings { AutoEndTurn = false }.Save(store);

            Assert.IsFalse(Settings.Load(store).AutoEndTurn);
        }

        [Test]
        public void AnUnreadableAutoEndTurn_LoadsAsTheDefault()
        {
            var store = new InMemorySettingsStore();
            store.Set("AutoEndTurn", "maybe");

            Assert.IsTrue(Settings.Load(store).AutoEndTurn);
        }

        [Test]
        public void ByDefault_AISpeedIsNormal()
        {
            Assert.AreEqual(AISpeed.Normal, new Settings().AISpeed);
            Assert.AreEqual(AISpeed.Normal, Settings.Load(new InMemorySettingsStore()).AISpeed);
        }

        [Test]
        public void AISpeed_LoadsBackAsSaved()
        {
            var store = new InMemorySettingsStore();

            new Settings { AISpeed = AISpeed.Slow }.Save(store);

            Assert.AreEqual(AISpeed.Slow, Settings.Load(store).AISpeed);
        }

        [Test]
        public void AnUnreadableAISpeed_LoadsAsTheDefault()
        {
            var store = new InMemorySettingsStore();
            store.Set("AISpeed", "Ludicrous");

            Assert.AreEqual(AISpeed.Normal, Settings.Load(store).AISpeed);
        }

        [Test]
        public void AtNormalAISpeed_AnAIPlayerWaitsTwiceV03sDelayBeforeEachStep()
        {
            const float v03StepDelay = 0.6f;

            Assert.AreEqual(2 * v03StepDelay, new Settings().AIStepDelay, 0.001f);
        }

        [Test]
        public void SlowAISpeed_WaitsLonger_AndFastShorter_ThanNormal()
        {
            var slow = new Settings { AISpeed = AISpeed.Slow }.AIStepDelay;
            var normal = new Settings { AISpeed = AISpeed.Normal }.AIStepDelay;
            var fast = new Settings { AISpeed = AISpeed.Fast }.AIStepDelay;

            Assert.Greater(slow, normal);
            Assert.Greater(normal, fast);
            Assert.Greater(fast, 0f, "Even at Fast an AI Player's move can be followed.");
            Assert.AreEqual(2f, slow, 0.001f);
            Assert.AreEqual(0.5f, fast, 0.001f);
        }

        [Test]
        public void ByDefault_TheGameIsFullscreen_AtTheScreensOwnResolution()
        {
            foreach (var settings in new[] { new Settings(), Settings.Load(new InMemorySettingsStore()) })
            {
                Assert.AreEqual(DisplayMode.Fullscreen, settings.DisplayMode);
                Assert.IsNull(settings.Resolution, "No resolution chosen: the game keeps the one it starts at.");
            }
        }

        [Test]
        public void DisplayModeAndResolution_LoadBackAsSaved()
        {
            var store = new InMemorySettingsStore();

            new Settings { DisplayMode = DisplayMode.Windowed, Resolution = new DisplayResolution(1600, 900) }.Save(store);

            var loaded = Settings.Load(store);
            Assert.AreEqual(DisplayMode.Windowed, loaded.DisplayMode);
            Assert.AreEqual(new DisplayResolution(1600, 900), loaded.Resolution);
        }

        [Test]
        public void NoResolutionChosen_LoadsBackAsNone()
        {
            var store = new InMemorySettingsStore();
            new Settings { Resolution = new DisplayResolution(1600, 900) }.Save(store);

            new Settings().Save(store);

            Assert.IsNull(Settings.Load(store).Resolution);
        }

        [Test]
        public void AnUnreadableDisplayModeOrResolution_LoadsAsTheDefault()
        {
            var store = new InMemorySettingsStore();
            store.Set("DisplayMode", "Hologram");
            store.Set("Resolution", "wide");

            var loaded = Settings.Load(store);

            Assert.AreEqual(DisplayMode.Fullscreen, loaded.DisplayMode);
            Assert.IsNull(loaded.Resolution);
        }

        [Test]
        public void AResolutionThatIsNotPositive_LoadsAsNone()
        {
            var store = new InMemorySettingsStore();
            store.Set("Resolution", "0x1080");

            Assert.IsNull(Settings.Load(store).Resolution);
        }

        [Test]
        public void ADisplayResolution_ReadsAsWidthByHeight()
        {
            Assert.AreEqual("1920 × 1080", new DisplayResolution(1920, 1080).ToString());
        }

        [Test]
        public void ResolutionChoices_AreTheScreensResolutionsOnceEach_FromSmallest()
        {
            var available = new[]
            {
                new DisplayResolution(1920, 1080), new DisplayResolution(1280, 720), new DisplayResolution(1920, 1080),
                new DisplayResolution(1600, 900), new DisplayResolution(1920, 1200),
            };

            CollectionAssert.AreEqual(
                new[] { new DisplayResolution(1280, 720), new DisplayResolution(1600, 900), new DisplayResolution(1920, 1080), new DisplayResolution(1920, 1200) },
                Settings.ResolutionChoices(available));
        }

        [Test]
        public void WindowedChoices_FitInsideTheWorkAreaWithRoomForTheFrame()
        {
            var workArea = new DisplayResolution(1920, 1040);
            var frame = new DisplayResolution(16, 40);
            var available = new[] { new DisplayResolution(1280, 720), new DisplayResolution(1904, 1000),
                new DisplayResolution(1905, 1000), new DisplayResolution(1904, 1001), new DisplayResolution(1920, 1080),
                new DisplayResolution(1280, 720) };
            CollectionAssert.AreEqual(new[] { new DisplayResolution(1280, 720), new DisplayResolution(1904, 1000) },
                Settings.ResolutionChoices(available, new DisplayResolution(workArea.Width - frame.Width, workArea.Height - frame.Height)));
        }

        [Test]
        public void Fullscreen_AlwaysSelectsNativeDespiteASavedWindowSize()
        {
            var native = new DisplayResolution(1920, 1080);
            var settings = new Settings { Resolution = new DisplayResolution(2560, 1440) };
            Assert.AreEqual(native, settings.DisplayResolutionFor(native, new DisplayResolution(1280, 720),
                new[] { new DisplayResolution(1600, 900) }, new DisplayResolution(1904, 1000)));
        }

        [Test]
        public void SwitchingToFullscreenAndBack_RestoresTheSavedWindowSize()
        {
            var store = new InMemorySettingsStore();
            var native = new DisplayResolution(1920, 1080);
            var clientArea = new DisplayResolution(1904, 1000);
            var saved = new DisplayResolution(1600, 900);
            var choices = new[] { new DisplayResolution(1280, 720), saved };
            var settings = new Settings { DisplayMode = DisplayMode.Windowed, Resolution = saved };

            settings.DisplayMode = DisplayMode.Fullscreen;
            Assert.AreEqual(native, settings.DisplayResolutionFor(native, saved, choices, clientArea));
            settings.Save(store);

            settings = Settings.Load(store);
            Assert.AreEqual(DisplayMode.Fullscreen, settings.DisplayMode);
            Assert.AreEqual(saved, settings.Resolution);
            settings.DisplayMode = DisplayMode.Windowed;
            Assert.AreEqual(saved, settings.DisplayResolutionFor(native, native, choices, clientArea));
        }

        [Test]
        public void WindowedResolution_FallsBackToAFittingSizeWhenSavedAndCurrentAreTooLarge()
        {
            var native = new DisplayResolution(1920, 1080);
            var settings = new Settings { DisplayMode = DisplayMode.Windowed, Resolution = new DisplayResolution(1600, 1024) };
            var fitting = new DisplayResolution(1600, 900);
            var choices = new[] { fitting, new DisplayResolution(1920, 1000) };

            Assert.AreEqual(fitting, settings.DisplayResolutionFor(native, native, choices, new DisplayResolution(1904, 1000)));
        }

        [Test]
        public void StepResolution_ChoosesTheNextOrPreviousChoice_FromTheResolutionShowing()
        {
            var choices = new[] { new DisplayResolution(1280, 720), new DisplayResolution(1600, 900), new DisplayResolution(1920, 1080) };
            var settings = new Settings();

            settings.StepResolution(choices, new DisplayResolution(1600, 900), 1);
            Assert.AreEqual(new DisplayResolution(1920, 1080), settings.Resolution, "Without a chosen one, it steps from the current resolution.");

            settings.StepResolution(choices, new DisplayResolution(1600, 900), -1);
            Assert.AreEqual(new DisplayResolution(1280, 720), settings.Resolution, "After a resize, stepping starts from the current size.");
        }

        [Test]
        public void StepResolution_WrapsAround()
        {
            var choices = new[] { new DisplayResolution(1280, 720), new DisplayResolution(1920, 1080) };
            var settings = new Settings { Resolution = new DisplayResolution(1920, 1080) };

            settings.StepResolution(choices, new DisplayResolution(1920, 1080), 1);
            Assert.AreEqual(new DisplayResolution(1280, 720), settings.Resolution);

            settings.StepResolution(choices, new DisplayResolution(1280, 720), -1);
            Assert.AreEqual(new DisplayResolution(1920, 1080), settings.Resolution);
        }

        [Test]
        public void StepResolution_FromAResolutionThatIsNoChoice_StartsAtTheNearestEnd()
        {
            var choices = new[] { new DisplayResolution(1280, 720), new DisplayResolution(1920, 1080) };
            var settings = new Settings();

            settings.StepResolution(choices, new DisplayResolution(1366, 768), 1);
            Assert.AreEqual(new DisplayResolution(1280, 720), settings.Resolution);

            settings.Resolution = null;
            settings.StepResolution(choices, new DisplayResolution(1366, 768), -1);
            Assert.AreEqual(new DisplayResolution(1920, 1080), settings.Resolution);
        }

        [Test]
        public void StepResolution_WithoutChoices_ChangesNothing()
        {
            var settings = new Settings();

            settings.StepResolution(new DisplayResolution[0], new DisplayResolution(1920, 1080), 1);

            Assert.IsNull(settings.Resolution);
        }

        [Test]
        public void PrefilledNames_PutThePlayerNameInTheFirstHumanPlayerSeat()
        {
            var settings = new Settings { PlayerName = "Ada" };
            var seats = new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer };

            CollectionAssert.AreEqual(new[] { null, "Ada", null }, settings.PrefilledNames(seats));
        }

        [Test]
        public void PrefilledNames_AreEmpty_WithoutAHumanPlayerSeat()
        {
            var settings = new Settings { PlayerName = "Ada" };

            CollectionAssert.AreEqual(new string[] { null, null }, settings.PrefilledNames(new[] { SeatKind.AIPlayer, SeatKind.AIPlayer }));
        }

        [Test]
        public void RememberPlayerName_TakesTheFirstHumanPlayersName()
        {
            var settings = new Settings();
            var seats = new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer };

            settings.RememberPlayerName(new GameSetup(3, new[] { "Ziggy", " Ada ", "Grace" }, seats: seats));

            Assert.AreEqual("Ada", settings.PlayerName);
        }

        [Test]
        public void RememberPlayerName_ForgetsTheName_WhenTheSeatKeptItsDefaultName()
        {
            var settings = new Settings { PlayerName = "Ada" };

            settings.RememberPlayerName(new GameSetup(2, new[] { "  " }));

            Assert.AreEqual("", settings.PlayerName, "\"Player 1\" is the default, not a name to prefill.");
        }

        [Test]
        public void RememberPlayerName_KeepsTheName_WithoutAHumanPlayer()
        {
            var settings = new Settings { PlayerName = "Ada" };

            settings.RememberPlayerName(new GameSetup(2, aiPlayersOnly: true));

            Assert.AreEqual("Ada", settings.PlayerName);
        }

        [Test]
        public void ByDefault_MusicVolumeIs60AndSoundVolumeIs80()
        {
            var settings = new Settings();
            Assert.AreEqual(60, settings.MusicVolume);
            Assert.AreEqual(80, settings.SoundVolume);

            var loaded = Settings.Load(new InMemorySettingsStore());
            Assert.AreEqual(60, loaded.MusicVolume);
            Assert.AreEqual(80, loaded.SoundVolume);
        }

        [Test]
        public void Volumes_LoadBackAsSaved()
        {
            var store = new InMemorySettingsStore();

            new Settings { MusicVolume = 25, SoundVolume = 100 }.Save(store);

            var loaded = Settings.Load(store);
            Assert.AreEqual(25, loaded.MusicVolume);
            Assert.AreEqual(100, loaded.SoundVolume);
        }

        [Test]
        public void Volumes_AreWholePercentagesFromZeroTo100()
        {
            var settings = new Settings { MusicVolume = 140, SoundVolume = -5 };

            Assert.AreEqual(100, settings.MusicVolume, "Above 100 stops at 100.");
            Assert.AreEqual(0, settings.SoundVolume, "Below 0 stops at 0.");
        }

        [Test]
        public void AnUnreadableVolume_LoadsAsTheDefault_AndAnOutOfRangeOneIsClamped()
        {
            var store = new InMemorySettingsStore();
            store.Set("MusicVolume", "loud");
            store.Set("SoundVolume", "250");

            var loaded = Settings.Load(store);

            Assert.AreEqual(60, loaded.MusicVolume);
            Assert.AreEqual(100, loaded.SoundVolume);
        }

        [Test]
        public void VolumeLevels_ScaleThePercentageToZeroToOne_AndZeroIsSilent()
        {
            var settings = new Settings { MusicVolume = 50, SoundVolume = 0 };

            Assert.AreEqual(0.5f, settings.MusicLevel, 0.0001f);
            Assert.AreEqual(0f, settings.SoundLevel, "Zero is silent.");
            Assert.AreEqual(1f, new Settings { SoundVolume = 100 }.SoundLevel, 0.0001f);
        }

        [Test]
        public void ByDefault_ReduceMotionIsOff()
        {
            Assert.IsFalse(new Settings().ReduceMotion);
            Assert.IsFalse(Settings.Load(new InMemorySettingsStore()).ReduceMotion);
        }

        [Test]
        public void ReduceMotion_TurnedOn_LoadsBackOn()
        {
            var store = new InMemorySettingsStore();

            new Settings { ReduceMotion = true }.Save(store);

            Assert.IsTrue(Settings.Load(store).ReduceMotion);
        }

        [Test]
        public void AnUnreadableReduceMotion_LoadsAsTheDefault()
        {
            var store = new InMemorySettingsStore();
            store.Set("ReduceMotion", "maybe");

            Assert.IsFalse(Settings.Load(store).ReduceMotion);
        }

        [Test]
        public void ByDefault_TextSizeIs100Percent()
        {
            Assert.AreEqual(TextSize.Percent100, new Settings().TextSize);
            Assert.AreEqual(TextSize.Percent100, Settings.Load(new InMemorySettingsStore()).TextSize);
            Assert.AreEqual(1f, new Settings().TextScale);
        }

        [TestCase(TextSize.Percent100, 1f)]
        [TestCase(TextSize.Percent115, 1.15f)]
        [TestCase(TextSize.Percent130, 1.3f)]
        public void TextSize_Chosen_LoadsBackAndScalesText(TextSize size, float scale)
        {
            var store = new InMemorySettingsStore();

            new Settings { TextSize = size }.Save(store);

            var loaded = Settings.Load(store);
            Assert.AreEqual(size, loaded.TextSize);
            Assert.AreEqual(scale, loaded.TextScale, 0.0001f);
        }

        [TestCase("115", TextSize.Percent115)]
        [TestCase("130", TextSize.Percent130)]
        [TestCase("100", TextSize.Percent100)]
        [TestCase("120", TextSize.Percent100)]
        [TestCase("big", TextSize.Percent100)]
        [TestCase("", TextSize.Percent100)]
        public void TextSize_IsStoredAsAPercentage_AndAnUnknownOneLoadsAsTheDefault(string stored, TextSize expected)
        {
            var store = new InMemorySettingsStore();
            store.Set("TextSize", stored);

            Assert.AreEqual(expected, Settings.Load(store).TextSize);
        }

        [Test]
        public void TextSize_IsSavedAsAPercentage()
        {
            var store = new InMemorySettingsStore();

            new Settings { TextSize = TextSize.Percent115 }.Save(store);

            store.TryGet("TextSize", out var stored);
            Assert.AreEqual("115", stored);
        }

        /// <summary>A store kept in memory, counting how often it was written out.</summary>
        private sealed class InMemorySettingsStore : ISettingsStore
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public int Saves { get; private set; }

            public bool TryGet(string key, out string value) => _values.TryGetValue(key, out value);

            public void Set(string key, string value) => _values[key] = value;

            public void Save() => Saves++;
        }
    }
}
