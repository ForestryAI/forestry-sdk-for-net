using System.Xml.Linq;
using Xunit;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 1 (#155): coordinates moved far away and rotated per forest object,
    /// distances kept (tasks.md T011, FR-009, research R14, clarification 1)
    /// </summary>
    /// <remarks>
    /// Files: masking runs in memory (<see cref="Fragment.MaskInMemory"/>) unless a test needs folders; those are
    /// <see cref="TemporaryFolder"/>s created with <c>using</c>, deleted when the test ends.
    /// </remarks>
    public sealed class GeographyTests
    {
        private static (XDocument Original, XDocument Masked) Mask(string fragment, MaskingMap map) => Fragment.MaskInMemory(fragment, map);

        // T011 - US1-6: distances between stems stay within 0.5 m of the originals'
        [Fact]
        public void Mask_ForTwoStemsOfOneObject_ItShould_KeepTheirDistance()
        {
            // Act
            (XDocument original, XDocument masked) = Mask("Harvesting.xml", new MaskingMap());

            // Assert
            var before = Fragment.StemCoordinates(original);
            var after = Fragment.StemCoordinates(masked);
            Assert.InRange(Math.Abs(Fragment.Distance(after[0], after[1]) - Fragment.Distance(before[0], before[1])), 0, 0.5);
        }

        // T011 - R14: far away, on open water in the North Atlantic (45-55°N, 20-35°W)
        [Fact]
        public void Mask_ForStemCoordinates_ItShould_MoveThemOntoTheNorthAtlantic()
        {
            // Act
            (XDocument original, XDocument masked) = Mask("Harvesting.xml", new MaskingMap());

            // Assert
            var before = Fragment.StemCoordinates(original);
            var after = Fragment.StemCoordinates(masked);

            for (int i = 0; i < after.Count; i++)
            {
                Assert.InRange(after[i].Latitude, 45, 55);
                Assert.InRange(after[i].Longitude, -35, -20);
                Assert.True(Fragment.Distance(before[i], after[i]) > 1_000_000, "more than 1,000 km from the original");
            }

            Assert.All(masked.Descendants(Fragment.StanForD + "Longitude"), longitude => Assert.Equal("West", longitude.Attribute("longitudeCategory")?.Value));
        }

        // T011 - clarification 1: the shape is turned: the bearing between two stems changes
        [Fact]
        public void Mask_ForTwoStems_ItShould_TurnTheBearingBetweenThem()
        {
            // Act
            (XDocument original, XDocument masked) = Mask("Harvesting.xml", new MaskingMap());

            // Assert
            var before = Fragment.StemCoordinates(original);
            var after = Fragment.StemCoordinates(masked);
            double turned = Math.Abs(Fragment.Bearing(after[0], after[1]) - Fragment.Bearing(before[0], before[1])) % 360;
            Assert.InRange(Math.Min(turned, 360 - turned), 1, 180);
        }

        // T011 - R14: the number of decimals is kept; altitude is shifted
        [Fact]
        public void Mask_ForCoordinates_ItShould_KeepTheirDecimalsAndShiftAltitude()
        {
            // Act
            (XDocument original, XDocument masked) = Mask("Harvesting.xml", new MaskingMap());

            // Assert
            static int Decimals(string value) => value.Contains('.') ? value.Length - value.IndexOf('.') - 1 : 0;
            Assert.Equal(Fragment.Values(original, "Latitude").Select(Decimals), Fragment.Values(masked, "Latitude").Select(Decimals));
            Assert.Equal(Fragment.Values(original, "Longitude").Select(Decimals), Fragment.Values(masked, "Longitude").Select(Decimals));
            Assert.NotEqual(Fragment.Values(original, "Altitude"), Fragment.Values(masked, "Altitude"));
        }

        // T011 - R14: the same forest object gets the same transform in the next document
        [Fact]
        public void Mask_ForTheSameObjectInTheNextDocument_ItShould_UseTheSameTransform()
        {
            // Arrange
            MaskingMap map = new();
            (XDocument firstOriginal, XDocument first) = Mask("Harvesting.xml", map);

            // Act
            (XDocument nextOriginal, XDocument next) = Mask("HarvestingNext.xml", map);

            // Assert
            var a = Fragment.StemCoordinates(firstOriginal)[0];
            var b = Fragment.StemCoordinates(nextOriginal)[0];
            var maskedA = Fragment.StemCoordinates(first)[0];
            var maskedB = Fragment.StemCoordinates(next)[0];
            Assert.InRange(Math.Abs(Fragment.Distance(maskedA, maskedB) - Fragment.Distance(a, b)), 0, 0.5);
        }

        // T011 - R14: Forwarding's location coordinates are moved too
        [Fact]
        public void Mask_ForLocationCoordinates_ItShould_MoveThem()
        {
            // Act
            (XDocument original, XDocument masked) = Mask("Forwarding.xml", new MaskingMap());

            // Assert
            Assert.NotEqual(Fragment.Value(original, "Latitude"), Fragment.Value(masked, "Latitude"));
            Assert.NotEqual(Fragment.Value(original, "Longitude"), Fragment.Value(masked, "Longitude"));
        }
    }
}
