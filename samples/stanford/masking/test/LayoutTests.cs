using System.IO.Compression;
using System.Xml.Linq;
using Xunit;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 1 (#155): a masking run over a staging folder: the layout of the masked
    /// documents, their names, and fixed-depth reading (tasks.md T012, FR-002, FR-003, FR-010, R11a, R15)
    /// </summary>
    /// <remarks>
    /// The staging folder is built in a temporary directory from the handwritten fragments, so no real
    /// document is ever read.
    /// </remarks>
    public sealed class LayoutTests
    {
        /// <summary>
        /// A staging folder with one made-up contract "A": two Harvesting, one Forwarding, one quality-control
        /// document; a deeper folder; a Forwarding document in the Harvesting folder
        /// </summary>
        private static void Stage(string staging)
        {
            string contract = Path.Combine(staging, "A");
            Directory.CreateDirectory(Path.Combine(contract, "harvesting", "deeper"));
            Directory.CreateDirectory(Path.Combine(contract, "forwarding"));
            Directory.CreateDirectory(Path.Combine(contract, "harvesting-quality"));
            File.WriteAllText(Path.Combine(contract, "harvesting", "first.hpr"), Fragment.Text("Harvesting.xml"));
            WriteGzip(Path.Combine(contract, "harvesting", "next.hpr.gz"), Fragment.Text("HarvestingNext.xml"));
            File.WriteAllText(Path.Combine(contract, "harvesting", "deeper", "ignored.hpr"), Fragment.Text("Harvesting.xml"));
            File.WriteAllText(Path.Combine(contract, "harvesting", "misplaced.fpr"), Fragment.Text("Forwarding.xml"));
            File.WriteAllText(Path.Combine(contract, "forwarding", "load.fpr"), Fragment.Text("Forwarding.xml"));
            File.WriteAllText(Path.Combine(contract, "harvesting-quality", "control.hqc"), Fragment.Text("QualityControl.xml"));
        }

        private static void WriteGzip(string path, string text)
        {
            using GZipStream gzip = new(File.Create(path), CompressionLevel.Optimal);
            using StreamWriter writer = new(gzip);
            writer.Write(text);
        }

        // T012 - US1-1, FR-002, FR-003, R15: <masked contract>/<message>/<yyyy-MM-dd-HHmm>.<ext>.gz and the smallest also as plain XML
        [Fact]
        public void Run_ForAStagedContract_ItShould_WriteTheMaskedLayout()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            Stage(staging.Path);

            // Act
            MaskingSummary summary = MaskingRun.Run(staging.Path, ["A"], output.Path);

            // Assert
            string contract = Assert.Single(Directory.GetDirectories(output.Path));
            Assert.Matches("^[0-9]{8}$", Path.GetFileName(contract));
            Assert.Equal(["2026-01-14-1525.hpr.gz", "2026-01-15-0910.hpr.gz", "2026-01-15-0910.hpr.xml"], Directory.GetFiles(Path.Combine(contract, "harvesting")).Select(Path.GetFileName).Order());
            Assert.Equal(["2026-01-16-1146.fpr.gz", "2026-01-16-1146.fpr.xml"], Directory.GetFiles(Path.Combine(contract, "forwarding")).Select(Path.GetFileName).Order());
            Assert.Equal(["2026-01-13-1430.hqc.gz", "2026-01-13-1430.hqc.xml"], Directory.GetFiles(Path.Combine(contract, "harvesting-quality")).Select(Path.GetFileName).Order());
            Assert.Equal(4, summary.Masked);
        }

        // T012 - R11a: no recursive search; a file of the wrong message is reported, not masked
        [Fact]
        public void Run_ForADeeperFolderAndAMisplacedFile_ItShould_IgnoreAndReportThem()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            Stage(staging.Path);

            // Act
            MaskingSummary summary = MaskingRun.Run(staging.Path, ["A"], output.Path);

            // Assert
            Assert.Contains(summary.Reported, report => report.Contains("misplaced.fpr", StringComparison.Ordinal));
            Assert.DoesNotContain(summary.Reported, report => report.Contains("ignored.hpr", StringComparison.Ordinal));
            Assert.Empty(Directory.GetDirectories(Path.Combine(Assert.Single(Directory.GetDirectories(output.Path)), "harvesting")));
        }

        // T012 - FR-010, R11: the mapping is written at the top of the staging folder
        [Fact]
        public void Run_ForAStagedContract_ItShould_WriteTheMappingIntoTheStagingFolder()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            Stage(staging.Path);

            // Act
            MaskingRun.Run(staging.Path, ["A"], output.Path);

            // Assert
            Assert.True(File.Exists(Path.Combine(staging.Path, "mapping.json")));
            Assert.Empty(Directory.GetFiles(output.Path, "mapping.json", SearchOption.AllDirectories));
        }

        // T012 - R15: the plain XML is the smallest document (HarvestingNext.xml), the same as its .gz
        [Fact]
        public void Run_ForAStagedContract_ItShould_WriteTheSmallestDocumentAsPlainXml()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            Stage(staging.Path);

            // Act
            MaskingRun.Run(staging.Path, ["A"], output.Path);

            // Assert
            string harvesting = Path.Combine(Assert.Single(Directory.GetDirectories(output.Path)), "harvesting");
            using GZipStream gzip = new(File.OpenRead(Path.Combine(harvesting, "2026-01-15-0910.hpr.gz")), CompressionMode.Decompress);
            using StreamReader reader = new(gzip);
            Assert.Equal(File.ReadAllText(Path.Combine(harvesting, "2026-01-15-0910.hpr.xml")), reader.ReadToEnd());
            Assert.Equal("HarvestedProduction", XDocument.Load(Path.Combine(harvesting, "2026-01-15-0910.hpr.xml")).Root!.Name.LocalName);
        }

        // T012 - R15: --plain none writes no plain XML
        [Fact]
        public void Run_WithoutPlainCopies_ItShould_WriteOnlyGzipDocuments()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            Stage(staging.Path);

            // Act
            MaskingSummary summary = MaskingRun.Run(staging.Path, ["A"], output.Path, PlainCopy.None);

            // Assert
            Assert.Equal(4, summary.Masked);
            Assert.Empty(Directory.GetFiles(output.Path, "*.xml", SearchOption.AllDirectories));
        }
    }
}
