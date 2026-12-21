using Xunit;

namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// ADX spec 004, User Story 3 (#226), T015: the transfer tables in the READMEs equal the measurement of the masked
    /// samples, so they are never hand-copied numbers; a table that drifts fails, naming the README and the table
    /// (research R6, FR-010)
    /// </summary>
    public class ReadmeTableTests
    {
        /// <summary>
        /// The READMEs and the tables each shows, from the repository's root
        /// </summary>
        public static TheoryData<string, StanForDKind> Tables() => new()
        {
            { "samples/stanford/README.md", StanForDKind.Harvesting },
            { "samples/stanford/README.md", StanForDKind.Forwarding },
            { "samples/stanford/README.md", StanForDKind.HarvestingQuality },
            { "sdk/stanford/Forestry.StanForD.Harvesting/README.md", StanForDKind.Harvesting },
            { "sdk/stanford/Forestry.StanForD.Forwarding/README.md", StanForDKind.Forwarding },
            { "sdk/stanford/Forestry.StanForD/README.md", StanForDKind.HarvestingQuality },
        };

        /// <summary>
        /// T015, scenario 2 and 3: each README's table equals the measurement of <c>samples/stanford/documents</c>; run
        /// where the whole masked contracts are (<see cref="WholeSamples"/>)
        /// </summary>
        [WholeSamplesTheory]
        [MemberData(nameof(Tables))]
        public void Readme_ForEachTable_ItShould_EqualTheMeasurement(string readme, StanForDKind kind)
        {
            // Arrange
            string root = TestRepository.Root;
            IReadOnlyList<TransferDocument> documents = TransferMeasurement.Find(WholeSamples.Documents);
            string expected = TransferTables.Write(kind, documents);
            string text = File.ReadAllText(Path.Combine(root, readme));

            // Act
            string? difference = TransferTables.Difference(readme, text, kind, expected);

            // Assert
            Assert.Null(difference);
        }

        /// <summary>
        /// T015, FR-010: a table that differs from the measurement is reported naming the README and the table
        /// </summary>
        [Fact]
        public void Difference_ForATableThatDrifted_ItShould_NameTheReadmeAndTheTable()
        {
            // Arrange
            string text = """
                # A README

                <!-- transfers:harvesting -->
                | Documents | 245 |
                <!-- /transfers -->
                """;

            // Act
            string? difference = TransferTables.Difference("samples/stanford/README.md", text, StanForDKind.Harvesting, "| Documents | 246 |");

            // Assert
            Assert.NotNull(difference);
            Assert.Contains("samples/stanford/README.md", difference, StringComparison.Ordinal);
            Assert.Contains("transfers:harvesting", difference, StringComparison.Ordinal);
        }

        /// <summary>
        /// T015: a README without the table's markers is reported, naming the markers it lacks
        /// </summary>
        [Fact]
        public void Difference_ForAReadmeWithoutTheMarkers_ItShould_SaySo()
        {
            // Arrange
            const string Text = "# A README without tables\n";

            // Act
            string? difference = TransferTables.Difference("sdk/stanford/Forestry.StanForD/README.md", Text, StanForDKind.Forwarding, "| Documents | 217 |");

            // Assert
            Assert.NotNull(difference);
            Assert.Contains("<!-- transfers:forwarding -->", difference, StringComparison.Ordinal);
        }

        /// <summary>
        /// T015, R6: <c>--update</c> replaces only what is between a table's markers, keeping the rest of the README
        /// and the other tables
        /// </summary>
        [Fact]
        public void Replace_ForOneTable_ItShould_KeepTheRestOfTheReadme()
        {
            // Arrange
            string text = """
                # Before

                <!-- transfers:harvesting -->
                old harvesting
                <!-- /transfers -->

                Between.

                <!-- transfers:forwarding -->
                old forwarding
                <!-- /transfers -->

                After.
                """;

            // Act
            string replaced = TransferTables.Replace(text, StanForDKind.Harvesting, "new harvesting");

            // Assert
            Assert.Equal(text.Replace("old harvesting", "new harvesting", StringComparison.Ordinal), replaced);
        }

        /// <summary>
        /// T015, R6: a table states its basis from the documents themselves (how many, of how many contracts, which
        /// months), that it is a sample and not an industry average, and how to run it again; no country, company or
        /// date of the run, so the table changes only when the documents do
        /// </summary>
        [Fact]
        public void Write_ForATable_ItShould_StateItsBasisFromTheDocuments()
        {
            // Arrange
            TransferDocument[] documents =
            [
                new(StanForDKind.Harvesting, "C1", "M1", new DateTimeOffset(2026, 1, 14, 8, 0, 0, TimeSpan.FromHours(1)), "a"),
                new(StanForDKind.Harvesting, "C2", "M2", new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.FromHours(1)), "b"),
                new(StanForDKind.Forwarding, "C3", "M3", new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.FromHours(1)), "c"),
            ];

            // Act
            string table = TransferTables.Write(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Contains("2 documents of 2 contracts, January to March 2026", table, StringComparison.Ordinal);
            Assert.Contains("not an industry average", table, StringComparison.Ordinal);
            Assert.Contains("dotnet run --project samples/stanford/transfers/src", table, StringComparison.Ordinal);
            Assert.DoesNotContain("measured on", table, StringComparison.OrdinalIgnoreCase);
        }
    }
}
