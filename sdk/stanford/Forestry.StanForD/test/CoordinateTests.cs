using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 004, what both messages share: StanForD writes a coordinate without a sign and names its half of
    /// the earth in a category, and <c>TryGetSigned</c> puts the two together (tasks.md T005, R43)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T010 moves the two types here. The values are
    /// made up.
    /// </remarks>
    public sealed class CoordinateTests
    {
        // T005 - R43: north is positive, south negative
        [Theory]
        [InlineData("North", 12.5)]
        [InlineData("South", -12.5)]
        public void Latitude_WithAKnownCategory_ItShould_BeSigned(string category, double expected)
        {
            // Arrange
            Latitude latitude = new() { LatitudeCategory = category, Value = 12.5m };

            // Act
            bool known = latitude.TryGetSigned(out decimal degrees);

            // Assert
            Assert.True(known);
            Assert.Equal((decimal)expected, degrees);
        }

        // T005 - R43: east is positive, west negative
        [Theory]
        [InlineData("East", 34.5)]
        [InlineData("West", -34.5)]
        public void Longitude_WithAKnownCategory_ItShould_BeSigned(string category, double expected)
        {
            // Arrange
            Longitude longitude = new() { LongitudeCategory = category, Value = 34.5m };

            // Act
            bool known = longitude.TryGetSigned(out decimal degrees);

            // Assert
            Assert.True(known);
            Assert.Equal((decimal)expected, degrees);
        }

        // T005 - S0: a category StanForD does not define is not guessed; the caller decides what happens
        [Theory]
        [InlineData("")]
        [InlineData("north")]
        [InlineData("East")]
        public void Latitude_WithAnotherCategory_ItShould_NotBeSigned(string category)
        {
            // Arrange
            Latitude latitude = new() { LatitudeCategory = category, Value = 12.5m };

            // Act
            bool known = latitude.TryGetSigned(out decimal degrees);

            // Assert
            Assert.False(known);
            Assert.Equal(0m, degrees);
        }

        // T005 - S0: the same for a longitude
        [Theory]
        [InlineData("")]
        [InlineData("east")]
        [InlineData("North")]
        public void Longitude_WithAnotherCategory_ItShould_NotBeSigned(string category)
        {
            // Arrange
            Longitude longitude = new() { LongitudeCategory = category, Value = 34.5m };

            // Act
            bool known = longitude.TryGetSigned(out decimal degrees);

            // Assert
            Assert.False(known);
            Assert.Equal(0m, degrees);
        }
    }
}
