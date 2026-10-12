using System;
using System.Collections.Generic;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Which clip each <see cref="SoundCue"/> and <see cref="MusicTrack"/> plays, so sounds are swapped in the Inspector and
    /// not in code. A cue without a clip is simply silent. Clips live in <c>Assets/_Project/Audio/Sfx</c> and <c>Audio/Music</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Star Cartel/Audio Cue Table", fileName = "AudioCueTable")]
    public sealed class AudioCueTable : ScriptableObject
    {
        [Serializable]
        public struct SoundEntry
        {
            public SoundCue Cue;
            public AudioClip Clip;
        }

        [Serializable]
        public struct MusicEntry
        {
            public MusicTrack Track;
            public AudioClip Clip;
        }

        [SerializeField] private List<SoundEntry> sounds = new List<SoundEntry>();
        [SerializeField] private List<MusicEntry> music = new List<MusicEntry>();

        /// <summary>The clip of <paramref name="cue"/>, or null when there is none.</summary>
        public AudioClip Find(SoundCue cue)
        {
            foreach (var entry in sounds)
                if (entry.Cue == cue && entry.Clip != null) return entry.Clip;
            return null;
        }

        /// <summary>The clip of <paramref name="track"/>, or null when there is none.</summary>
        public AudioClip Find(MusicTrack track)
        {
            foreach (var entry in music)
                if (entry.Track == track && entry.Clip != null) return entry.Clip;
            return null;
        }

        /// <summary>All clips of a music track in asset order; missing clips are skipped.</summary>
        public IReadOnlyList<AudioClip> Playlist(MusicTrack track)
        {
            var clips = new List<AudioClip>();
            foreach (var entry in music)
                if (entry.Track == track && entry.Clip != null) clips.Add(entry.Clip);
            return clips;
        }
        public void Set(SoundCue cue, AudioClip clip) => sounds.Add(new SoundEntry { Cue = cue, Clip = clip });

        public void Set(MusicTrack track, AudioClip clip) => music.Add(new MusicEntry { Track = track, Clip = clip });
    }
}
