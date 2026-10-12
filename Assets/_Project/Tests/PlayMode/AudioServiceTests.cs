using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The audio service: volumes from the Settings, the cue table, the browser unlock, button sounds and the volume sliders.</summary>
    public class AudioServiceTests : PlayModeInputFixture
    {
        private GameObject _root;
        private RectTransform _canvas;
        private GameObject _eventSystem;
        private AudioCueTable _table;
        private Settings _settings;
        private UiStyle _style;

        [SetUp]
        public void BuildCanvas()
        {
            _root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = (RectTransform)_root.transform;
            if (EventSystem.current == null) _eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            _style = new UiStyle(null, null, null, null);
            _settings = new Settings();
            _table = ScriptableObject.CreateInstance<AudioCueTable>();
        }

        [TearDown]
        public void Cleanup()
        {
            if (AudioService.Instance != null) Object.Destroy(AudioService.Instance.gameObject);
            Object.Destroy(_root);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            Object.DestroyImmediate(_table);
        }

        [UnityTest]
        public IEnumerator LongEventCue_FadesAfterTheCap_AndStopsByTheFadeEnd()
        {
            var clip = AudioClip.Create("long event", 88200, 1, 44100, false);
            _table.Set(SoundCue.SpySatellite, clip);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.Play(SoundCue.SpySatellite);
                var voice = service.GetComponentsInChildren<AudioSource>().Single(source => source.clip == clip);
                yield return new WaitForSecondsRealtime(0.65f);
                Assert.IsTrue(voice.isPlaying, "The long event is still playing before the cap.");
                Assert.AreEqual(0.8f, voice.volume, 0.001f, "The event keeps its gain before 0.8 seconds.");
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(voice.volume, Is.GreaterThan(0f).And.LessThan(0.8f), "The event fades between 0.8 and 0.95 seconds.");
                yield return new WaitForSecondsRealtime(0.15f);
                Assert.AreEqual(0f, voice.volume, "The event is silent after the fade.");
                Assert.IsFalse(voice.isPlaying, "The capped voice stops instead of continuing silently.");
            }
            finally
            {
                Object.Destroy(clip);
            }
        }
        [UnityTest]
        public IEnumerator ShortEventAndButtonCues_PlayUnchanged()
        {
            var shortEvent = AudioClip.Create("short event", 17640, 1, 44100, false);
            var hover = AudioClip.Create("long hover", 88200, 1, 44100, false);
            var press = AudioClip.Create("long press", 88200, 1, 44100, false);
            _table.Set(SoundCue.CardDraw, shortEvent);
            _table.Set(SoundCue.ButtonHover, hover);
            _table.Set(SoundCue.ButtonPress, press);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.Play(SoundCue.CardDraw);
                AudioService.Play(SoundCue.ButtonHover);
                AudioService.Play(SoundCue.ButtonPress);
                var voices = service.GetComponentsInChildren<AudioSource>();
                var shortVoice = voices.Single(source => source.clip == shortEvent);
                var buttons = voices.Where(source => source.clip == hover || source.clip == press).ToArray();
                Assert.AreEqual(2, buttons.Length);
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.IsTrue(shortVoice.isPlaying, "A short event plays until its own end.");
                Assert.AreEqual(0.8f, shortVoice.volume, 0.001f);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.IsFalse(shortVoice.isPlaying, "The short event ends naturally.");
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual(0.8f, shortVoice.volume, 0.001f, "Short events never receive the cap fade.");
                Assert.IsTrue(buttons.All(source => source.isPlaying), "Long button sounds continue past the event cap.");
                Assert.IsTrue(buttons.All(source => Mathf.Abs(source.volume - 0.8f) < 0.001f), "Button sounds keep their gain.");
            }
            finally
            {
                Object.Destroy(shortEvent);
                Object.Destroy(hover);
                Object.Destroy(press);
            }
        }
        [UnityTest]
        public IEnumerator EventFade_PreservesCueStrength_AndFollowsLiveSoundSettings()
        {
            var clip = AudioClip.Create("quiet event", 88200, 1, 44100, false);
            _table.Set(SoundCue.TurnStart, clip);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.Play(FeedbackCue.PlaySound(SoundCue.TurnStart, 0.25f));
                var voice = service.GetComponentsInChildren<AudioSource>().Single(source => source.clip == clip);
                Assert.AreEqual(0.2f, voice.volume, 0.001f, "The cue starts at its requested strength.");
                yield return new WaitForSecondsRealtime(0.82f);
                var fadingGain = voice.volume;
                Assert.That(fadingGain, Is.GreaterThan(0f).And.LessThan(0.2f));
                _settings.SoundVolume = 40;
                service.ApplyVolumes();
                Assert.AreEqual(fadingGain * 0.5f, voice.volume, 0.001f, "Halving Sound volume keeps the cue strength and fade.");
                _settings.SoundVolume = 0;
                service.ApplyVolumes();
                Assert.AreEqual(0f, voice.volume, "Mute applies during the fade immediately.");
                _settings.SoundVolume = 100;
                service.ApplyVolumes();
                Assert.AreEqual(fadingGain * 1.25f, voice.volume, 0.001f, "Unmuting continues the same fade at the new gain.");
                yield return new WaitForSecondsRealtime(0.2f);
                _settings.SoundVolume = 40;
                service.ApplyVolumes();
                Assert.AreEqual(0f, voice.volume, "Changing Sound volume cannot revive a finished fade.");
                Assert.IsFalse(voice.isPlaying);
            }
            finally
            {
                Object.Destroy(clip);
            }
        }
        [UnityTest]
        public IEnumerator RecycledEffectVoice_StartsAFreshFade_WithoutThePreviousCueStoppingIt()
        {
            var oldClip = AudioClip.Create("old event", 88200, 1, 44100, false);
            var newClip = AudioClip.Create("new event", 88200, 1, 44100, false);
            var filler = Clip("filler");
            _table.Set(SoundCue.SpySatellite, oldClip);
            _table.Set(SoundCue.Bounty, newClip);
            _table.Set(SoundCue.ButtonHover, filler);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.Play(FeedbackCue.PlaySound(SoundCue.SpySatellite, 0.25f));
                var voice = service.GetComponentsInChildren<AudioSource>().Single(source => source.clip == oldClip);
                yield return new WaitForSecondsRealtime(0.82f);
                Assert.That(voice.volume, Is.GreaterThan(0f).And.LessThan(0.2f));
                var otherVoices = service.GetComponentsInChildren<AudioSource>().Count(source => !source.loop) - 1;
                for (var i = 0; i < otherVoices; i++) AudioService.Play(SoundCue.ButtonHover);
                AudioService.Play(SoundCue.Bounty);
                Assert.AreEqual(newClip, voice.clip, "The bounded effect pool reuses the fading voice.");
                Assert.AreEqual(0.8f, voice.volume, 0.001f, "The new cue starts at its own full strength.");
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.IsTrue(voice.isPlaying, "The old fade deadline cannot stop the new cue.");
                Assert.AreEqual(0.8f, voice.volume, 0.001f);
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.IsFalse(voice.isPlaying, "The recycled cue reaches its own cap and fade end.");
                Assert.AreEqual(0f, voice.volume);
            }
            finally
            {
                Object.Destroy(oldClip);
                Object.Destroy(newClip);
                Object.Destroy(filler);
            }
        }
        private static AudioClip Clip(string name) => AudioClip.Create(name, 441, 1, 44100, false);

        [UnityTest]
        public IEnumerator MusicChangesCrossfadeAndZeroMutesBothTracks()
        {
            var menu = AudioClip.Create("menu", 132300, 1, 44100, false);
            var game = AudioClip.Create("game", 132300, 1, 44100, false);
            _table.Set(MusicTrack.MenuTheme, menu);
            _table.Set(MusicTrack.GameLoop, game);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.PlayMusic(MusicTrack.MenuTheme);
                AudioService.PlayMusic(MusicTrack.GameLoop);
                yield return new WaitForSecondsRealtime(0.2f);
                var voices = service.GetComponentsInChildren<AudioSource>().Where(source => source.clip == menu || source.clip == game).ToArray();
                Assert.AreEqual(2, voices.Length, "Both tracks overlap during the change.");
                Assert.IsTrue(voices.All(source => source.volume > 0f && source.volume < 0.6f));
                _settings.MusicVolume = 0;
                service.ApplyVolumes();
                Assert.IsTrue(voices.All(source => source.volume == 0f), "Zero silences outgoing and incoming music.");
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual(game, service.PlayingMusic);
                Assert.IsFalse(service.GetComponentsInChildren<AudioSource>().Any(source => source.clip == menu));
            }
            finally
            {
                Object.Destroy(menu);
                Object.Destroy(game);
            }
        }
        [UnityTest]
        public IEnumerator GameMusicPlaysEveryEntryInOrderAndWrapsBackToTheFirst()
        {
            var first = AudioClip.Create("first", 44100, 1, 44100, false);
            var second = AudioClip.Create("second", 44100, 1, 44100, false);
            var third = AudioClip.Create("third", 44100, 1, 44100, false);
            _table.Set(MusicTrack.GameLoop, first);
            _table.Set(MusicTrack.GameLoop, second);
            _table.Set(MusicTrack.GameLoop, third);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.PlayMusic(MusicTrack.GameLoop);
                Assert.AreEqual(first, service.PlayingMusic);
                yield return new WaitForSecondsRealtime(1.15f);
                Assert.AreEqual(second, service.PlayingMusic);
                yield return new WaitForSecondsRealtime(1f);
                Assert.AreEqual(third, service.PlayingMusic);
                yield return new WaitForSecondsRealtime(1f);
                Assert.AreEqual(first, service.PlayingMusic, "The complete playlist repeats.");
            }
            finally
            {
                Object.Destroy(first);
                Object.Destroy(second);
                Object.Destroy(third);
            }
        }
        [UnityTest]
        public IEnumerator VictoryJinglePlaysOnceAndUsesMusicVolume()
        {
            var jingle = AudioClip.Create("victory", 44100, 1, 44100, false);
            _table.Set(MusicTrack.VictoryJingle, jingle);
            var service = AudioService.Create(_table, _settings, unlocked: true);
            try
            {
                AudioService.PlayMusic(MusicTrack.VictoryJingle);
                var voice = service.GetComponentsInChildren<AudioSource>().Single(source => source.clip == jingle);
                Assert.IsFalse(voice.loop, "The victory jingle is a one-shot.");
                _settings.MusicVolume = 25;
                service.ApplyVolumes();
                Assert.AreEqual(0.25f, voice.volume, 0.001f);
                _settings.MusicVolume = 0;
                service.ApplyVolumes();
                Assert.AreEqual(0f, voice.volume);
                yield return new WaitForSecondsRealtime(1.2f);
                AudioService.PlayMusic(MusicTrack.VictoryJingle);
                Assert.IsFalse(voice.isPlaying, "Redrawing the winner screen does not restart its jingle.");
            }
            finally
            {
                Object.Destroy(jingle);
            }
        }
        [Test]
        public void Volumes_FollowTheSettings_AndZeroIsSilent()
        {
            var service = AudioService.Create(_table, _settings, unlocked: true);
            Assert.AreEqual(0.6f, service.MusicGain, 0.0001f);
            Assert.AreEqual(0.8f, service.SoundGain, 0.0001f);

            _settings.MusicVolume = 0;
            _settings.SoundVolume = 35;
            service.ApplyVolumes();

            Assert.AreEqual(0f, service.MusicGain, "Zero is silent.");
            Assert.AreEqual(0.35f, service.SoundGain, 0.0001f);
        }

        [Test]
        public void ACueWithAClip_Plays_AndOneWithoutPlaysNothingAndLogsNothing()
        {
            _table.Set(SoundCue.ButtonHover, Clip("hover"));
            var service = AudioService.Create(_table, _settings, unlocked: true);

            AudioService.Play(SoundCue.ButtonHover);
            AudioService.Play(SoundCue.ButtonPress);
            AudioService.PlayMusic(MusicTrack.MenuTheme);

            Assert.AreEqual(1, service.EffectsStarted, "Only the cue that has a clip plays.");
            Assert.IsNull(service.PlayingMusic);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void WithNoCueTableAtAll_NothingPlaysAndNothingIsLogged()
        {
            var service = AudioService.Create(null, _settings, unlocked: true);

            AudioService.Play(SoundCue.ButtonPress);
            AudioService.PlayMusic(MusicTrack.GameLoop);

            Assert.AreEqual(0, service.EffectsStarted);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InTheBrowser_SoundWaitsForTheFirstClick_AndTheMusicAskedForStartsThen()
        {
            _table.Set(SoundCue.ButtonPress, Clip("press"));
            _table.Set(MusicTrack.MenuTheme, Clip("menu"));
            var service = AudioService.Create(_table, _settings, unlocked: false);

            AudioService.Play(SoundCue.ButtonPress);
            AudioService.PlayMusic(MusicTrack.MenuTheme);
            Assert.IsFalse(service.Unlocked);
            Assert.AreEqual(0, service.EffectsStarted, "Nothing plays before the player has interacted.");

            var mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);

            Assert.IsTrue(service.Unlocked);
            Assert.IsNotNull(service.PlayingMusic, "The music asked for while it waited starts at the unlock.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void EveryDesignSystemButton_PlaysAHoverAndAPressSound()
        {
            _table.Set(SoundCue.ButtonHover, Clip("hover"));
            _table.Set(SoundCue.ButtonPress, Clip("press"));
            var service = AudioService.Create(_table, _settings, unlocked: true);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

            foreach (var button in new[]
                     {
                         _style.PrimaryButton(_canvas, "A", null), _style.SecondaryButton(_canvas, "B", null),
                         _style.DangerButton(_canvas, "C", null), _style.IconButton(_canvas, "X", null),
                     })
            {
                var before = service.EffectsStarted;
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.AreEqual(before + 1, service.EffectsStarted, $"{button.Kind}: hover plays a sound.");
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.AreEqual(before + 2, service.EffectsStarted, $"{button.Kind}: press plays a sound.");
            }
        }

        [Test]
        public void ADisabledButton_PlaysNothing()
        {
            _table.Set(SoundCue.ButtonHover, Clip("hover"));
            var service = AudioService.Create(_table, _settings, unlocked: true);
            var button = _style.PrimaryButton(_canvas, "A", null, interactable: false);

            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);

            Assert.AreEqual(0, service.EffectsStarted);
        }

        [Test]
        public void TheSettingsSliders_ChangeTheLevelsAtOnce()
        {
            var service = AudioService.Create(_table, _settings, unlocked: true);
            var panel = new SettingsPanel(_style, _settings, PlatformCapabilities.Windows, () => { });
            panel.Build(_canvas);

            var sliders = _canvas.GetComponentsInChildren<Slider>();
            Assert.AreEqual(2, sliders.Length, "Music volume and Sound volume.");
            Assert.AreEqual(new[] { 60f, 80f }, sliders.Select(s => s.value).ToArray(), "They open at the saved volumes.");

            sliders[0].value = 25;
            sliders[1].value = 0;

            Assert.AreEqual(25, _settings.MusicVolume);
            Assert.AreEqual(0, _settings.SoundVolume);
            Assert.AreEqual(0.25f, service.MusicGain, 0.0001f);
            Assert.AreEqual(0f, service.SoundGain, "Zero is silent.");
        }
    }
}
