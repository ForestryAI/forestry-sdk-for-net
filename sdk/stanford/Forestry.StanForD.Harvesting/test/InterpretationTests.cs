using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fixtures;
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
    /// StanForD's distinct <c>Id</c>s.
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
            Assert.All(metrics, metric => Assert.All(members, member => Assert.False(member(metric) is null or "" or 0, metric.Id)));
            Assert.Equal(metrics.Select(metric => metric.Id).Distinct(StringComparer.Ordinal).Count(), metrics.Select(identity).Distinct().Count());
        }

        // T050 - SC-003: StanForD's, the machine key and the keys, which Id is made of
        [Fact]
        public void StanForD_ItShould_BeBuiltFromMembers()
        {
            // Arrange
            (List<Stem> stems, List<Log> logs) = Samples.Value;

            // Act, Assert
            AssertIdentities(stems, stem => (stem.MachineKey, stem.StemKey), stem => stem.MachineKey, stem => stem.StemKey);
            AssertIdentities(logs, log => (log.MachineKey, log.StemKey, log.LogKey), log => log.MachineKey, log => log.StemKey, log => log.LogKey);
            Assert.All(stems, stem => Assert.Equal(Identification.Create(stem.MachineKey, stem.StemKey), stem.Id));
            Assert.All(logs, log => Assert.Equal(Identification.Create(log.MachineKey, log.StemKey, log.LogKey), log.Id));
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
    }
}
