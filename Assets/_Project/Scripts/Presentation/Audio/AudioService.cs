using System.Collections.Generic;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Plays the game's music and sound effects. Music and effects are two groups, each with its own volume taken from the
    /// <see cref="Settings"/> (Music volume and Sound volume), so either can be turned down or off without the other; a
    /// change applies at once, and zero is silent. Clips come from the <see cref="AudioCueTable"/>, and a cue with no clip
    /// plays nothing and logs nothing. In the browser sound waits for the player's first click, key press or touch, which is
    /// what the browser's autoplay rules ask for; the music asked for before that starts then.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const int EffectVoices = 8;
        private const string TableResource = "AudioCueTable";

        private static AudioService _instance;

        private AudioCueTable _table;
        private Settings _settings;
        private AudioSource _music;
        private AudioSource[] _effects;
        private int _nextEffect;
        private float _soundGain;
        private bool _unlocked;
        private MusicTrack? _wantedMusic;

        /// <summary>The service, created by the game on start; null before that.</summary>
        public static AudioService Instance => _instance;

        /// <summary>The volume the music plays at, 0 to 1.</summary>
        public float MusicGain => _music.volume;

        /// <summary>The volume effects play at, 0 to 1.</summary>
        public float SoundGain => _soundGain;

        /// <summary>Whether sound is allowed to play yet; false in a browser until the player first interacts.</summary>
        public bool Unlocked => _unlocked;

        /// <summary>How many sound effects have been started so far; cues without a clip, or before the unlock, do not count.</summary>
        public int EffectsStarted { get; private set; }

        /// <summary>The track started as the music, or null when there is none.</summary>
        public AudioClip PlayingMusic => _music.clip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateForGame()
        {
            if (_instance != null) return;
            var service = Create(Resources.Load<AudioCueTable>(TableResource), GameLaunch.Settings, Application.platform != RuntimePlatform.WebGLPlayer);
            DontDestroyOnLoad(service.gameObject);
        }

        /// <summary>Makes the service with <paramref name="table"/> (which may be null) and <paramref name="settings"/>, replacing any earlier one.</summary>
        /// <param name="unlocked">Whether sound may play at once; false makes it wait for the first interaction.</param>
        internal static AudioService Create(AudioCueTable table, Settings settings, bool unlocked)
        {
            if (_instance != null) Destroy(_instance.gameObject);
            var service = new GameObject("AudioService").AddComponent<AudioService>();
            service.Setup(table, settings, unlocked);
            return service;
        }

        private void Setup(AudioCueTable table, Settings settings, bool unlocked)
        {
            _instance = this;
            _table = table;
            _settings = settings;
            _unlocked = unlocked;
            _music = NewSource("Music", loop: true);
            _effects = new AudioSource[EffectVoices];
            for (var i = 0; i < EffectVoices; i++) _effects[i] = NewSource("Effect " + i, loop: false);
            ApplyVolumes();
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>Sets both groups' volumes from the settings; call it after a volume changes.</summary>
        public void ApplyVolumes()
        {
            _music.volume = _settings.MusicLevel;
            _soundGain = _settings.SoundLevel;
            foreach (var effect in _effects) effect.volume = _soundGain;
        }

        /// <summary>Plays the sound of <paramref name="cue"/> if the service exists, is unlocked and the table has a clip for it.</summary>
        public static void Play(SoundCue cue)
        {
            if (_instance != null) _instance.PlayEffect(cue, 1f);
        }

        /// <summary>Plays the sound of <paramref name="cue"/> at its strength; a motion cue plays nothing here.</summary>
        public static void Play(FeedbackCue cue)
        {
            if (_instance != null && cue != null && cue.IsSound) _instance.PlayEffect(cue.Sound.Value, cue.Strength);
        }

        /// <summary>Plays the sound of each of <paramref name="cues"/>; motion cues are performed elsewhere.</summary>
        public static void Play(IEnumerable<FeedbackCue> cues)
        {
            foreach (var cue in cues) Play(cue);
        }

        /// <summary>Starts <paramref name="track"/> as the music, replacing the one playing; silent when it has no clip.</summary>
        public static void PlayMusic(MusicTrack track)
        {
            if (_instance != null) _instance.StartMusic(track);
        }

        private void PlayEffect(SoundCue cue, float strength)
        {
            if (!_unlocked || _table == null) return;
            var clip = _table.Find(cue);
            if (clip == null) return;
            var voice = _effects[_nextEffect];
            _nextEffect = (_nextEffect + 1) % _effects.Length;
            voice.clip = clip;
            voice.volume = _soundGain * Mathf.Clamp01(strength);
            voice.Play();
            EffectsStarted++;
        }

        private void StartMusic(MusicTrack track)
        {
            _wantedMusic = track;
            if (!_unlocked) return;
            var clip = _table != null ? _table.Find(track) : null;
            if (clip == null)
            {
                _music.Stop();
                _music.clip = null;
                return;
            }
            if (_music.clip == clip) return;
            _music.clip = clip;
            _music.Play();
        }

        /// <summary>Lets sound play, and starts the music asked for while it waited.</summary>
        internal void Unlock()
        {
            if (_unlocked) return;
            _unlocked = true;
            if (_wantedMusic.HasValue) StartMusic(_wantedMusic.Value);
        }

        private void Update()
        {
            if (!_unlocked && Interacted()) Unlock();
        }

        private static bool Interacted()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
        }
    }
}
