using Xunit;

namespace Forestry.Samples.StanForD.Harvesting.Tests
{
    /// <summary>
    /// ADX spec 004 (#228), T030, research R7: the masked Harvesting documents are found oldest first by their creation
    /// time, read from each document, not by their names
    /// </summary>
    public sealed class HarvestingDocumentsTests
    {
        /// <summary>
        /// A small Harvesting document of made-up values, with <paramref name="created"/> as its creation date or none
        /// </summary>
        private static void Write(string documents, string contract, string name, string? created)
        {
            string folder = Path.Combine(documents, contract, "harvesting");
            Directory.CreateDirectory(folder);
            string date = created is null ? "" : $"<CreationDate>{created}</CreationDate>";
            File.WriteAllText(Path.Combine(folder, name), $"""
                <?xml version="1.0" encoding="utf-8"?>
                <HarvestedProduction messageType="hpr" version="3.5" xmlns="urn:skogforsk:stanford2010">
                  <HarvestedProductionHeader>{date}</HarvestedProductionHeader>
                  <Machine machineCategory="Harvester">
                    <MachineKey>00000000-0000-0000-0000-000000000001</MachineKey>
                    <MachineUserID>1001</MachineUserID>
                    <ObjectDefinition><ObjectKey>1</ObjectKey><ContractNumber>{contract}</ContractNumber></ObjectDefinition>
                  </Machine>
                </HarvestedProduction>
                """);
        }

        /// <summary>
        /// Scenario 1: by name <c>...-1605-2</c> comes before <c>...-1605</c> (<c>-</c> sorts before <c>.</c>), though
        /// it was created later
        /// </summary>
        [Fact]
        public void Find_WhenNamesAndCreationTimesDisagree_ItShould_OrderByCreationTime()
        {
            // Arrange
            using TemporaryFolder documents = TemporaryFolder.Create();
            Write(documents.Path, "00000001", "2026-01-14-1605-2.hpr.xml", "2026-01-14T16:05:50+01:00");
            Write(documents.Path, "00000001", "2026-01-14-1605.hpr.xml", "2026-01-14T16:05:10+01:00");

            // Act
            List<(string Name, string Path)> found = HarvestingDocuments.Find(documents.Path, contract: null);

            // Assert
            Assert.Equal(["00000001/2026-01-14-1605.hpr.xml", "00000001/2026-01-14-1605-2.hpr.xml"], found.Select(file => file.Name));
        }

        /// <summary>
        /// Across contracts, by the instant: a time written at +03:00 can come before one written at +01:00
        /// </summary>
        [Fact]
        public void Find_AcrossContracts_ItShould_OrderByTheInstant()
        {
            // Arrange: 08:00+01:00 is 07:00 UTC; 09:30+03:00 is 06:30 UTC
            using TemporaryFolder documents = TemporaryFolder.Create();
            Write(documents.Path, "00000001", "a.hpr.xml", "2026-01-14T08:00:00+01:00");
            Write(documents.Path, "00000002", "b.hpr.xml", "2026-01-14T09:30:00+03:00");

            // Act
            List<(string Name, string Path)> found = HarvestingDocuments.Find(documents.Path, contract: null);

            // Assert
            Assert.Equal(["00000002/b.hpr.xml", "00000001/a.hpr.xml"], found.Select(file => file.Name));
        }

        /// <summary>
        /// The same creation time: by name, as before
        /// </summary>
        [Fact]
        public void Find_WhenCreatedAtTheSameTime_ItShould_OrderByName()
        {
            // Arrange
            using TemporaryFolder documents = TemporaryFolder.Create();
            Write(documents.Path, "00000002", "b.hpr.xml", "2026-01-14T08:00:00+01:00");
            Write(documents.Path, "00000001", "a.hpr.xml", "2026-01-14T08:00:00+01:00");

            // Act
            List<(string Name, string Path)> found = HarvestingDocuments.Find(documents.Path, contract: null);

            // Assert
            Assert.Equal(["00000001/a.hpr.xml", "00000002/b.hpr.xml"], found.Select(file => file.Name));
        }

        /// <summary>
        /// A document without a creation date comes last, by name among those without one
        /// </summary>
        [Fact]
        public void Find_WithoutACreationDate_ItShould_ComeLast()
        {
            // Arrange
            using TemporaryFolder documents = TemporaryFolder.Create();
            Write(documents.Path, "00000001", "0-undated.hpr.xml", created: null);
            Write(documents.Path, "00000001", "9-dated.hpr.xml", "2026-01-14T08:00:00+01:00");

            // Act
            List<(string Name, string Path)> found = HarvestingDocuments.Find(documents.Path, contract: null);

            // Assert
            Assert.Equal(["00000001/9-dated.hpr.xml", "00000001/0-undated.hpr.xml"], found.Select(file => file.Name));
        }
    }
}
