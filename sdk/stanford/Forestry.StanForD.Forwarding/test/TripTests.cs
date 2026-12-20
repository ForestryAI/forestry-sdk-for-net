using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 5: each partial load carries its trip, and the trip's distance is counted once
    /// (tasks.md T049, US5-1, US5-2, FR-009)
    /// </summary>
    /// <remarks>
    /// User Story 1 copies the trip already, so these tests pass as they are written: they are reviewed as what the
    /// package promises (C6)
    /// </remarks>
    public sealed class TripTests
    {
        private const string Operator = "<OperatorDefinition>";

        /// <summary>
        /// Another operator, with key 5
        /// </summary>
        private const string OtherOperator = """
            <OperatorDefinition>
              <OperatorKey>5</OperatorKey>
              <OperatorUserID>EX-OPERATOR-2</OperatorUserID>
              <ContactInformation><BusinessName>Another example forwarding</BusinessName></ContactInformation>
            </OperatorDefinition>
            """;

        /// <summary>
        /// The second load's element with another text, or without the element when <paramref name="replacement"/> is empty
        /// </summary>
        private static string InSecondLoad(string xml, string written, string replacement)
        {
            int second = xml.IndexOf("<LoadKey>4799</LoadKey>", StringComparison.Ordinal);
            int start = xml.IndexOf(written, second, StringComparison.Ordinal);
            Assert.True(second >= 0 && start >= 0, $"The fragment's second load has no {written}.");

            return string.Concat(xml.AsSpan(0, start), replacement, xml.AsSpan(start + written.Length));
        }

        /// <summary>
        /// The distance driven, counted once per trip: a trip is a machine and a load key
        /// </summary>
        private static int Distance(IEnumerable<PartialLoad> partialLoads) =>
            partialLoads.DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey)).Sum(trip => trip.DistanceFromLastUnloading ?? 0);

        // T049 - US5-1: a load of two partial loads: both have the trip's key, number, operator, time and distance
        [Fact]
        public void PartialLoadsOfOneLoad_ItShould_BothHaveTheTrip()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> trip = [.. Fragment.PartialLoads(xml).Where(partialLoad => partialLoad.LoadKey == 4798)];

            // Assert
            Assert.Equal([1, 2], trip.Select(partialLoad => partialLoad.PartialLoadKey));
            Assert.All(trip, partialLoad =>
            {
                Assert.Equal((1L, 489), (partialLoad.LoadNumber, partialLoad.DistanceFromLastUnloading));
                Assert.Equal((4, "Example forwarding", "EX-OPERATOR"), (partialLoad.OperatorKey, partialLoad.OperatorBusinessName, partialLoad.OperatorUserID));
                Assert.True(partialLoad.UnloadingTime.EqualsExact(new DateTimeOffset(2026, 5, 4, 12, 30, 0, TimeSpan.Zero)));
            });
        }

        // T049 - US5-2, FR-009: the distance is on every partial load of the trip, so adding them all up is too much
        [Fact]
        public void Distance_ItShould_BeCountedOncePerTrip()
        {
            // Arrange
            List<PartialLoad> partialLoads = Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding));

            // Act
            int perTrip = Distance(partialLoads);
            int perPartialLoad = partialLoads.Sum(partialLoad => partialLoad.DistanceFromLastUnloading ?? 0);

            // Assert
            Assert.Equal(489 + 512, perTrip);
            Assert.Equal(489 + 489 + 512, perPartialLoad);
        }

        // T049 - FR-004: the next document repeats the trips, which count once all the same
        [Fact]
        public void TripsRepeatedInTheNextDocument_ItShould_CountOnce()
        {
            // Arrange
            List<PartialLoad> first = Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding));
            List<PartialLoad> next = Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext));

            // Act
            int both = Distance([.. first, .. next]);

            // Assert
            Assert.Equal(Distance(next), both);
            Assert.True(both > Distance(first));
        }

        // T049 - FR-009: a load key is unique for its machine only, so two machines' loads are two trips
        [Fact]
        public void SameLoadKeyOnTwoMachines_ItShould_BeTwoTrips()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            string other = Fragment.WithValue(xml, "Machine", "MachineKey", "9d8c7b6a-5f4e-4d3c-8b2a-1f0e9d8c7b6a");

            // Act
            List<PartialLoad> partialLoads = [.. Fragment.PartialLoads(xml), .. Fragment.PartialLoads(other)];

            // Assert
            Assert.Equal(2 * (489 + 512), Distance(partialLoads));
        }

        // T049 - FR-011, S0: the second load has no distance and another operator; nothing of the first is carried over
        [Fact]
        public void SecondLoad_ItShould_HaveNothingOfTheFirst()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            xml = xml.Insert(xml.IndexOf(Operator, StringComparison.Ordinal), OtherOperator);
            xml = InSecondLoad(xml, "<DistanceFromLastUnloading>512</DistanceFromLastUnloading>", string.Empty);
            xml = InSecondLoad(xml, "<OperatorKey>4</OperatorKey>", "<OperatorKey>5</OperatorKey>");

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal([489, 489, null], partialLoads.Select(partialLoad => partialLoad.DistanceFromLastUnloading));
            Assert.Equal([1L, 1L, 2L], partialLoads.Select(partialLoad => partialLoad.LoadNumber));
            Assert.Equal(["EX-OPERATOR", "EX-OPERATOR", "EX-OPERATOR-2"], partialLoads.Select(partialLoad => partialLoad.OperatorUserID));
            Assert.Equal("Another example forwarding", partialLoads[2].OperatorBusinessName);
        }

        // T049 - S0: nor the other way round: a load without an operator, let through, does not get the one before it
        [Fact]
        public void SecondLoadWithoutAnOperator_ItShould_NotGetTheFirstLoads()
        {
            // Arrange
            string xml = InSecondLoad(Fragment.Read(Fragment.MinimalForwarding), "<OperatorKey>4</OperatorKey>", string.Empty);

            // Act
            PartialLoad last = Fragment.PartialLoads(xml, forwarding => forwarding.OperatorMissing = PolicyReaction.Ignore)[2];

            // Assert
            Assert.Equal((0, "", ""), (last.OperatorKey, last.OperatorBusinessName, last.OperatorUserID));
        }

        // T049 - FR-011: a distance of 0 is a distance, e.g. two landings beside each other; only a missing one is null
        [Fact]
        public void WrittenDistanceOfZero_ItShould_StayZero()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Load", "DistanceFromLastUnloading", "0");

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(0, partialLoad.DistanceFromLastUnloading);
        }

        // T049 - R41: some machines write the load key, 18 digits, as the load number too
        [Fact]
        public void EighteenDigitLoadNumber_ItShould_KeepEveryDigit()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Load", "LoadNumber", "202601020304050607");

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(202601020304050607L, partialLoad.LoadNumber);
        }
    }
}
