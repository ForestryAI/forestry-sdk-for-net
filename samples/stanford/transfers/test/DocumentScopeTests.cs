using System.IO.Compression;
using Xunit;

namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// ADX spec 004, Phase 1 (#224), T005: a StanForD document's scope (contract and machine, as the upload client's)
    /// and creation time, read from its start (research R6). Fixtures are small masked documents of made-up values
    /// </summary>
    public class DocumentScopeTests
    {
        private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");

        /// <summary>
        /// T005: the creation date is read with its offset
        /// </summary>
        [Fact]
        public void Read_ForADocument_ItShould_GiveTheCreationDateWithItsOffset()
        {
            // Arrange
            string path = Fixture("harvesting.hpr.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal(new DateTimeOffset(2026, 1, 14, 7, 25, 29, TimeSpan.FromHours(1)).AddTicks(2357632), scope.Created);
        }

        /// <summary>
        /// T005: the machine is its <c>MachineUserID</c>, with an <c>agency</c> attribute or without
        /// </summary>
        [Theory]
        [InlineData("harvesting.hpr.xml", "1001")]
        [InlineData("forwarding.fpr.xml", "2002")]
        public void Read_ForADocumentWithAMachineUserId_ItShould_GiveIt(string fixture, string expected)
        {
            // Arrange
            string path = Fixture(fixture);

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal(expected, scope.Machine);
        }

        /// <summary>
        /// T005: without a <c>MachineUserID</c>, the machine is its <c>MachineKey</c>
        /// </summary>
        [Fact]
        public void Read_ForADocumentWithoutAMachineUserId_ItShould_GiveTheMachineKey()
        {
            // Arrange
            string path = Fixture("no-machine-user-id.fpr.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal("100000000000000003", scope.Machine);
        }

        /// <summary>
        /// T005: the contract is the document's <c>ContractNumber</c>, coming after the machine
        /// </summary>
        [Fact]
        public void Read_ForADocument_ItShould_GiveItsContractNumber()
        {
            // Arrange
            string path = Fixture("harvesting.hpr.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal("00000001", scope.Contract);
        }

        /// <summary>
        /// T005: with several objects, the first <c>ContractNumber</c> is the document's
        /// </summary>
        [Fact]
        public void Read_ForADocumentWithTwoContracts_ItShould_GiveTheFirst()
        {
            // Arrange
            string path = Fixture("two-contracts.hpr.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal("00000001", scope.Contract);
        }

        /// <summary>
        /// T005: reading stops once the creation date, contract and machine are found: a document cut after them reads
        /// </summary>
        [Fact]
        public void Read_ForADocumentCutAfterItsScope_ItShould_StopBeforeTheCut()
        {
            // Arrange
            string path = Fixture("cut-after-scope.hpr.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Equal(new DateTimeOffset(2026, 1, 17, 6, 30, 0, TimeSpan.FromHours(1)), scope.Created);
            Assert.Equal("00000001", scope.Contract);
            Assert.Equal("1001", scope.Machine);
        }

        /// <summary>
        /// T005, R6 edge case: a document without a creation date gives none; it is counted, not measured
        /// </summary>
        [Fact]
        public void Read_ForADocumentWithoutACreationDate_ItShould_GiveNone()
        {
            // Arrange
            string path = Fixture("no-creation-date.hqc.xml");

            // Act
            DocumentScope scope = DocumentScope.Read(path);

            // Assert
            Assert.Null(scope.Created);
            Assert.Equal("00000001", scope.Contract);
            Assert.Equal("1001", scope.Machine);
        }

        /// <summary>
        /// T005: a gzipped document is read through decompression, as the samples are stored
        /// </summary>
        [Fact]
        public void Read_ForAGzippedDocument_ItShould_ReadItThroughDecompression()
        {
            // Arrange
            string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.hpr.gz");

            using (FileStream file = File.Create(path))
            using (GZipStream gzip = new(file, CompressionLevel.Fastest))
            {
                gzip.Write(File.ReadAllBytes(Fixture("harvesting.hpr.xml")));
            }

            // Act
            DocumentScope scope;

            try
            {
                scope = DocumentScope.Read(path);
            }
            finally
            {
                File.Delete(path);
            }

            // Assert
            Assert.Equal("00000001", scope.Contract);
            Assert.Equal("1001", scope.Machine);
            Assert.NotNull(scope.Created);
        }

        /// <summary>
        /// T005, R6: every masked sample has a creation date, a contract and a machine (checked 2026-12-15: 515 documents)
        /// </summary>
        [Fact]
        public void Read_ForEveryMaskedSample_ItShould_GiveACreationDateContractAndMachine()
        {
            // Arrange
            string documents = Path.Combine(FindRepository(), "samples", "stanford", "documents");
            string[] paths = [.. Directory.EnumerateFiles(documents, "*.gz", SearchOption.AllDirectories)];

            // Act
            DocumentScope[] scopes = [.. paths.Select(DocumentScope.Read)];

            // Assert
            Assert.Equal(515, scopes.Length);
            Assert.All(scopes, scope =>
            {
                Assert.NotNull(scope.Created);
                Assert.False(string.IsNullOrEmpty(scope.Contract));
                Assert.False(string.IsNullOrEmpty(scope.Machine));
            });
        }

        private static string Fixture(string name) => Path.Combine(Fixtures, name);

        private static string FindRepository()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, ".git")))
                {
                    return folder.FullName;
                }
            }

            throw new DirectoryNotFoundException("The repository was not found above the test's folder.");
        }
    }
}
