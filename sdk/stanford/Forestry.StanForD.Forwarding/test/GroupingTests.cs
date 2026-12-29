using System.Reflection;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1, its independent test: what has been put at a landing, per delivery, with every
    /// trip counted once however many documents repeat it (tasks.md T021, US1-4, FR-004, FR-006)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package. The grouping here
    /// is the one the README will show
    /// </remarks>
    public sealed class GroupingTests
    {
        /// <summary>
        /// What has been put at each landing: copies removed by StanForD's keys, then grouped by the landing and the
        /// delivery's values, never by the delivery key
        /// </summary>
        private static List<AtLanding> Landings(IEnumerable<PartialLoad> partialLoads) =>
            [.. partialLoads
                .DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey))
                .GroupBy(partialLoad => (
                    partialLoad.OperationalContractNumber,
                    partialLoad.MachineKey,
                    partialLoad.ObjectKey,
                    partialLoad.LocationKey,
                    partialLoad.DeliveryInfo,
                    partialLoad.DeliveryDestination))
                .Select(delivery => new AtLanding(
                    delivery.Key.OperationalContractNumber,
                    delivery.Key.LocationKey,
                    delivery.Key.DeliveryInfo,
                    delivery.Key.DeliveryDestination,
                    delivery.Sum(partialLoad => partialLoad.VolumeUnderBark),
                    delivery.Select(partialLoad => partialLoad.LoadKey).Distinct().Count(),
                    delivery.Max(partialLoad => partialLoad.UnloadingTime)))];

        // T021 - US1: two documents, the second repeating the first; 10.5 + 9 + 8.75 of one delivery, 4.25 of the other
        [Fact]
        public void TwoDocuments_ItShould_AddUpToWhatWasPutAtTheLanding()
        {
            // Arrange
            List<PartialLoad> partialLoads =
            [
                .. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding)),
                .. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext)),
            ];

            // Act
            List<AtLanding> landings = Landings(partialLoads);

            // Assert
            Assert.Equal(7, partialLoads.Count);
            Assert.Equal(
                [
                    new AtLanding("10000001", 181, "104-1", "Example terminal", 28.25m, 3, new DateTimeOffset(2026, 5, 4, 15, 45, 0, TimeSpan.Zero)),
                    new AtLanding("10000001", 181, "100-1", "Example industry", 4.25m, 1, new DateTimeOffset(2026, 5, 4, 12, 30, 0, TimeSpan.Zero)),
                ],
                landings);
        }

        // T021 - US1-4, FR-006: some machines start delivery keys again in every document, so key 3 can be birch in one
        // and conifer in the next; grouped by values they stay apart
        [Fact]
        public void OneDeliveryKeyForTwoDeliveries_ItShould_BeKeptApart()
        {
            // Arrange
            string birch = WithDeliveryThree("104-1", "4798");
            string conifer = WithDeliveryThree("100-1", "4898");

            // Act
            List<PartialLoad> partialLoads = [Fragment.PartialLoads(birch)[0], Fragment.PartialLoads(conifer)[0]];
            List<AtLanding> landings = Landings(partialLoads);

            // Assert
            Assert.All(partialLoads, partialLoad => Assert.Equal(3, partialLoad.DeliveryKey));
            Assert.Equal(["104-1", "100-1"], landings.Select(landing => landing.DeliveryInfo));
        }

        // T021 - FR-004: a copy has the same values as the first, except the time its document was made
        [Fact]
        public void CopyInTheNextDocument_ItShould_HaveTheSameValues()
        {
            // Arrange
            PartialLoad first = Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding))[0];
            PropertyInfo[] members = typeof(PartialLoad).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            // Act
            PartialLoad copy = Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext))[0];
            string[] different = [.. members.Where(member => !Equals(member.GetValue(first), member.GetValue(copy))).Select(member => member.Name)];

            // Assert
            Assert.Equal([nameof(PartialLoad.ForwardingCreationTime)], different);
        }

        /// <summary>
        /// The document with its first delivery under key 3 and this <c>DeliveryInfo</c>, and its first load under this
        /// key
        /// </summary>
        private static string WithDeliveryThree(string deliveryInfo, string loadKey)
        {
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            xml = Fragment.WithValue(xml, "DeliveryDefinition", "DeliveryInfo", deliveryInfo);
            xml = Fragment.WithValue(xml, "Load", "LoadKey", loadKey);

            return xml.Replace("<DeliveryKey>1</DeliveryKey>", "<DeliveryKey>3</DeliveryKey>", StringComparison.Ordinal);
        }

        /// <summary>
        /// One delivery at one landing: what, where to, how much, on how many trips, and when last
        /// </summary>
        private sealed record AtLanding(
            string Contract, int LocationKey, string DeliveryInfo, string DeliveryDestination, decimal? VolumeUnderBark, int Trips, DateTimeOffset Latest);
    }
}
