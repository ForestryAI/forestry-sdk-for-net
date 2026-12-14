using System.IO.Compression;
using System.Xml.Linq;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 2 (#155): the real-document tests read the committed masked samples
    /// when <c>STANFORD_HPR_FOLDER</c> is not set, so they run in CI (tasks.md T023, FR-018, R11a, R18)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C6). They compile once US2 adds
    /// <see cref="RealDocuments.Read(string?, string?)"/> and <see cref="RealDocuments.SamplesFolder"/>.
    /// Folders the tests build are temporary, deleted when each test ends; the environment variable is never
    /// set by a test, since tests run in parallel.
    /// </remarks>
    public sealed class RealDocumentsTests
    {
        /// <summary>
        /// A samples folder like <c>samples/stanford/documents</c>, with one made-up contract "A": a Harvesting
        /// document both compressed and plain (its twins), one only plain, one in a deeper folder, and a
        /// Forwarding document
        /// </summary>
        private static void Stage(string samples)
        {
            string harvesting = Path.Combine(samples, "A", "harvesting");
            Directory.CreateDirectory(Path.Combine(harvesting, "deeper"));
            Directory.CreateDirectory(Path.Combine(samples, "A", "forwarding"));

            using (GZipStream gzip = new(File.Create(Path.Combine(harvesting, "2026-01-14-1525.hpr.gz")), CompressionLevel.Optimal))
            using (StreamWriter writer = new(gzip))
            {
                writer.Write("<HarvestedProduction />");
            }

            File.WriteAllText(Path.Combine(harvesting, "2026-01-14-1525.hpr.xml"), "<HarvestedProduction />");   // the .gz's twin
            File.WriteAllText(Path.Combine(harvesting, "2026-01-15-0910.hpr.xml"), "<HarvestedProduction />");   // alone, as committed
            File.WriteAllText(Path.Combine(harvesting, "deeper", "2026-01-16-0700.hpr.xml"), "<HarvestedProduction />");
            File.WriteAllText(Path.Combine(samples, "A", "forwarding", "2026-01-16-1146.fpr.xml"), "<ForwardedProduction />");
        }

        // T023 - US2-1, FR-018, R11a: without the variable, every contract's Harvesting documents, each once:
        // a plain XML only when it has no .gz twin; nothing from Forwarding or deeper folders
        [Fact]
        public void Read_WithoutAFolder_ItShould_ReadTheSamplesHarvestingDocumentsOnce()
        {
            // Arrange
            using TemporaryFolder samples = TemporaryFolder.Create();   // deleted when the test ends
            Stage(samples.Path);

            // Act
            List<string> names = [.. RealDocuments.Read(null, samples.Path).Select(document => document.Name)];

            // Assert
            Assert.Equal(["A/2026-01-14-1525.hpr.gz", "A/2026-01-15-0910.hpr.xml"], names);
        }

        // T023 - US2-2: with the variable, only its folder's files, as today; the samples are not read
        [Fact]
        public void Read_WithAFolder_ItShould_ReadOnlyThatFolder()
        {
            // Arrange
            using TemporaryFolder samples = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            Stage(samples.Path);
            File.WriteAllText(Path.Combine(folder.Path, "real.hpr"), "<HarvestedProduction />");
            Directory.CreateDirectory(Path.Combine(folder.Path, "deeper"));
            File.WriteAllText(Path.Combine(folder.Path, "deeper", "ignored.hpr"), "<HarvestedProduction />");

            // Act
            List<string> names = [.. RealDocuments.Read(folder.Path, samples.Path).Select(document => document.Name)];

            // Assert
            Assert.Equal(["real.hpr"], names);
        }

        // T023 - US2-1, R18: the repository's samples are found from the test assembly, and they are
        // Harvesting documents
        [Fact]
        public void SamplesFolder_ForThisRepository_ItShould_HoldHarvestingDocuments()
        {
            // Act
            string? samples = RealDocuments.SamplesFolder;

            // Assert
            Assert.NotNull(samples);
            int documents = 0;

            // One document in memory at a time; the local samples are about 500 MB of XML
            foreach ((string name, string xml) in RealDocuments.Read(null, samples))
            {
                documents++;
                Assert.True(XDocument.Parse(xml).Root!.Name.LocalName == "HarvestedProduction", name);
            }

            Assert.True(documents > 0, "There are no samples.");
        }

        // T023 - R18: [RealDocumentFact] runs whenever the samples are there, the variable set or not
        [Fact]
        public void RealDocumentFact_WithTheSamples_ItShould_NotSkip()
        {
            // Act
            RealDocumentFactAttribute fact = new();

            // Assert
            Assert.Null(fact.Skip);
        }
    }

    /// <summary>
    /// A new, empty folder under the system's temporary folder for one test, deleted with everything in it when
    /// disposed: tests create it with <c>using</c>, so it is gone when the test ends, passed or failed
    /// </summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        /// <summary>
        /// A new, empty folder, deleted when the returned value is disposed
        /// </summary>
        public static TemporaryFolder Create() => new(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "forestry-stanford-" + Guid.NewGuid().ToString("N")));

        private TemporaryFolder(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
