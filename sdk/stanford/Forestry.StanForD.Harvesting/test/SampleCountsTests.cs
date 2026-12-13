using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 1 (#188): through Forestry.StanForD.Harvesting, the masked samples give as many
    /// stems and logs as before the move (tasks.md T008, US1-1, SC-006, quickstart 1)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once US1 moves <c>Stem</c>, <c>Log</c>,
    /// <c>AddHarvesting</c> and <c>RealDocuments</c> here (T013, T014). The counts were taken before anything moved
    /// (T003, <see cref="SampleCounts"/>). A committed sample is read as its plain XML, even where its compressed twin
    /// is also present locally.
    /// </remarks>
    public sealed class SampleCountsTests
    {
        private static (int Stems, int Logs) Count(string xml)
        {
            List<Telemetry> telemetries = [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting())];
            return (telemetries.OfType<Stem>().Count(), telemetries.OfType<Log>().Count());
        }

        public static TheoryData<string> Committed => [.. SampleCounts.Committed.Keys];

        // T008 - US1-1, SC-006: each committed sample, as many stems and logs as before the move
        [Theory]
        [MemberData(nameof(Committed))]
        public void CommittedSample_ThroughHarvesting_ItShould_GiveTheStemsAndLogsOfBeforeTheMove(string name)
        {
            // Arrange
            string path = Path.Combine(RealDocuments.SamplesFolder!, name);
            string xml = File.ReadAllText(path);

            // Act
            (int stems, int logs) = Count(xml);

            // Assert
            Assert.Equal(SampleCounts.Committed[name], (stems, logs));
        }

        // T008 - SC-006: all local masked documents (the compressed whole contracts, kept outside git), the totals of
        // before the move
        [LocalSamplesFact]
        public void LocalSamples_ThroughHarvesting_ItShould_GiveTheTotalsOfBeforeTheMove()
        {
            // Arrange: one document in memory at a time; the local samples are about 500 MB of XML
            int documents = 0;

            // Act
            int stems = 0, logs = 0;

            foreach ((_, string xml) in RealDocuments.Read(null, RealDocuments.SamplesFolder))
            {
                documents++;
                (int documentStems, int documentLogs) = Count(xml);
                stems += documentStems;
                logs += documentLogs;
            }

            // Assert
            Assert.Equal(SampleCounts.Local, (documents, stems, logs));
        }
    }

    /// <summary>
    /// A test over the local masked documents: skipped unless <c>samples/stanford/documents</c> holds the compressed
    /// whole contracts, which only the developer's machine has
    /// </summary>
    public sealed class LocalSamplesFactAttribute : FactAttribute
    {
        public LocalSamplesFactAttribute()
        {
            string? samples = RealDocuments.SamplesFolder;
            int compressed = samples is null ? 0 : Directory.EnumerateFiles(samples, "*.hpr.gz", SearchOption.AllDirectories).Count();

            if (compressed < SampleCounts.Local.Documents)
            {
                Skip = $"samples/stanford/documents holds {compressed} compressed Harvesting documents, not the {SampleCounts.Local.Documents} local ones.";
            }
        }
    }
}
