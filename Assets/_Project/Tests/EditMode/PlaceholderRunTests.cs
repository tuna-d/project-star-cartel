using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using StarCartel.EditorTools;

namespace StarCartel.Tests
{
    /// <summary>The file-level step of placeholder generation, on real temp files (spec #311, ticket #313).</summary>
    public class PlaceholderRunTests
    {
        private static readonly byte[] Ours = Encoding.ASCII.GetBytes("placeholder bytes");
        private static readonly byte[] Newer = Encoding.ASCII.GetBytes("newer placeholder bytes");
        private static readonly byte[] Final = Encoding.ASCII.GetBytes("final art bytes");

        private string _folder;
        private string _path;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "star-cartel-placeholder-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "node-star.png").Replace('\\', '/');
        }

        [TearDown]
        public void DeleteFolder() => Directory.Delete(_folder, true);

        private PlaceholderRun Run(PlaceholderMode mode, byte[] recorded = null)
        {
            var manifest = new PlaceholderManifest();
            if (recorded != null) manifest.Record(_path, recorded);
            return new PlaceholderRun(mode, manifest);
        }

        [Test]
        public void AMissingFile_IsWritten_AndRecorded()
        {
            var run = Run(PlaceholderMode.FillMissing);

            Assert.IsTrue(run.WriteIfDue(_path, () => Ours));

            Assert.AreEqual(Ours, File.ReadAllBytes(_path));
            Assert.IsTrue(run.Manifest.ShouldRegenerate(_path, Ours));
        }

        [Test]
        public void Regenerating_RewritesAFileThatMatchesTheManifest()
        {
            File.WriteAllBytes(_path, Ours);
            var run = Run(PlaceholderMode.Regenerate, Ours);

            Assert.IsTrue(run.WriteIfDue(_path, () => Newer));

            Assert.AreEqual(Newer, File.ReadAllBytes(_path));
            Assert.IsTrue(run.Manifest.ShouldRegenerate(_path, Newer));
            Assert.IsEmpty(run.LeftAlone);
        }

        [Test]
        public void Regenerating_LeavesAFileWithADifferentHashUntouched_AndReportsIt()
        {
            File.WriteAllBytes(_path, Final);
            var run = Run(PlaceholderMode.Regenerate, Ours);

            Assert.IsFalse(run.WriteIfDue(_path, () => Newer));

            Assert.AreEqual(Final, File.ReadAllBytes(_path));
            CollectionAssert.AreEqual(new List<string> { _path }, run.LeftAlone);
        }

        [Test]
        public void Regenerating_KeepsTheMetaFileNextToTheImage_ByteIdentical()
        {
            File.WriteAllBytes(_path, Ours);
            var meta = _path + ".meta";
            var metaBytes = Encoding.ASCII.GetBytes("fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n");
            File.WriteAllBytes(meta, metaBytes);

            Run(PlaceholderMode.Regenerate, Ours).WriteIfDue(_path, () => Newer);

            Assert.AreEqual(metaBytes, File.ReadAllBytes(meta));
        }

        [Test]
        public void FillingMissing_NeverTouchesAnExistingFile_EvenOneThatMatches()
        {
            File.WriteAllBytes(_path, Ours);
            var run = Run(PlaceholderMode.FillMissing, Ours);

            Assert.IsFalse(run.WriteIfDue(_path, () => Newer));

            Assert.AreEqual(Ours, File.ReadAllBytes(_path));
            Assert.IsEmpty(run.LeftAlone);
        }

        [Test]
        public void TheSummary_NamesEachFileLeftAlone_AndWhy()
        {
            File.WriteAllBytes(_path, Final);
            var run = Run(PlaceholderMode.Regenerate, Ours);
            run.WriteIfDue(_path, () => Newer);

            var summary = run.Summary();

            StringAssert.Contains(_path, summary);
            StringAssert.Contains("content differs from the recorded placeholder, treated as final art", summary);
        }
    }
}
