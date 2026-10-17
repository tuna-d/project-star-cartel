using System.IO;
using System.Text;
using NUnit.Framework;
using StarCartel.EditorTools;

namespace StarCartel.Tests
{
    /// <summary>Regenerating placeholders rewrites our own images and never final art (spec #311, ticket #313).</summary>
    public class PlaceholderManifestTests
    {
        private const string Path1 = "Assets/_Project/Art/Placeholders/moon.png";
        private static readonly byte[] Ours = Encoding.ASCII.GetBytes("placeholder bytes");
        private static readonly byte[] Final = Encoding.ASCII.GetBytes("final art bytes");

        private static PlaceholderManifest Recorded()
        {
            var manifest = new PlaceholderManifest();
            manifest.Record(Path1, Ours);
            return manifest;
        }

        [Test]
        public void AMissingFile_IsWritten()
        {
            Assert.IsTrue(new PlaceholderManifest().ShouldRegenerate(Path1, null));
        }

        [Test]
        public void AFileThatStillMatchesWhatWeWrote_IsRegenerated()
        {
            Assert.IsTrue(Recorded().ShouldRegenerate(Path1, Ours));
        }

        [Test]
        public void AFileThatNoLongerMatches_IsFinalArt_AndLeftAlone()
        {
            Assert.IsFalse(Recorded().ShouldRegenerate(Path1, Final));
        }

        [Test]
        public void AnExistingFileWithoutAnEntry_IsFinalArt_AndLeftAlone()
        {
            Assert.IsFalse(new PlaceholderManifest().ShouldRegenerate(Path1, Ours));
        }

        [Test]
        public void TheManifest_SurvivesBeingSavedAndParsedAgain()
        {
            var parsed = PlaceholderManifest.Parse(Recorded().Serialize());

            Assert.IsTrue(parsed.ShouldRegenerate(Path1, Ours));
            Assert.IsFalse(parsed.ShouldRegenerate(Path1, Final));
        }

        [Test]
        public void Recording_ANewVersion_ReplacesTheOldHash()
        {
            var manifest = Recorded();
            manifest.Record(Path1, Final);

            Assert.IsTrue(manifest.ShouldRegenerate(Path1, Final));
            Assert.IsFalse(manifest.ShouldRegenerate(Path1, Ours));
        }

        [Test]
        public void TheCommittedManifest_HasAnEntryForEveryPlaceholder()
        {
            var manifest = PlaceholderManifest.Parse(File.ReadAllText(PlaceholderArt.ManifestPath));
            foreach (var file in Directory.GetFiles(PlaceholderArt.Folder, "*.png"))
                if (file.Replace('\\', '/') != PlaceholderArt.MoveLogSignal) // hand-made, never generated
                    Assert.IsTrue(manifest.Contains(file.Replace('\\', '/')), file + " is in the manifest.");
        }
    }
}
