using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: where a landing is, with the sign its category gives, or nothing at all
    /// (tasks.md T033, US2-3, FR-005, FR-014)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it passes once T037 is built
    /// </remarks>
    public sealed class CoordinateTests
    {
        private static string WithCategories(string latitude, string longitude) =>
            Fragment.Read(Fragment.DescribedAndBare)
                .Replace("latitudeCategory=\"North\"", $"latitudeCategory=\"{latitude}\"", StringComparison.Ordinal)
                .Replace("longitudeCategory=\"East\"", $"longitudeCategory=\"{longitude}\"", StringComparison.Ordinal);

        // T033 - FR-005: StanForD writes absolute values; south and west are negative, as on a stem
        [Theory]
        [InlineData("North", "East", 58.5, 20.25)]
        [InlineData("South", "West", -58.5, -20.25)]
        public void LandingCoordinates_ItShould_BeSignedByTheirCategories(string latitude, string longitude, double signedLatitude, double signedLongitude)
        {
            // Arrange
            string xml = WithCategories(latitude, longitude);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal((decimal)signedLatitude, partialLoad.LocationLatitude);
            Assert.Equal((decimal)signedLongitude, partialLoad.LocationLongitude);
            Assert.Equal(CoordinateReferenceSystem.WGS84, partialLoad.CoordinateReferenceSystem);
        }

        // T033 - FR-005: version 4.1 writes the reference system once, on the document's root element; earlier versions, all
        // the samples among them, write it on the coordinates
        [Fact]
        public void ReferenceSystemOnTheCoordinates_ItShould_BeReadToo()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.DescribedAndBare)
                .Replace(" coordinateReferenceSystem=\"WGS84\"", string.Empty, StringComparison.Ordinal)
                .Replace("receiverPosition=\"Base machine\"", "receiverPosition=\"Base machine position\" coordinateReferenceSystem=\"WGS84\"", StringComparison.Ordinal);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal(CoordinateReferenceSystem.WGS84, partialLoads[0].CoordinateReferenceSystem);
            Assert.Null(partialLoads[2].CoordinateReferenceSystem);
        }

        // T033 - US2-3: 0, 0 is a place in the sea, not a missing landing
        [Fact]
        public void LandingWithoutCoordinates_ItShould_HaveNone()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.All(partialLoads, partialLoad =>
            {
                Assert.Null(partialLoad.LocationLatitude);
                Assert.Null(partialLoad.LocationLongitude);
                Assert.Null(partialLoad.CoordinateReferenceSystem);
            });
        }

        // T033 - FR-014: a direction StanForD does not define fails, naming it and the landing
        [Theory]
        [InlineData("Up", "East", "Latitude", "Up")]
        [InlineData("North", "Down", "Longitude", "Down")]
        public void UnknownDirection_ItShould_FailNamingIt(string latitude, string longitude, string element, string category)
        {
            // Arrange
            string xml = WithCategories(latitude, longitude);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains(element, exception.Message, StringComparison.Ordinal);
            Assert.Contains($"\"{category}\"", exception.Message, StringComparison.Ordinal);
            Assert.Contains("LocationDefinition", exception.Message, StringComparison.Ordinal);
        }

        // T033 - FR-014, S0: ignored, the landing has no place at all; half a coordinate would be a wrong one
        [Fact]
        public void UnknownDirection_WhenIgnored_ItShould_LeaveNoCoordinates()
        {
            // Arrange
            string xml = WithCategories("Up", "East");

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml, forwarding => forwarding.Unmatched = UnmatchedOccurrence.Ignore)[0];

            // Assert
            Assert.Null(partialLoad.LocationLatitude);
            Assert.Null(partialLoad.LocationLongitude);
            Assert.Null(partialLoad.CoordinateReferenceSystem);
        }
    }
}
