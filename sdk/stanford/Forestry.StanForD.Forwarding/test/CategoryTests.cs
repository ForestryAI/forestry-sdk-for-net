using System.Globalization;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: every category of volume, weight and number of items has a member of its own, and
    /// one StanForD does not define never ends up on another (tasks.md T032, US2-5, US2-6, FR-008, FR-009, FR-014, R46)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it passes once T036 and T038 are built
    /// </remarks>
    public sealed class CategoryTests
    {
        private const string UnderBark = "<LoadVolume loadVolumeCategory=\"Volume, m3sub\">10.5</LoadVolume>";

        /// <summary>
        /// The document with these elements as the first partial load's amounts. Documents of versions before 4.1 hold
        /// several volumes in one partial load
        /// </summary>
        private static string WithAmounts(string elements)
        {
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            int start = xml.IndexOf(UnderBark, StringComparison.Ordinal);

            return string.Concat(xml.AsSpan(0, start), elements, xml.AsSpan(start + UnderBark.Length));
        }

        /// <summary>
        /// The amounts a partial load has, as "member value"
        /// </summary>
        private static string[] Amounts(PartialLoad partialLoad) =>
        [
            .. new[]
            {
                nameof(PartialLoad.VolumeUnderBark), nameof(PartialLoad.VolumeOverBark), nameof(PartialLoad.BundleVolume),
                nameof(PartialLoad.LooseVolume), nameof(PartialLoad.WholeTreeVolume), nameof(PartialLoad.GreenMassLoading),
                nameof(PartialLoad.GreenMassUnloading), nameof(PartialLoad.EstimatedNumberOfLogs), nameof(PartialLoad.NumberOfBundles),
            }
                .Select(member => (Member: member, Value: typeof(PartialLoad).GetProperty(member)!.GetValue(partialLoad)))
                .Where(amount => amount.Value is not null)
                .Select(amount => string.Create(CultureInfo.InvariantCulture, $"{amount.Member} {amount.Value}")),
        ];

        // T032 - FR-008, FR-009, R46: each category StanForD defines sets its own member, and no other
        [Theory]
        [InlineData("LoadVolume", "loadVolumeCategory", "Volume, m3sub", "VolumeUnderBark")]
        [InlineData("LoadVolume", "loadVolumeCategory", "Volume, m3sob", "VolumeOverBark")]
        [InlineData("LoadVolume", "loadVolumeCategory", "Solid volume of bundles (length*cross sectional area), m3", "BundleVolume")]
        [InlineData("LoadVolume", "loadVolumeCategory", "Loose volume, m3", "LooseVolume")]
        [InlineData("LoadVolume", "loadVolumeCategory", "Solid volume including bark, branches and needles, m3", "WholeTreeVolume")]
        [InlineData("LoadGreenMass", "loadGreenMassMethod", "Loading", "GreenMassLoading")]
        [InlineData("LoadGreenMass", "loadGreenMassMethod", "Unloading", "GreenMassUnloading")]
        [InlineData("LoadNumberOfItems", "loadNumberOfCategory", "Estimated number of logs", "EstimatedNumberOfLogs")]
        [InlineData("LoadNumberOfItems", "loadNumberOfCategory", "Number of bundles", "NumberOfBundles")]
        public void Category_ItShould_SetItsOwnMemberOnly(string element, string attribute, string category, string member)
        {
            // Arrange
            string xml = WithAmounts($"<{element} {attribute}=\"{category}\">42</{element}>");

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal([$"{member} 42"], Amounts(partialLoads[0]));
            Assert.Equal(["VolumeUnderBark 4.25"], Amounts(partialLoads[1]));
        }

        // T032 - US2-5: three volumes in one partial load, as one machine's documents have
        [Fact]
        public void ThreeVolumes_ItShould_EachBeOnTheirOwnMember()
        {
            // Arrange
            string xml = WithAmounts("""
                <LoadVolume loadVolumeCategory="Volume, m3sob">12</LoadVolume>
                <LoadVolume loadVolumeCategory="Volume, m3sub">10.5</LoadVolume>
                <LoadVolume loadVolumeCategory="Solid volume of bundles (length*cross sectional area), m3">14.25</LoadVolume>
                """);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(["VolumeUnderBark 10.5", "VolumeOverBark 12", "BundleVolume 14.25"], Amounts(partialLoad));
        }

        // T032 - US2-6, FR-014: an unknown category fails by default, naming it and the partial load. A weight's method is
        // optional in StanForD; without it, nobody knows which of the two weights it is
        [Theory]
        [InlineData("<LoadVolume loadVolumeCategory=\"Volume, barrels\">7</LoadVolume>", "Volume, barrels")]
        [InlineData("<LoadGreenMass loadGreenMassMethod=\"Guessing\">7</LoadGreenMass>", "Guessing")]
        [InlineData("<LoadGreenMass>7</LoadGreenMass>", "LoadGreenMass")]
        [InlineData("<LoadNumberOfItems loadNumberOfCategory=\"Number of twigs\">7</LoadNumberOfItems>", "Number of twigs")]
        public void UnknownCategory_ItShould_FailNamingItAndThePartialLoad(string element, string named)
        {
            // Arrange
            string xml = WithAmounts(UnderBark + element);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains(named, exception.Message, StringComparison.Ordinal);
            Assert.Contains("PartialLoad 1 of Load 4798", exception.Message, StringComparison.Ordinal);
        }

        // T032 - US2-6, FR-014: or is ignored if so configured, on no member, the known amount kept
        [Theory]
        [InlineData("<LoadVolume loadVolumeCategory=\"Volume, barrels\">7</LoadVolume>")]
        [InlineData("<LoadGreenMass loadGreenMassMethod=\"Guessing\">7</LoadGreenMass>")]
        [InlineData("<LoadGreenMass>7</LoadGreenMass>")]
        [InlineData("<LoadNumberOfItems loadNumberOfCategory=\"Number of twigs\">7</LoadNumberOfItems>")]
        public void UnknownCategory_WhenIgnored_ItShould_BeOnNoMember(string element)
        {
            // Arrange
            string xml = WithAmounts(UnderBark + element);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml, forwarding => forwarding.Unmatched = UnmatchedOccurrence.Ignore)[0];

            // Assert
            Assert.Equal(["VolumeUnderBark 10.5"], Amounts(partialLoad));
        }

        // T032 - R46, S0: the same category twice: nobody knows which counts, so it fails, also when unknown ones are ignored
        [Theory]
        [InlineData(UnderBark, "VolumeUnderBark")]
        [InlineData("<LoadGreenMass loadGreenMassMethod=\"Loading\">7</LoadGreenMass>", "GreenMassLoading")]
        [InlineData("<LoadNumberOfItems loadNumberOfCategory=\"Number of bundles\">7</LoadNumberOfItems>", "NumberOfBundles")]
        public void SameCategoryTwice_ItShould_FailNamingTheMember(string element, string member)
        {
            // Arrange
            string xml = WithAmounts(element + element);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => Fragment.Deserialize(xml, forwarding => forwarding.Unmatched = UnmatchedOccurrence.Ignore));

            // Assert
            Assert.Contains(member, exception.Message, StringComparison.Ordinal);
            Assert.Contains("second time", exception.Message, StringComparison.Ordinal);
        }

        // T032 - FR-009, R51: version 4.1 writes what the density is per in an element of its own
        [Fact]
        public void DensityOfVersion41_ItShould_HaveItsCategoryAndHowTheAmountWasEstimated()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal((800m, "Volume, m3sub"), (partialLoad.DeliveryDensity, partialLoad.DeliveryDensityCategory));
            Assert.Equal("Manual estimation by operator", partialLoad.DeliveryEstimationMethod);
            Assert.Equal("Volume, m3sub", partialLoad.DeliveryEstimationUnit);
        }

        // T032 - FR-009, R51: earlier versions write it in an attribute; the text is carried as written, also one nobody
        // has seen, since it decides no member
        [Theory]
        [InlineData("Under bark")]
        [InlineData("Not specified")]
        [InlineData("Something new")]
        public void DensityOfEarlierVersions_ItShould_HaveItsCategoryAsWritten(string category)
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), "DeliveryDefinition", "ForwardingVolumeCategory");
            int density = xml.IndexOf("<Density>800<", StringComparison.Ordinal);
            xml = xml.Remove(density, "<Density>".Length).Insert(density, $"<Density densityCategory=\"{category}\">");

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal((800m, category), (partialLoads[0].DeliveryDensity, partialLoads[0].DeliveryDensityCategory));
            Assert.Equal((800m, "Volume, m3sub"), (partialLoads[1].DeliveryDensity, partialLoads[1].DeliveryDensityCategory));
        }

        // T032 - FR-011: no density and no estimation is nothing, not 0
        [Fact]
        public void DeliveryWithoutDensityAndEstimation_ItShould_LeaveThemNullAndEmpty()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            foreach (string element in new[] { "Density", "ForwardingVolumeCategory", "DeliveryEstimation" })
            {
                xml = Fragment.Without(xml, "DeliveryDefinition", element);
            }

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Null(partialLoad.DeliveryDensity);
            Assert.Equal(("", "", ""), (partialLoad.DeliveryDensityCategory, partialLoad.DeliveryEstimationMethod, partialLoad.DeliveryEstimationUnit));
        }
    }
}
