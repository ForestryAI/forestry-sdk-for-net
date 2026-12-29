using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fixtures;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 3 (#200): every interpretation of a stem's or log's identity is built from its
    /// members alone, without the document (tasks.md T050, SC-003, <c>data-model.md</c> "Interpretations from members
    /// alone")
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6), over the committed masked samples; it fails until T052-T053 put
    /// <c>MachineKey</c> and <c>MachineOwnerID</c> on the stems and logs. Each interpretation's identities are as many as
    /// StanForD's.
    /// <para>
    /// Only the members an identity is built from must be set. The values that check it, or name the machine, are
    /// members that may be empty as the document writes them: a stem's DBH is 0, "not measured", on some stems, and
    /// every sample writes an empty <c>MachineOwnerID</c> (found at T054).
    /// </para>
    /// </remarks>
    public sealed class InterpretationTests
    {
        private static readonly Lazy<(List<Stem> Stems, List<Log> Logs)> Samples = new(() =>
        {
            List<Telemetry> telemetries = [];

            foreach (string name in SampleCounts.Committed.Keys)
            {
                string xml = File.ReadAllText(Path.Combine(RealDocuments.SamplesFolder!, name));
                telemetries.AddRange(TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting()));
            }

            return ([.. telemetries.OfType<Stem>()], [.. telemetries.OfType<Log>()]);
        });

        private static void AssertIdentities<TMetric, TIdentity>(List<TMetric> metrics, Func<TMetric, TIdentity> identity, params Func<TMetric, object>[] members)
            where TMetric : Metric
        {
            Assert.NotEmpty(metrics);
            Assert.All(metrics, metric => Assert.All(members, member => Assert.False(member(metric) is null or "" or 0, $"{StanForDs(metric)}")));
            Assert.Equal(metrics.Select(StanForDs).Distinct().Count(), metrics.Select(identity).Distinct().Count());
        }

        /// <summary>
        /// StanForD's members, which every interpretation is compared with; a stem has no log key
        /// </summary>
        private static (string MachineKey, int StemKey, int? LogKey) StanForDs(Metric metric) => metric switch
        {
            Stem stem => (stem.MachineKey, stem.StemKey, null),
            Log log => (log.MachineKey, log.StemKey, log.LogKey),
            _ => throw new ArgumentOutOfRangeException(nameof(metric)),
        };

        // T050 - SC-003: StanForD's, the machine key and the keys
        [Fact]
        public void StanForD_ItShould_BeBuiltFromMembers()
        {
            // Arrange
            (List<Stem> stems, List<Log> logs) = Samples.Value;

            // Act, Assert
            AssertIdentities(stems, stem => (stem.MachineKey, stem.StemKey), stem => stem.MachineKey, stem => stem.StemKey);
            AssertIdentities(logs, log => (log.MachineKey, log.StemKey, log.LogKey), log => log.MachineKey, log => log.StemKey, log => log.LogKey);
        }

        // T050 - SC-003: papiNet use case 05, keys only: the machine, object and stem keys; a log adds its log key
        // (developer, 2026-12-10)
        [Fact]
        public void PapiNet_ItShould_BeBuiltFromMembers()
        {
            // Arrange
            (List<Stem> stems, List<Log> logs) = Samples.Value;

            // Act, Assert
            AssertIdentities(
                stems,
                stem => (stem.MachineKey, stem.ObjectKey, stem.StemKey),
                stem => stem.MachineKey, stem => stem.ObjectKey, stem => stem.StemKey);
            AssertIdentities(
                logs,
                log => (log.MachineKey, log.ObjectKey, log.StemKey, log.LogKey),
                log => log.MachineKey, log => log.ObjectKey, log => log.StemKey, log => log.LogKey);
        }

        // T050 - SC-003: Forestry AI's, the contract, the machine user id and the keys, checked by the stem number and
        // measurements
        [Fact]
        public void ForestryAI_ItShould_BeBuiltFromMembers()
        {
            // Arrange
            (List<Stem> stems, List<Log> logs) = Samples.Value;

            // Act, Assert
            AssertIdentities(
                stems,
                stem => (stem.OperationalContractNumber, stem.MachineUserID, stem.StemKey),
                stem => stem.OperationalContractNumber, stem => stem.MachineUserID, stem => stem.StemKey);
            AssertIdentities(
                logs,
                log => (log.OperationalContractNumber, log.MachineUserID, log.StemKey, log.LogKey),
                log => log.OperationalContractNumber, log => log.MachineUserID, log => log.StemKey, log => log.LogKey);
        }

        // StanForD spec 005, T007 - US1-3, C1: another machine, with a key and a user id of its own, wrote equal stem and log
        // keys on the same contract
        [Theory]
        [InlineData("stanford")]
        [InlineData("papinet")]
        [InlineData("forestry-ai")]
        public void TwoMachinesWithEqualKeys_ItShould_BeToldApart(string interpretation)
        {
            // Arrange
            string first = Fragment.Read(Fragment.MinimalHarvesting);
            string second = first
                .Replace($"<MachineKey>{Fragment.MachineKey:D}</MachineKey>", "<MachineKey>0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d</MachineKey>", StringComparison.Ordinal)
                .Replace(">EX-H01</MachineUserID>", ">EX-H02</MachineUserID>", StringComparison.Ordinal);
            string Identification(Telemetry metric) => (interpretation, metric) switch
            {
                ("stanford", Stem stem) => $"{stem.MachineKey} | {stem.StemKey}",
                ("stanford", Log log) => $"{log.MachineKey} | {log.StemKey} | {log.LogKey}",
                ("papinet", Stem stem) => $"{stem.MachineKey} | {stem.ObjectKey} | {stem.StemKey}",
                ("papinet", Log log) => $"{log.MachineKey} | {log.ObjectKey} | {log.StemKey} | {log.LogKey}",
                (_, Stem stem) => $"{stem.OperationalContractNumber} | {stem.MachineUserID} | {stem.StemKey}",
                (_, Log log) => $"{log.OperationalContractNumber} | {log.MachineUserID} | {log.StemKey} | {log.LogKey}",
                _ => throw new ArgumentOutOfRangeException(nameof(metric)),
            };

            // Act
            HashSet<string> ofFirst = [.. TelemetrySerialization.Deserialize(first, new DeserializeXmlOptions().AddHarvesting()).Select(Identification)];
            HashSet<string> ofSecond = [.. TelemetrySerialization.Deserialize(second, new DeserializeXmlOptions().AddHarvesting()).Select(Identification)];

            // Assert: two stems and three logs of each
            Assert.Equal((5, 5), (ofFirst.Count, ofSecond.Count));
            Assert.Empty(ofFirst.Intersect(ofSecond, StringComparer.Ordinal));
        }
    }
}
