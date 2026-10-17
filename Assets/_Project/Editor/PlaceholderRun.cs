using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StarCartel.EditorTools
{
    public enum PlaceholderMode
    {
        /// <summary>Write the images that are missing; existing files are never touched.</summary>
        FillMissing,

        /// <summary>Also rewrite existing images whose content still matches the manifest.</summary>
        Regenerate
    }

    /// <summary>
    /// One pass over the placeholder images: the mode, the manifest being updated and the files that were left alone.
    /// The file-level step lives here, free of the AssetDatabase, so it can be tested on temp files. Rewriting only
    /// replaces the bytes of the image, so the .meta next to it (and the GUID in it) stays as it was.
    /// </summary>
    public sealed class PlaceholderRun
    {
        private readonly List<string> _leftAlone = new List<string>();

        public PlaceholderRun(PlaceholderMode mode, PlaceholderManifest manifest)
        {
            Mode = mode;
            Manifest = manifest;
        }

        public PlaceholderMode Mode { get; }

        public PlaceholderManifest Manifest { get; }

        /// <summary>Existing files a regenerate skipped because their content differs from the recorded placeholder.</summary>
        public IReadOnlyList<string> LeftAlone => _leftAlone;

        /// <summary>Writes the image when it is missing, or when regenerating and it is still our placeholder. Returns whether it wrote.</summary>
        public bool WriteIfDue(string path, Func<byte[]> encode)
        {
            if (File.Exists(path))
            {
                if (Mode != PlaceholderMode.Regenerate) return false;
                if (!Manifest.ShouldRegenerate(path, File.ReadAllBytes(path)))
                {
                    _leftAlone.Add(path);
                    return false;
                }
            }
            var bytes = encode();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
            Manifest.Record(path, bytes);
            return true;
        }

        public string Summary()
        {
            var text = new StringBuilder("Placeholders regenerated.");
            if (_leftAlone.Count == 0) return text.ToString();
            text.Append(" Left alone (content differs from the recorded placeholder, treated as final art; see docs/art-list.md):");
            foreach (var path in _leftAlone) text.Append("\n  ").Append(path);
            return text.ToString();
        }
    }
}
