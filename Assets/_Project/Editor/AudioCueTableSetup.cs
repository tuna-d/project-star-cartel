using System;
using System.IO;
using System.Linq;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Makes the <see cref="AudioCueTable"/> the game loads (<c>Assets/_Project/Resources/AudioCueTable.asset</c>) and fills it
    /// from the clips in <c>Assets/_Project/Audio</c>: a sound effect is a file in <c>Sfx</c> named after its cue
    /// (<c>ButtonHover.wav</c>), a track a file in <c>Music</c> named after it (<c>MenuTheme.wav</c>). The table is made once
    /// when the project opens without one; run Star Cartel / Refresh Audio Cue Table after clips are added or replaced.
    /// </summary>
    [InitializeOnLoad]
    public static class AudioCueTableSetup
    {
        public const string TablePath = "Assets/_Project/Resources/AudioCueTable.asset";
        private const string SfxFolder = "Assets/_Project/Audio/Sfx";
        private const string MusicFolder = "Assets/_Project/Audio/Music";
        private static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };

        static AudioCueTableSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (AssetDatabase.LoadAssetAtPath<AudioCueTable>(TablePath) == null) Refresh();
            };
        }

        [MenuItem("Star Cartel/Refresh Audio Cue Table")]
        public static void Refresh()
        {
            var table = AssetDatabase.LoadAssetAtPath<AudioCueTable>(TablePath);
            if (table == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(TablePath));
                table = ScriptableObject.CreateInstance<AudioCueTable>();
                AssetDatabase.CreateAsset(table, TablePath);
            }

            var serialized = new SerializedObject(table);
            Fill(serialized.FindProperty("sounds"), "Cue", typeof(SoundCue), SfxFolder);
            Fill(serialized.FindProperty("music"), "Track", typeof(MusicTrack), MusicFolder);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var loopFolder = MusicFolder + "/GameLoop";
            if (Directory.Exists(loopFolder))
                foreach (var path in Directory.GetFiles(loopFolder).Where(path => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant())).OrderBy(path => path, StringComparer.Ordinal))
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path.Replace('\\', '/'));
                    if (clip != null) table.Set(MusicTrack.GameLoop, clip);
                }
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
        }

        /// <summary>One entry per value of <paramref name="enumType"/> that has a clip named after it in <paramref name="folder"/>.</summary>
        private static void Fill(SerializedProperty list, string keyField, Type enumType, string folder)
        {
            list.ClearArray();
            var names = Enum.GetNames(enumType);
            for (var value = 0; value < names.Length; value++)
            {
                var clip = FindClip(folder, names[value]);
                if (clip == null) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                var entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                entry.FindPropertyRelative(keyField).enumValueIndex = value;
                entry.FindPropertyRelative("Clip").objectReferenceValue = clip;
            }
        }

        private static AudioClip FindClip(string folder, string name)
        {
            foreach (var extension in Extensions)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{folder}/{name}{extension}");
                if (clip != null) return clip;
            }
            return null;
        }
    }
}
