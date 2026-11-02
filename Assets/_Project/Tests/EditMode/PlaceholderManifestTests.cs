using System.IO;
using System.Text;
using NUnit.Framework;
using StarCartel.EditorTools;

namespace StarCartel.Tests
{
    /// <summary>Regenerating placeholders rewrites our own images and never final art (spec #311, ticket #313).</summary>
    public class PlaceholderManifestTests
    {
        private const string SamplePath = "Assets/_Project/Art/Placeholders/node-star.png";
        private const string FinalShipArtPrefix = "ship-";
        private static readonly byte[] Ours = Encoding.ASCII.GetBytes("placeholder bytes");
        private static readonly byte[] Final = Encoding.ASCII.GetBytes("final art bytes");

        private static PlaceholderManifest Recorded()
        {
            var manifest = new PlaceholderManifest();
            manifest.Record(SamplePath, Ours);
            return manifest;
        }

        [Test]
        public void AMissingFile_IsWritten()
        {
            Assert.IsTrue(new PlaceholderManifest().ShouldRegenerate(SamplePath, null));
        }

        [Test]
        public void AFileThatStillMatchesWhatWeWrote_IsRegenerated()
        {
            Assert.IsTrue(Recorded().ShouldRegenerate(SamplePath, Ours));
        }

        [Test]
        public void AFileThatNoLongerMatches_IsFinalArt_AndLeftAlone()
        {
            Assert.IsFalse(Recorded().ShouldRegenerate(SamplePath, Final));
        }

        [Test]
        public void AnExistingFileWithoutAnEntry_IsFinalArt_AndLeftAlone()
        {
            Assert.IsFalse(new PlaceholderManifest().ShouldRegenerate(SamplePath, Ours));
        }

        [Test]
        public void TheManifest_SurvivesBeingSavedAndParsedAgain()
        {
            var parsed = PlaceholderManifest.Parse(Recorded().Serialize());

            Assert.IsTrue(parsed.ShouldRegenerate(SamplePath, Ours));
            Assert.IsFalse(parsed.ShouldRegenerate(SamplePath, Final));
        }

        [Test]
        public void Recording_ANewVersion_ReplacesTheOldHash()
        {
            var manifest = Recorded();
            manifest.Record(SamplePath, Final);

            Assert.IsTrue(manifest.ShouldRegenerate(SamplePath, Final));
            Assert.IsFalse(manifest.ShouldRegenerate(SamplePath, Ours));
        }

        [Test]
        public void TheCommittedManifest_HasAnEntryForEveryPlaceholder()
        {
            var manifest = PlaceholderManifest.Parse(File.ReadAllText(PlaceholderArt.ManifestPath));
            foreach (var file in Directory.GetFiles(PlaceholderArt.Folder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                if (Path.GetFileName(file).StartsWith(FinalShipArtPrefix) || Path.GetFileName(file) == "vault-door.png")
                {
                    Assert.IsFalse(manifest.ShouldRegenerate(path, File.ReadAllBytes(file)), file + " is final art.");
                    continue;
                }
                Assert.IsTrue(manifest.Contains(path), file + " is in the manifest.");
            }
        }
    }
}
