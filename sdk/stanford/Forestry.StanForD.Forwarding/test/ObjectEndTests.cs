using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 3: an object with an end date gives one <c>ObjectEnd</c>, and one without gives none,
    /// so "is it finished?" is whether a row exists (tasks.md T043, US3-1 to US3-4, FR-010, R40, R52)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T046 and T047 build <c>ObjectEnd</c>
    /// </remarks>
    public sealed class ObjectEndTests
    {
        private const string Start = "<StartDate>2026-05-04T06:10:00+02:00</StartDate>";

        private const string End = "<EndDate>2026-05-05T12:30:00+02:00</EndDate>";

        /// <summary>
        /// A fragment with an end date on its first object, written after the start date as StanForD says
        /// </summary>
        private static string Ended(string fragment = Fragment.MinimalForwarding)
        {
            string xml = Fragment.Read(fragment);
            int end = xml.IndexOf(Start, StringComparison.Ordinal) + Start.Length;

            return xml.Insert(end, End);
        }

        private static string WithoutLoads(string xml) => Regex.Replace(xml, "<Load>.*?</Load>", string.Empty, RegexOptions.Singleline);

        private static List<ObjectEnd> Ends(string xml, Action<ForwardingOptions>? configure = null) =>
            [.. Fragment.Deserialize(xml, configure).OfType<ObjectEnd>()];

        // T043 - US3-1, FR-010: the object, its contract and machine, and the dates in UTC
        [Fact]
        public void ObjectWithAnEndDate_ItShould_GiveOneEnd()
        {
            // Arrange
            string xml = Ended();

            // Act
            ObjectEnd end = Assert.Single(Ends(xml));

            // Assert
            Assert.Equal((Fragment.MachineKey, 182), (end.MachineKey, end.ObjectKey));
            Assert.Equal(("10000001", "Example object", "EX-OBJECT-1"), (end.OperationalContractNumber, end.ObjectName, end.ObjectUserID));
            Assert.Equal(("EX-F01", "EX-OWNER", "0000000001"), (end.MachineUserID, end.MachineOwnerID, end.LoggingContractorBusinessID));
            Assert.True(end.EndDate.EqualsExact(new DateTimeOffset(2026, 5, 5, 10, 30, 0, TimeSpan.Zero)));
            Assert.True(end.StartDate!.Value.EqualsExact(new DateTimeOffset(2026, 5, 4, 4, 10, 0, TimeSpan.Zero)));
            Assert.Equal(TimeSpan.Zero, end.ForwardingCreationTime.Offset);
            Assert.Equal(Fragment.PartialLoads(xml)[0].ForwardingCreationTime, end.ForwardingCreationTime);
        }

        // T043 - US3-2, and US3's independent test: two documents of one object, only the second with an end date
        [Fact]
        public void EndDateInTheSecondDocumentOnly_ItShould_GiveOneEndFromBoth()
        {
            // Arrange
            string first = Fragment.Read(Fragment.MinimalForwarding);
            string second = Ended(Fragment.MinimalForwardingNext);

            // Act
            List<ObjectEnd> fromFirst = Ends(first);
            List<ObjectEnd> fromSecond = Ends(second);

            // Assert
            Assert.Empty(fromFirst);
            Assert.Single(fromSecond);
        }

        // T043 - US3-3, FR-010: the last document may have no loads; the end is all it gives
        [Fact]
        public void EndDateWithoutLoads_ItShould_StillGiveTheEnd()
        {
            // Arrange
            string xml = WithoutLoads(Ended());

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(xml);

            // Assert
            Assert.Equal(182, Assert.IsType<ObjectEnd>(Assert.Single(telemetries)).ObjectKey);
        }

        // T043 - FR-010: an end date changes nothing about the partial loads, and comes out before them
        [Fact]
        public void EndDate_ItShould_LeaveThePartialLoadsAsTheyAre()
        {
            // Arrange
            List<string> without = [.. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding)).Select(partialLoad => partialLoad.Id)];

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(Ended());

            // Assert
            Assert.IsType<ObjectEnd>(telemetries[0]);
            Assert.Equal(without, telemetries.Skip(1).Cast<PartialLoad>().Select(partialLoad => partialLoad.Id));
        }

        // T043 - US3-4: a delivery's end date at a landing is not the object's; more loads came after most of them
        [Fact]
        public void ForwardEndDate_ItShould_NotBeUsed()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding).Replace("</Machine>", """
                <ForwardingStatus>
                  <LocationKey>181</LocationKey>
                  <DeliveryKey>1</DeliveryKey>
                  <ForwardStartDate>2026-05-04T14:30:00+02:00</ForwardStartDate>
                  <ForwardEndDate>2026-05-04T15:10:00+02:00</ForwardEndDate>
                </ForwardingStatus>
                </Machine>
                """, StringComparison.Ordinal);

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(xml);

            // Assert
            Assert.Equal(3, telemetries.Count);
            Assert.All(telemetries, telemetry => Assert.IsType<PartialLoad>(telemetry));
        }

        // T043 - FR-011, S0: an empty end date says nothing: no end, rather than one in the year 1
        [Theory]
        [InlineData("<EndDate></EndDate>")]
        [InlineData("<EndDate />")]
        public void EmptyEndDate_ItShould_GiveNoEnd(string empty)
        {
            // Arrange
            string xml = Ended().Replace(End, empty, StringComparison.Ordinal);

            // Act
            List<ObjectEnd> ends = Ends(xml);

            // Assert
            Assert.Empty(ends);
        }

        // T043 - FR-011: StanForD lets the start date be left out
        [Theory]
        [InlineData("")]
        [InlineData("<StartDate></StartDate>")]
        public void MissingStartDate_ItShould_BeNull(string start)
        {
            // Arrange
            string xml = Ended().Replace(Start, start, StringComparison.Ordinal);

            // Act
            ObjectEnd end = Assert.Single(Ends(xml));

            // Assert
            Assert.Null(end.StartDate);
        }

        // T043 - edge case "several objects": each object ends by itself
        [Fact]
        public void OneOfTwoObjectsEnded_ItShould_GiveThatObjectsEnd()
        {
            // Arrange
            string one = Ended(Fragment.TwoContracts);
            string both = Fragment.Read(Fragment.TwoContracts).Replace(Start, Start + End, StringComparison.Ordinal);

            // Act
            List<ObjectEnd> fromOne = Ends(one);
            List<ObjectEnd> fromBoth = Ends(both);

            // Assert
            Assert.Equal(["10000001"], fromOne.Select(end => end.OperationalContractNumber));
            Assert.Equal([(182, "10000001"), (192, "10000002")], fromBoth.Select(end => (end.ObjectKey, end.OperationalContractNumber)));
        }

        // T043 - FR-002, R52: {MachineKey}_{ObjectKey}. A machine that always writes object key 1 gives the same Id on two
        // contracts, so copies are removed by Id and contract
        [Fact]
        public void ObjectKey1OnTwoContracts_ItShould_GiveTheSameIdWithDifferentContracts()
        {
            // Arrange
            string first = Ended().Replace("<ObjectKey>182</ObjectKey>", "<ObjectKey>1</ObjectKey>", StringComparison.Ordinal);
            string second = first.Replace("10000001", "10000002", StringComparison.Ordinal);

            // Act
            List<ObjectEnd> ends = [.. Ends(first), .. Ends(first), .. Ends(second)];

            // Assert
            Assert.All(ends, end => Assert.Equal($"{Fragment.MachineKey}_1", end.Id));
            Assert.Equal(["10000001", "10000002"], ends.DistinctBy(end => (end.Id, end.OperationalContractNumber)).Select(end => end.OperationalContractNumber));
        }

        // T043 - FR-002, R47: another identification replaces StanForD's here too, and sees the members it may need
        [Fact]
        public void ReplacedIdentification_ItShould_BuildTheEndsId()
        {
            // Arrange
            string xml = Ended();

            // Act
            ObjectEnd end = Assert.Single(Ends(xml, forwarding => forwarding.MetricIdentification = new ByContract()));

            // Assert
            Assert.Equal("10000001/182 by EX-F01, 2026-05-05", end.Id);
        }

        // T043 - R40: a harvester's document can have an end date too, but says nothing about forwarding
        [Fact]
        public void HarvestingDocumentWithAnEndDate_ItShould_GiveNothing()
        {
            // Arrange
            string xml = $"""
                <HarvestedProduction xmlns="urn:skogforsk:stanford2010" messageType="hpr">
                  <HarvestedProductionHeader><CreationDate>2026-05-04T16:00:00+02:00</CreationDate></HarvestedProductionHeader>
                  <Machine>
                    <MachineKey>{Fragment.MachineKey}</MachineKey>
                    <MachineUserID>EX-H01</MachineUserID>
                    <ObjectDefinition><ContractNumber>10000001</ContractNumber><ObjectKey>182</ObjectKey>{Start}{End}</ObjectDefinition>
                  </Machine>
                </HarvestedProduction>
                """;

            // Act
            List<Telemetry> telemetries = Fragment.Deserialize(xml);

            // Assert
            Assert.Empty(telemetries);
        }

        // T043 - FR-013, S0: what an end cannot do without fails, missing or empty, also in a document without loads
        [Theory]
        [InlineData("Machine", "MachineKey", false)]
        [InlineData("Machine", "MachineKey", true)]
        [InlineData("ObjectDefinition", "ObjectKey", false)]
        [InlineData("ObjectDefinition", "ObjectKey", true)]
        [InlineData("ForwardedProductionHeader", "CreationDate", false)]
        [InlineData("ForwardedProductionHeader", "CreationDate", true)]
        public void MissingRequiredElement_ItShould_FailNamingIt(string parent, string element, bool empty)
        {
            // Arrange
            string xml = WithoutLoads(Ended());
            xml = empty ? Fragment.WithValue(xml, parent, element, string.Empty) : Fragment.Without(xml, parent, element);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains(element, exception.Message, StringComparison.Ordinal);
        }

        // T043 - FR-014: the machine's user id and the contract follow the same settings as for partial loads
        [Fact]
        public void MissingMachineUserIDAndContract_ItShould_FollowTheSettings()
        {
            // Arrange
            string withoutUserID = Fragment.Without(WithoutLoads(Ended()), "Machine", "MachineUserID");
            string withoutContract = Fragment.Without(WithoutLoads(Ended()), "ObjectDefinition", "ContractNumber");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(withoutUserID));
            ObjectEnd noUserID = Assert.Single(Ends(withoutUserID, forwarding => forwarding.MachineUserIDMissing = PolicyReaction.Ignore));
            ObjectEnd noContract = Assert.Single(Ends(withoutContract, forwarding => forwarding.ContractNumberMissing = PolicyReaction.Ignore));

            // Assert
            Assert.Contains("MachineUserIDMissing", exception.Message, StringComparison.Ordinal);
            Assert.Equal(string.Empty, noUserID.MachineUserID);
            Assert.Equal(string.Empty, noContract.OperationalContractNumber);
        }

        // T043 - FR-015: written as JSON Lines, an end is one line with every member; a missing start date is null
        [Fact]
        public void ObjectEnd_WrittenAsJsonLines_ItShould_BeOneLine()
        {
            // Arrange
            ObjectEnd end = Assert.Single(Ends(Ended().Replace(Start, string.Empty, StringComparison.Ordinal)));
            using MemoryStream output = new();

            // Act
            TelemetrySerialization.Serialize(end, output, new SerializeJsonLinesOptions().AddForwarding());
            JsonElement line = JsonDocument.Parse(Encoding.UTF8.GetString(output.ToArray())).RootElement;

            // Assert
            Assert.Equal(typeof(ObjectEnd).GetProperties().Select(member => member.Name).Order(StringComparer.Ordinal), line.EnumerateObject().Select(member => member.Name).Order(StringComparer.Ordinal));
            Assert.Equal((end.Id, 182), (line.GetProperty("Id").GetString(), line.GetProperty("ObjectKey").GetInt32()));
            Assert.Equal(end.EndDate, line.GetProperty("EndDate").GetDateTimeOffset());
            Assert.Equal(JsonValueKind.Null, line.GetProperty("StartDate").ValueKind);
        }

        /// <summary>
        /// An identification of the test's own, with the contract in it
        /// </summary>
        private sealed class ByContract : MetricIdentification
        {
            public override string PartialLoadId(PartialLoad partialLoad) => StanForD.PartialLoadId(partialLoad);

            public override string ObjectEndId(ObjectEnd objectEnd) =>
                $"{objectEnd.OperationalContractNumber}/{objectEnd.ObjectKey} by {objectEnd.MachineUserID}, {objectEnd.EndDate:yyyy-MM-dd}";
        }
    }
}
