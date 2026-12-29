using Forestry.Serialization;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 005, User Story 1: every interpretation identifies a partial load and an object end by members alone
    /// (tasks.md T006, T007, US1-2, US1-3, FR-004, constitution C1; the members are in the spec's <c>data-model.md</c>)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C6). They pass before <c>Id</c> is removed too: they show that nothing
    /// it held is lost.
    /// </remarks>
    public sealed class InterpretationTests
    {
        public static TheoryData<string> Interpretations => ["stanford", "forestry-ai"];

        /// <summary>
        /// The values of the members an interpretation identifies a metric by. Forestry AI's come with its fingerprint
        /// </summary>
        private static object[] Identification(string interpretation, Telemetry metric) => (interpretation, metric) switch
        {
            ("stanford", PartialLoad load) => [load.MachineKey, load.LoadKey, load.PartialLoadKey],
            ("stanford", ObjectEnd end) => [end.MachineKey, end.ObjectKey],
            ("forestry-ai", PartialLoad load) =>
            [
                load.OperationalContractNumber, load.MachineUserID, load.LoadKey, load.PartialLoadKey,
                load.ObjectKey, load.LocationKey, load.DeliveryKey, load.UnloadingTime,
            ],
            ("forestry-ai", ObjectEnd end) => [end.OperationalContractNumber, end.MachineUserID, end.ObjectKey, end.EndDate],
            _ => throw new ArgumentOutOfRangeException(nameof(interpretation), interpretation, null),
        };

        private static string Text(string interpretation, Telemetry metric) =>
            $"{metric.GetType().Name}: {string.Join(" | ", Identification(interpretation, metric))}";

        // T006 - US1-2, FR-004: over the committed samples, no member an interpretation needs is missing
        [Theory]
        [MemberData(nameof(Interpretations))]
        public void Samples_ItShould_HaveEveryMemberTheInterpretationNeeds(string interpretation)
        {
            // Arrange
            string[] paths = Directory.GetFiles(RealDocuments.SamplesFolder!, "*.fpr.xml", SearchOption.AllDirectories);

            // Act
            List<Telemetry> metrics = [.. paths.SelectMany(path => Fragment.Deserialize(File.ReadAllText(path)))];

            // Assert
            Assert.Equal(8, metrics.OfType<PartialLoad>().Count());
            Assert.NotEmpty(metrics.OfType<ObjectEnd>());
            Assert.All(metrics, metric => Assert.DoesNotContain(
                Identification(interpretation, metric), value => value is "" or 0 or 0L || value is DateTimeOffset time && time == default));
        }

        // T006 - US1-2: the next document repeats three partial loads and adds one, so four are left without duplicates
        [Theory]
        [MemberData(nameof(Interpretations))]
        public void RepeatedPartialLoad_ItShould_HaveTheSameIdentification(string interpretation)
        {
            // Arrange
            List<PartialLoad> partialLoads =
            [
                .. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding)),
                .. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext)),
            ];

            // Act
            int distinct = partialLoads.Select(partialLoad => Text(interpretation, partialLoad)).Distinct(StringComparer.Ordinal).Count();

            // Assert
            Assert.Equal(7, partialLoads.Count);
            Assert.Equal(4, distinct);
        }

        // T007 - US1-3, C1: another machine, with a key and a user id of its own, wrote equal load keys on the same contract
        [Theory]
        [MemberData(nameof(Interpretations))]
        public void TwoMachinesWithEqualKeys_ItShould_BeToldApart(string interpretation)
        {
            // Arrange
            string first = Fragment.Read(Fragment.MinimalForwarding);
            string second = Fragment.WithValue(
                Fragment.WithValue(first, "Machine", "MachineKey", "0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d"), "Machine", "MachineUserID", "EX-F02");

            // Act
            HashSet<string> ofFirst = [.. Fragment.PartialLoads(first).Select(partialLoad => Text(interpretation, partialLoad))];
            HashSet<string> ofSecond = [.. Fragment.PartialLoads(second).Select(partialLoad => Text(interpretation, partialLoad))];

            // Assert
            Assert.Equal((3, 3), (ofFirst.Count, ofSecond.Count));
            Assert.Empty(ofFirst.Intersect(ofSecond, StringComparer.Ordinal));
        }
    }
}
