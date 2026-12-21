using System.Reflection;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: what the package shows, and that it stands beside Harvesting, not on it
    /// (tasks.md T022, FR-001, A1, contracts/public-api.md)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package
    /// </remarks>
    public sealed class PublicSurfaceTests
    {
        private static readonly Assembly Package = typeof(PartialLoad).Assembly;

        /// <summary>
        /// The public types, by simple name
        /// </summary>
        private static readonly string[] Planned =
        [
            "PartialLoad", "ObjectEnd", "ForwardingOptions", "ForwardingOptionsExtensions", "MetricIdentification",

            // Read so their values can be copied; they never come out
            "ForwardedProduction", "ForwardedProductionHeader", "LocationDefinition", "DeliveryDefinition", "Load", "LoadVolume",
            "LocationCoordinates", "DeliveryEstimation", "DeliveryDensity", "LoadGreenMass", "LoadNumberOfItems",
        ];

        // T022 - contracts/public-api.md: the planned types, in the package's own namespace, and no others
        [Fact]
        public void ExportedTypes_ItShould_BeThePlannedOnes()
        {
            // Arrange
            string[] planned = [.. Planned.Select(name => $"Forestry.StanForD.Forwarding.{name}").Order(StringComparer.Ordinal)];

            // Act
            string[] exported = [.. Package.GetExportedTypes().Select(type => type.FullName!).Order(StringComparer.Ordinal)];

            // Assert
            Assert.Equal(planned, exported);
        }

        // T022, T043 - FR-001, P3: the partial load and the object's end are the metrics, and the load is not
        [Fact]
        public void Metrics_ItShould_BePartialLoadAndObjectEnd()
        {
            // Arrange, Act
            string[] metrics = [.. Package.GetTypes().Where(type => type.IsSubclassOf(typeof(Metric))).Select(type => type.Name)];

            // Assert
            Assert.Equal(["ObjectEnd", "PartialLoad"], metrics.Order(StringComparer.Ordinal));
        }

        // T022 - A1: the two message packages do not know each other
        [Fact]
        public void Package_ItShould_NotReferenceHarvesting()
        {
            // Arrange, Act
            string[] references = [.. Package.GetReferencedAssemblies().Select(reference => reference.Name!)];

            // Assert
            Assert.Contains("Forestry.StanForD", references);
            Assert.DoesNotContain("Forestry.StanForD.Harvesting", references);
        }
    }
}
