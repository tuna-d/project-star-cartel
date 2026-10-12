using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>Music is imported at 44.1 kHz: long tracks stream; the short jingle is ready in memory.</summary>
    public sealed class MusicImportSettings : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Project/Audio/Music/", System.StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            var jingle = assetPath.EndsWith("/VictoryJingle.wav", System.StringComparison.Ordinal);
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.loadType = jingle ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.Streaming;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 44100;
            settings.preloadAudioData = jingle;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
        }
    }
}
