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
        private GameObject _listener;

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
            _listener = new GameObject("Listener", typeof(AudioListener));
        }

        [TearDown]
        public void Cleanup()
        {
            if (AudioService.Instance != null) Object.Destroy(AudioService.Instance.gameObject);
            Object.Destroy(_root);
            Object.Destroy(_listener);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            Object.DestroyImmediate(_table);
        }

        private static AudioClip Clip(string name) => AudioClip.Create(name, 441, 1, 44100, false);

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
