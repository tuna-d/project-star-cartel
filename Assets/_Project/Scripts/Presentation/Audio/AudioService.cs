using System.Collections.Generic;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.Audio;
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
        /// <summary>How long an event cue plays at full strength, in seconds.</summary>
        public const float EventCueCap = 0.8f;
        /// <summary>How long a capped event cue takes to fade to silence, in seconds.</summary>
        public const float EventCueFadeDuration = 0.15f;

        private static AudioService _instance;

        private AudioMixer _mixer;
        private AudioCueTable _table;
        private Settings _settings;
        private AudioSource _music;
        private AudioSource _outgoingMusic;
        private float _musicBlend = 1f;
        private float _outgoingBlend;
        private float _fadeOutFrom;
        private float _fadeStarted;
        private bool _crossfading;
        public const float MusicCrossfadeDuration = 0.6f;
        private sealed class EffectVoice
        {
            public readonly AudioSource Source;
            public float Strength = 1f;
            public float StartedAt;
            public bool Capped;

            public EffectVoice(AudioSource source) => Source = source;
        }

        private EffectVoice[] _effects;
        private int _nextEffect;
        private float _soundGain;
        private bool _unlocked;
        private MusicTrack? _wantedMusic;
        private MusicTrack? _activeMusic;
        private IReadOnlyList<AudioClip> _playlist;
        private int _playlistIndex;
        private double _clipEndsAt;
        private double _nextClipEndsAt;
        private bool _nextScheduled;

        /// <summary>The service, created by the game on start; null before that.</summary>
        public static AudioService Instance => _instance;

        /// <summary>The volume the music plays at, 0 to 1.</summary>
        public float MusicGain => _settings.MusicLevel;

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
            if (_instance != null)
            {
                _instance.gameObject.SetActive(false);
                Destroy(_instance.gameObject);
            }
            var service = new GameObject("AudioService", typeof(AudioListener)).AddComponent<AudioService>();
            service.Setup(table, settings, unlocked);
            return service;
        }

        private void Setup(AudioCueTable table, Settings settings, bool unlocked)
        {
            _instance = this;
            _mixer = Resources.Load<AudioMixer>("GameAudio");
            _table = table;
            _settings = settings;
            _unlocked = unlocked;
            _music = NewSource("Music A", loop: true);
            _outgoingMusic = NewSource("Music B", loop: true);
            _effects = new EffectVoice[EffectVoices];
            for (var i = 0; i < EffectVoices; i++) _effects[i] = new EffectVoice(NewSource("Effect " + i, loop: false));
            ApplyVolumes();
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            if (_mixer != null) source.outputAudioMixerGroup = _mixer.FindMatchingGroups(loop ? "Music" : "Effects")[0];
            return source;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>Sets both groups' volumes from the settings; call it after a volume changes.</summary>
        public void ApplyVolumes()
        {
            ApplyMusicVolumes();
            _soundGain = _settings.SoundLevel;
            foreach (var effect in _effects) ApplyEffectVolume(effect);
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
            voice.Source.Stop();
            voice.Source.clip = clip;
            voice.Strength = Mathf.Clamp01(strength);
            voice.StartedAt = Time.unscaledTime;
            voice.Capped = IsEventCue(cue) && clip.length > EventCueCap;
            ApplyEffectVolume(voice);
            voice.Source.Play();
            EffectsStarted++;
        }

        /// <summary>Whether <paramref name="cue"/> is an event sound (cards, Crystals, plays) rather than a button's hover or press sound.</summary>
        private static bool IsEventCue(SoundCue cue) => cue != SoundCue.ButtonHover && cue != SoundCue.ButtonPress;

        private void ApplyEffectVolume(EffectVoice voice)
        {
            var fade = 1f;
            if (voice.Capped)
            {
                var elapsed = Time.unscaledTime - voice.StartedAt;
                fade = Mathf.Clamp01(1f - (elapsed - EventCueCap) / EventCueFadeDuration);
            }
            voice.Source.volume = _soundGain * voice.Strength * fade;
        }

        /// <summary>Stops a capped voice whose fade has ended, and clears it so it is no longer checked.</summary>
        private static void ExpireEffect(EffectVoice voice)
        {
            if (!voice.Capped || Time.unscaledTime - voice.StartedAt < EventCueCap + EventCueFadeDuration) return;
            voice.Source.Stop();
            voice.Strength = 0f;
            voice.Capped = false;
        }

        private void StartMusic(MusicTrack track)
        {
            _wantedMusic = track;
            if (!_unlocked) return;
            if (_activeMusic == track) return;
            _activeMusic = track;
            _playlist = _table != null ? _table.Playlist(track) : System.Array.Empty<AudioClip>();
            _playlistIndex = 0;
            _nextScheduled = false;
            var clip = _playlist.Count > 0 ? _playlist[0] : null;
            var previous = _music;
            _music = _outgoingMusic;
            _outgoingMusic = previous;
            _fadeOutFrom = _musicBlend;
            _music.Stop();
            _music.clip = clip;
            _crossfading = _outgoingMusic.clip != null;
            _musicBlend = _crossfading ? 0f : 1f;
            _outgoingBlend = _crossfading ? _fadeOutFrom : 0f;
            _fadeStarted = Time.unscaledTime;
            ApplyMusicVolumes();
            _music.loop = track != MusicTrack.VictoryJingle && _playlist.Count == 1;
            if (clip != null)
            {
                var startsAt = AudioSettings.dspTime + 0.05;
                _clipEndsAt = startsAt + clip.samples / (double)clip.frequency;
                _music.PlayScheduled(startsAt);
            }
        }

        private void ApplyMusicVolumes()
        {
            _music.volume = MusicGain * _musicBlend;
            _outgoingMusic.volume = MusicGain * _outgoingBlend;
        }

        private void CrossfadeMusic()
        {
            if (!_crossfading) return;
            var progress = Mathf.Clamp01((Time.unscaledTime - _fadeStarted) / MusicCrossfadeDuration);
            _musicBlend = progress;
            _outgoingBlend = (1f - progress) * _fadeOutFrom;
            ApplyMusicVolumes();
            if (progress < 1f) return;
            _crossfading = false;
            _outgoingMusic.Stop();
            _outgoingMusic.clip = null;
        }
        /// <summary>Schedules the next clip on the DSP clock before the current one ends, including the playlist wrap.</summary>
        private void SchedulePlaylist()
        {
            if (_crossfading || _playlist == null || _playlist.Count < 2) return;
            if (_nextScheduled && AudioSettings.dspTime >= _clipEndsAt)
            {
                var previous = _music;
                _music = _outgoingMusic;
                _outgoingMusic = previous;
                _musicBlend = 1f;
                _outgoingBlend = 0f;
                _outgoingMusic.Stop();
                _outgoingMusic.clip = null;
                _playlistIndex = (_playlistIndex + 1) % _playlist.Count;
                _clipEndsAt = _nextClipEndsAt;
                _nextScheduled = false;
            }
            if (_nextScheduled) return;
            var next = _playlist[(_playlistIndex + 1) % _playlist.Count];
            _outgoingMusic.clip = next;
            _outgoingMusic.loop = false;
            _outgoingBlend = 1f;
            ApplyMusicVolumes();
            _nextClipEndsAt = _clipEndsAt + next.samples / (double)next.frequency;
            _outgoingMusic.PlayScheduled(_clipEndsAt);
            _nextScheduled = true;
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
            foreach (var voice in _effects)
            {
                if (!voice.Capped) continue;
                ApplyEffectVolume(voice);
                ExpireEffect(voice);
            }
            CrossfadeMusic();
            SchedulePlaylist();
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
