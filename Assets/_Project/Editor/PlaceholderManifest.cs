using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Which placeholder images the generator wrote, as a content hash per file path. A file whose hash still matches is
    /// still our placeholder and may be rewritten; any other existing file is final art and is never touched.
    /// Text format, one entry per line: "&lt;sha256 hex&gt; &lt;path&gt;", sorted by path.
    /// </summary>
    public sealed class PlaceholderManifest
    {
        private readonly SortedDictionary<string, string> hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        public bool Contains(string path) => hashes.ContainsKey(path);

        public void Record(string path, byte[] bytes) => hashes[path] = Hash(bytes);

        /// <summary>True when the file is missing (<paramref name="currentBytes"/> is null) or is still the placeholder we wrote.</summary>
        public bool ShouldRegenerate(string path, byte[] currentBytes)
        {
            if (currentBytes == null) return true;
            return hashes.TryGetValue(path, out var hash) && hash == Hash(currentBytes);
        }

        public string Serialize()
        {
            var text = new StringBuilder();
            foreach (var entry in hashes) text.Append(entry.Value).Append(' ').Append(entry.Key).Append('\n');
            return text.ToString();
        }

        public static PlaceholderManifest Parse(string text)
        {
            var manifest = new PlaceholderManifest();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim();
                var space = line.IndexOf(' ');
                if (space <= 0) continue;
                manifest.hashes[line.Substring(space + 1).Trim()] = line.Substring(0, space);
            }
            return manifest;
        }
    }
}
