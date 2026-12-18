using Forestry.Serialization;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: a partial load carries its landing, its delivery, its contract, its amount and
    /// its time, so nobody has to join anything (tasks.md T017, US1-1, US1-5, FR-005 to FR-008)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package
    /// </remarks>
    public sealed class PartialLoadTests
    {
        // T017 - US1-1, FR-001: one partial load per PartialLoad element, and nothing else comes out
        [Fact]
        public void ForwardingDocument_ItShould_GiveItsPartialLoadsOnly()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(xml);

            // Assert
            Assert.Equal(3, telemetries.Count);
            Assert.All(telemetries, telemetry => Assert.IsType<PartialLoad>(telemetry));
            Assert.Equal(
                [(4798L, 1), (4798L, 2), (4799L, 1)],
                telemetries.OfType<PartialLoad>().Select(partialLoad => (partialLoad.LoadKey, partialLoad.PartialLoadKey)));
        }

        // T017 - US1-1, FR-005: the landing it was put at, its free text as written
        [Fact]
        public void PartialLoad_ItShould_HaveItsLanding()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(181, partialLoad.LocationKey);
            Assert.Equal("EX-LANDING-1", partialLoad.LocationUserID);
            Assert.Equal("Example landing", partialLoad.LocationName);
            Assert.Equal("By the gate", partialLoad.LocationInfo);
            Assert.Equal("----", partialLoad.RoadCondition);
        }

        // T017 - US1-1, FR-006: the delivery each partial load is for, not the load's first one
        [Fact]
        public void PartialLoadsOfOneLoad_ItShould_EachHaveTheirOwnDelivery()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal(
                [(1, "104-1", "Example terminal"), (2, "100-1", "Example industry"), (1, "104-1", "Example terminal")],
                partialLoads.Select(partialLoad => (partialLoad.DeliveryKey, partialLoad.DeliveryInfo, partialLoad.DeliveryDestination)));
            Assert.Equal("Birch pulpwood", partialLoads[0].DeliveryName);
            Assert.Equal("EX-DELIVERY-1", partialLoads[0].DeliveryUserID);
            Assert.Equal("1", partialLoads[0].DeliveryVersion);
        }

        // T017 - US1-1, FR-007: the object and its contract, found through the landing
        [Fact]
        public void PartialLoad_ItShould_HaveTheContractOfItsLandingsObject()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal("10000001", partialLoad.OperationalContractNumber);
            Assert.Equal(182, partialLoad.ObjectKey);
            Assert.Equal("Example object", partialLoad.ObjectName);
            Assert.Equal("EX-OBJECT-1", partialLoad.ObjectUserID);
        }

        // T017 - FR-007, spec edge cases: one trip can serve two contracts, and one object can have several landings
        [Fact]
        public void PartialLoadsAtLandingsOfTwoObjects_ItShould_EachHaveTheirOwnContract()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.TwoContracts);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal(
                [
                    (4801L, 181, "Example landing", 182, "10000001"),
                    (4801L, 183, "Second landing", 182, "10000001"),
                    (4801L, 191, "Other contract", 192, "10000002"),
                ],
                partialLoads.Select(partialLoad => (
                    partialLoad.LoadKey,
                    partialLoad.LocationKey,
                    partialLoad.LocationName,
                    partialLoad.ObjectKey,
                    partialLoad.OperationalContractNumber)));
        }

        // T017 - FR-007: the machine, named as on Stem and Log
        [Fact]
        public void PartialLoad_ItShould_HaveItsMachine()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(Fragment.MachineKey, partialLoad.MachineKey);
            Assert.Equal("EX-F01", partialLoad.MachineUserID);
            Assert.Equal("EX-OWNER", partialLoad.MachineOwnerID);
            Assert.Equal("0000000001", partialLoad.LoggingContractorBusinessID);
        }

        // T017 - US1-1, FR-008, R50: its own volume under bark, with the document's units
        [Fact]
        public void PartialLoad_ItShould_HaveItsVolumeUnderBarkAndItsUnits()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal([10.5m, 4.25m, 9m], partialLoads.Select(partialLoad => partialLoad.VolumeUnderBark));
            Assert.All(partialLoads, partialLoad =>
            {
                Assert.Equal("m3", partialLoad.VolumeUnit);
                Assert.Equal("kg", partialLoad.WeightUnit);
            });
        }

        // T017 - US1-5, FR-007: 14:30+02:00 is 12:30 UTC, and the document's creation time is in UTC too
        [Fact]
        public void PartialLoad_ItShould_HaveItsTimesInUtc()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(new DateTimeOffset(2026, 5, 4, 12, 30, 0, TimeSpan.Zero), partialLoad.UnloadingTime);
            Assert.Equal(TimeSpan.Zero, partialLoad.UnloadingTime.Offset);
            Assert.Equal(new DateTimeOffset(2026, 5, 4, 14, 0, 0, TimeSpan.Zero), partialLoad.ForwardingCreationTime);
            Assert.Equal(TimeSpan.Zero, partialLoad.ForwardingCreationTime.Offset);
        }

        // T017 - FR-011, R42: an empty element is an empty text, as a missing one is, never null
        [Fact]
        public void EmptyTexts_ItShould_BeEmptyNotNull()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            foreach ((string parent, string element) in new[]
            {
                ("Machine", "MachineOwnerID"), ("LoggingContractor", "BusinessID"), ("OperatorDefinition", "OperatorUserID"),
                ("OperatorDefinition", "BusinessName"), ("ObjectDefinition", "ObjectName"), ("ObjectDefinition", "ObjectUserID"),
                ("ObjectDefinition", "ContractNumber"), ("LocationDefinition", "LocationUserID"), ("LocationDefinition", "LocationName"),
                ("LocationDefinition", "LocationInfo"), ("LocationDefinition", "RoadCondition"), ("DeliveryDefinition", "DeliveryUserID"),
                ("DeliveryDefinition", "DeliveryName"), ("DeliveryDefinition", "DeliveryInfo"), ("DeliveryDefinition", "DeliveryVersion"),
                ("DeliveryDefinition", "DeliveryDestination"),
            })
            {
                xml = Fragment.WithValue(xml, parent, element, string.Empty);
            }

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml, forwarding => forwarding.ContractNumberMissing = PolicyReaction.Ignore)[0];
            string[] texts =
            [
                .. typeof(PartialLoad).GetProperties()
                    .Where(member => member.PropertyType == typeof(string) && string.IsNullOrEmpty((string?)member.GetValue(partialLoad)))
                    .Select(member => $"{member.Name}:{(member.GetValue(partialLoad) is null ? "null" : "empty")}"),
            ];

            // Assert
            Assert.DoesNotContain(texts, text => text.EndsWith(":null", StringComparison.Ordinal));
            Assert.Contains("RoadCondition:empty", texts);
            Assert.Contains("OperationalContractNumber:empty", texts);
        }

        // T017 - quickstart 11: a harvester's document gives nothing, rather than something wrong
        [Fact]
        public void HarvestingDocument_ItShould_GiveNothing()
        {
            // Arrange
            string xml = $"""
                <HarvestedProduction xmlns="urn:skogforsk:stanford2010" messageType="hpr">
                  <HarvestedProductionHeader><CreationDate>2026-05-04T16:00:00+02:00</CreationDate></HarvestedProductionHeader>
                  <Machine>
                    <MachineKey>{Fragment.MachineKey}</MachineKey>
                    <MachineUserID>EX-H01</MachineUserID>
                    <ObjectDefinition><ContractNumber>10000001</ContractNumber><ObjectKey>182</ObjectKey></ObjectDefinition>
                    <Stem><StemKey>1</StemKey><ObjectKey>182</ObjectKey></Stem>
                  </Machine>
                </HarvestedProduction>
                """;

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(xml);

            // Assert
            Assert.Empty(telemetries);
        }
    }
}
