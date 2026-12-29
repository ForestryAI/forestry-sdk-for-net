using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: what the document does not say is <c>null</c> or empty, never 0, and what it says
    /// is kept as written (tasks.md T031, US2-1, US2-2, US2-4, FR-011, FR-012)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it passes once T036-T038 are built
    /// </remarks>
    public sealed class MissingTests
    {
        // T031 - US2's independent test: a landing with everything, and one with only what StanForD requires
        [Fact]
        public void BareLanding_ItShould_LeaveNullAndEmptyWhatTheDescribedOneFillsIn()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.DescribedAndBare);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);
            PartialLoad described = partialLoads[0];
            PartialLoad bare = partialLoads[2];

            // Assert
            Assert.Equal(("Example landing", "By the gate", "Class 3"), (described.LocationName, described.LocationInfo, described.RoadCondition));
            Assert.Equal((58.5m, 20.25m), (described.LocationLatitude, described.LocationLongitude));
            Assert.Equal((10.5m, 8400m, 120, 489), (described.VolumeUnderBark, described.GreenMassUnloading, described.EstimatedNumberOfLogs, described.DistanceFromLastUnloading));

            Assert.Equal((183, "EX-LANDING-3"), (bare.LocationKey, bare.LocationUserID));
            Assert.Equal(("", "", ""), (bare.LocationName, bare.LocationInfo, bare.RoadCondition));
            Assert.Null(bare.LocationLatitude);
            Assert.Null(bare.LocationLongitude);
            Assert.Null(bare.CoordinateReferenceSystem);
            Assert.Null(bare.DistanceFromLastUnloading);
            Assert.All(Amounts(bare), amount => Assert.Null(amount.Value));
        }

        // T031 - US2-2: dashes are not a road condition, but they are what the document says
        [Fact]
        public void RoadConditionOfDashes_ItShould_BeKeptAsWritten()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal("----", partialLoad.RoadCondition);
        }

        // T031 - FR-012: free text is neither trimmed nor changed
        [Theory]
        [InlineData("LocationDefinition", "RoadCondition", " class 3,  narrow ")]
        [InlineData("DeliveryDefinition", "DeliveryInfo", " 104-1")]
        [InlineData("DeliveryDefinition", "DeliveryDestination", "Example TERMINAL å")]
        public void FreeText_ItShould_BeKeptAsWritten(string parent, string element, string text)
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), parent, element, text);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(text, typeof(PartialLoad).GetProperty(element)!.GetValue(partialLoad));
        }

        // T031 - US2-4: only a volume under bark; the other amounts are not 0
        [Fact]
        public void VolumeUnderBarkOnly_ItShould_LeaveTheOtherAmountsNull()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(["VolumeUnderBark"], Amounts(partialLoad).Where(amount => amount.Value is not null).Select(amount => amount.Member));
        }

        // T031 - FR-011: some machines write a volume of 0; that is a value, and stays one
        [Fact]
        public void WrittenZero_ItShould_StayZero()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "PartialLoad", "LoadVolume", "0");

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(0m, partialLoad.VolumeUnderBark);
        }

        // T031 - FR-011, S0: an element with nothing in it says nothing: null, not 0
        [Theory]
        [InlineData("Load", "DistanceFromLastUnloading")]
        [InlineData("PartialLoad", "LoadVolume")]
        [InlineData("PartialLoad", "LoadGreenMass")]
        [InlineData("PartialLoad", "LoadNumberOfItems")]
        [InlineData("DeliveryDefinition", "Density")]
        public void EmptyNumber_ItShould_BeNull(string parent, string element)
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.DescribedAndBare), parent, element, string.Empty);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];
            object? value = element switch
            {
                "DistanceFromLastUnloading" => partialLoad.DistanceFromLastUnloading,
                "LoadVolume" => partialLoad.VolumeUnderBark,
                "LoadGreenMass" => partialLoad.GreenMassUnloading,
                "LoadNumberOfItems" => partialLoad.EstimatedNumberOfLogs,
                _ => partialLoad.DeliveryDensity,
            };

            // Assert
            Assert.Null(value);
        }

        // T037 - S0: an empty latitude or longitude is not a place on the equator or the prime meridian
        [Theory]
        [InlineData("North\">58.5<", "North\"><")]
        [InlineData("East\">20.25<", "East\"><")]
        public void EmptyCoordinate_ItShould_LeaveNoCoordinates(string written, string emptied)
        {
            // Arrange
            string xml = Fragment.Read(Fragment.DescribedAndBare);
            Assert.Contains(written, xml, StringComparison.Ordinal);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml.Replace(written, emptied, StringComparison.Ordinal))[0];

            // Assert
            Assert.Null(partialLoad.LocationLatitude);
            Assert.Null(partialLoad.LocationLongitude);
            Assert.Null(partialLoad.CoordinateReferenceSystem);
        }

        // T031 - FR-013, S0: an empty key or time is as missing as no element; read as 0 or the year 1 it would be a wrong
        // key, landing or date
        [Theory]
        [InlineData("Machine", "MachineKey")]
        [InlineData("Load", "LoadKey")]
        [InlineData("Load", "UnloadingTime")]
        [InlineData("Load", "OperatorKey")]
        [InlineData("Load", "LoadNumber")]
        [InlineData("PartialLoad", "PartialLoadKey")]
        [InlineData("PartialLoad", "LocationKey")]
        [InlineData("PartialLoad", "DeliveryKey")]
        [InlineData("LocationDefinition", "ObjectKey")]
        [InlineData("ForwardedProductionHeader", "CreationDate")]
        public void EmptyRequiredElement_ItShould_FailNamingIt(string parent, string element)
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), parent, element, string.Empty);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains($"no {element}", exception.Message.Replace("ForwardedProductionHeader/", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }

        private static (string Member, object? Value)[] Amounts(PartialLoad partialLoad) =>
        [
            (nameof(PartialLoad.VolumeUnderBark), partialLoad.VolumeUnderBark),
            (nameof(PartialLoad.VolumeOverBark), partialLoad.VolumeOverBark),
            (nameof(PartialLoad.BundleVolume), partialLoad.BundleVolume),
            (nameof(PartialLoad.LooseVolume), partialLoad.LooseVolume),
            (nameof(PartialLoad.WholeTreeVolume), partialLoad.WholeTreeVolume),
            (nameof(PartialLoad.GreenMassLoading), partialLoad.GreenMassLoading),
            (nameof(PartialLoad.GreenMassUnloading), partialLoad.GreenMassUnloading),
            (nameof(PartialLoad.EstimatedNumberOfLogs), partialLoad.EstimatedNumberOfLogs),
            (nameof(PartialLoad.NumberOfBundles), partialLoad.NumberOfBundles),
        ];
    }
}
