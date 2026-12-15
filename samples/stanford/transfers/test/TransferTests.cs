using Xunit;

namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// ADX spec 004, User Story 3 (#226), T014: how often machines send documents, measured per kind over the
    /// documents' scopes (contract and machine, as the upload client's) and creation times (research R6)
    /// </summary>
    public class TransferTests
    {
        private static readonly TimeSpan Cet = TimeSpan.FromHours(1);

        // ---- Finding the documents ----

        /// <summary>
        /// T014: documents are found as <c>documents/&lt;folder&gt;/&lt;message&gt;/</c>, the kind from the folder,
        /// gzipped or not, an <c>.xml</c> with a <c>.gz</c> twin skipped
        /// </summary>
        [Fact]
        public void Find_ForTheSamplesLayout_ItShould_GiveEachDocumentOnceWithItsKind()
        {
            // Arrange
            using TemporaryDocuments documents = new();
            documents.Add("00000001", "harvesting", "2026-01-14-0725.hpr.xml", "harvesting.hpr.xml");
            documents.AddGzipped("00000001", "harvesting", "2026-01-14-0725.hpr.gz", "harvesting.hpr.xml");
            documents.AddGzipped("00000001", "forwarding", "2026-01-15-0740.fpr.gz", "forwarding.fpr.xml");
            documents.Add("00000001", "harvesting-quality", "2026-01-14-1702.hqc.xml", "no-creation-date.hqc.xml");

            // Act
            IReadOnlyList<TransferDocument> found = TransferMeasurement.Find(documents.Root);

            // Assert
            Assert.Equal(3, found.Count);
            Assert.Equal(1, found.Count(document => document.Kind == StanForDKind.Harvesting && document.Path.EndsWith(".gz", StringComparison.Ordinal)));
            Assert.Single(found, document => document.Kind == StanForDKind.Forwarding);
            Assert.Single(found, document => document.Kind == StanForDKind.HarvestingQuality);
        }

        /// <summary>
        /// T014, R6: a document's scope is its own contract and machine, not its folder
        /// </summary>
        [Fact]
        public void Find_ForADocumentFiledUnderAnotherContract_ItShould_UseTheContractItNames()
        {
            // Arrange
            using TemporaryDocuments documents = new();
            documents.Add("00000007", "harvesting", "2026-01-14-0725.hpr.xml", "harvesting.hpr.xml");

            // Act
            TransferDocument found = Assert.Single(TransferMeasurement.Find(documents.Root));

            // Assert
            Assert.Equal("00000001", found.Contract);
            Assert.Equal("1001", found.Machine);
        }

        // ---- Counting ----

        /// <summary>
        /// T014: documents, scopes (contract × machine) and contracts with more than one machine
        /// </summary>
        [Fact]
        public void Measure_ForDocumentsOfSeveralScopes_ItShould_CountDocumentsScopesAndContractsWithSeveralMachines()
        {
            // Arrange
            TransferDocument[] documents =
            [
                Document("C1", "M1", At(1, 8)),
                Document("C1", "M1", At(1, 9)),
                Document("C1", "M2", At(1, 10)),
                Document("C2", "M3", At(1, 11)),
            ];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(4, summary.Documents);
            Assert.Equal(3, summary.Scopes);
            Assert.Equal(1, summary.ContractsWithSeveralMachines);
        }

        /// <summary>
        /// T014: gaps are between consecutive documents of one scope, by creation time, never across scopes
        /// </summary>
        [Fact]
        public void Measure_ForTwoScopes_ItShould_MeasureGapsWithinEachScopeOnly()
        {
            // Arrange
            TransferDocument[] documents =
            [
                Document("C1", "M1", At(1, 8)),
                Document("C2", "M2", At(1, 8, 10)),
                Document("C1", "M1", At(1, 9)),
                Document("C2", "M2", At(1, 10, 10)),
            ];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(2, summary.Gaps);
            Assert.Equal(TimeSpan.FromHours(1), summary.ScopeMedians.Minimum);
            Assert.Equal(TimeSpan.FromHours(2), summary.ScopeMedians.Maximum);
        }

        /// <summary>
        /// T014, R6: gaps are between instants, offsets respected: 07:30+01:00 to 07:00Z is 30 minutes
        /// </summary>
        [Fact]
        public void Measure_ForDocumentsWithDifferentOffsets_ItShould_MeasureBetweenInstants()
        {
            // Arrange
            TransferDocument[] documents =
            [
                Document("C1", "M1", new DateTimeOffset(2026, 1, 14, 7, 30, 0, Cet)),
                Document("C1", "M1", new DateTimeOffset(2026, 1, 14, 7, 0, 0, TimeSpan.Zero)),
            ];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(TimeSpan.FromMinutes(30), summary.Median);
        }

        /// <summary>
        /// T014, R6: percentiles by nearest rank on the sorted gaps (rank = ceiling of p × n)
        /// </summary>
        [Fact]
        public void Measure_ForTenGaps_ItShould_GivePercentilesByNearestRank()
        {
            // Arrange: gaps of 1, 2, … 10 minutes
            List<TransferDocument> documents = [Document("C1", "M1", At(1, 8))];
            DateTimeOffset created = At(1, 8);

            for (int minutes = 1; minutes <= 10; minutes++)
            {
                created = created.AddMinutes(minutes);
                documents.Add(Document("C1", "M1", created));
            }

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(10, summary.Gaps);
            Assert.Equal(TimeSpan.FromMinutes(3), summary.Percentile25);
            Assert.Equal(TimeSpan.FromMinutes(5), summary.Median);
            Assert.Equal(TimeSpan.FromMinutes(8), summary.Percentile75);
            Assert.Equal(TimeSpan.FromMinutes(9), summary.Percentile90);
        }

        /// <summary>
        /// T014: gaps under 1 minute and under 5 minutes are counted, each including the shorter
        /// </summary>
        [Fact]
        public void Measure_ForShortGaps_ItShould_CountThoseUnderOneAndFiveMinutes()
        {
            // Arrange: gaps of 30 s, 2 min, 5 min, 1 h
            DateTimeOffset start = At(1, 8);
            TransferDocument[] documents =
            [
                Document("C1", "M1", start),
                Document("C1", "M1", start.AddSeconds(30)),
                Document("C1", "M1", start.AddSeconds(30).AddMinutes(2)),
                Document("C1", "M1", start.AddSeconds(30).AddMinutes(7)),
                Document("C1", "M1", start.AddSeconds(30).AddMinutes(67)),
            ];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Forwarding, documents);

            // Assert
            Assert.Equal(1, summary.UnderOneMinute);
            Assert.Equal(2, summary.UnderFiveMinutes);
        }

        /// <summary>
        /// T014, R6 edge case: two documents with one creation time give a gap of 0
        /// </summary>
        [Fact]
        public void Measure_ForTwoDocumentsCreatedAtOnce_ItShould_GiveAGapOfZero()
        {
            // Arrange
            TransferDocument[] documents = [Document("C1", "M1", At(1, 8)), Document("C1", "M1", At(1, 8))];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Forwarding, documents);

            // Assert
            Assert.Equal(1, summary.Gaps);
            Assert.Equal(TimeSpan.Zero, summary.Median);
            Assert.Equal(1, summary.UnderOneMinute);
        }

        /// <summary>
        /// T014, R6 edge case: a document without a creation date is counted and listed, not measured
        /// </summary>
        [Fact]
        public void Measure_ForADocumentWithoutACreationDate_ItShould_CountAndListItWithoutMeasuringIt()
        {
            // Arrange
            TransferDocument undated = Document("C1", "M1", null, path: "C1/harvesting/undated.hpr.gz");
            TransferDocument[] documents = [Document("C1", "M1", At(1, 8)), undated, Document("C1", "M1", At(1, 9))];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(3, summary.Documents);
            Assert.Equal(1, summary.Gaps);
            Assert.Equal(TimeSpan.FromHours(1), summary.Median);
            Assert.Equal([undated.Path], summary.Undated);
        }

        /// <summary>
        /// T014, R6: shares sent in the morning (08-12), the afternoon (12-16) and off-hours (16-08), by the hour as
        /// written in the document (the machine's local time)
        /// </summary>
        [Fact]
        public void Measure_ForDocumentsAtSeveralHours_ItShould_GiveTheSharesByTimeOfDayAsWritten()
        {
            // Arrange: 07:59, 08:00, 11:59 | 12:00, 15:59 | 16:00, 23:00, 03:00, at +01:00; 08:30 written at +03:00
            TransferDocument[] documents =
            [
                Document("C1", "M1", At(1, 7, 59)),
                Document("C1", "M1", At(1, 8)),
                Document("C1", "M1", At(1, 11, 59)),
                Document("C1", "M1", At(1, 12)),
                Document("C1", "M1", At(1, 15, 59)),
                Document("C1", "M1", At(1, 16)),
                Document("C1", "M1", At(1, 23)),
                Document("C1", "M1", At(2, 3)),
                Document("C2", "M2", new DateTimeOffset(2026, 1, 2, 8, 30, 0, TimeSpan.FromHours(3))),
                Document("C2", "M2", new DateTimeOffset(2026, 1, 2, 13, 0, 0, Cet)),
            ];

            // Act
            TransferSummary summary = TransferMeasurement.Measure(StanForDKind.Harvesting, documents);

            // Assert
            Assert.Equal(0.3, summary.Morning, 3);
            Assert.Equal(0.3, summary.Afternoon, 3);
            Assert.Equal(0.4, summary.OffHours, 3);
        }

        // ---- Writing ----

        /// <summary>
        /// T014, R6: durations rounded to whole minutes; under 60 of them written in minutes, from 60 in hours to one decimal
        /// </summary>
        [Theory]
        [InlineData(0, "0 min")]
        [InlineData(49.4, "49 min")]
        [InlineData(59.6, "1.0 h")]
        [InlineData(60, "1.0 h")]
        [InlineData(104.4, "1.7 h")]
        [InlineData(960, "16.0 h")]
        public void Duration_ForAGap_ItShould_RoundToMinutesOrHours(double minutes, string expected)
        {
            // Arrange
            TimeSpan gap = TimeSpan.FromMinutes(minutes);

            // Act
            string written = TransferTables.Duration(gap);

            // Assert
            Assert.Equal(expected, written);
        }

        private static TransferDocument Document(string contract, string machine, DateTimeOffset? created, string? path = null) =>
            new(StanForDKind.Harvesting, contract, machine, created, path ?? $"{contract}/harvesting/{Guid.NewGuid():N}.hpr.gz");

        private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 1, day, hour, minute, 0, Cet);
    }
}
