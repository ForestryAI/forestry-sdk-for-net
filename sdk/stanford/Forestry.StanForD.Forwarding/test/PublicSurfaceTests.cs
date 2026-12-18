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
        /// What User Story 1 needs, by simple name
        /// </summary>
        private static readonly string[] Needed =
        [
            "PartialLoad", "ForwardingOptions", "ForwardingOptionsExtensions", "MetricIdentification",

            // Read so their values can be copied; they never come out
            "ForwardedProduction", "ForwardedProductionHeader", "LocationDefinition", "DeliveryDefinition", "Load", "LoadVolume",
        ];

        /// <summary>
        /// What User Stories 2 and 3 add
        /// </summary>
        private static readonly string[] Later =
        [
            "LocationCoordinates", "DeliveryEstimation", "DeliveryDensity", "LoadGreenMass", "LoadNumberOfItems", "ObjectEnd",
        ];

        // T022 - contracts/public-api.md: the planned types, in the package's own namespace, and no others
        [Fact]
        public void ExportedTypes_ItShould_BeThePlannedOnes()
        {
            // Arrange
            string[] needed = [.. Needed.Select(name => $"Forestry.StanForD.Forwarding.{name}")];
            string[] planned = [.. needed, .. Later.Select(name => $"Forestry.StanForD.Forwarding.{name}")];

            // Act
            string[] exported = [.. Package.GetExportedTypes().Select(type => type.FullName!)];

            // Assert
            Assert.Empty(needed.Except(exported, StringComparer.Ordinal));
            Assert.Empty(exported.Except(planned, StringComparer.Ordinal));
        }

        // T022 - FR-001, P3: the partial load is a metric, and the load is not; User Story 3 adds ObjectEnd
        [Fact]
        public void Metrics_ItShould_HavePartialLoadAndNoLoad()
        {
            // Arrange, Act
            string[] metrics = [.. Package.GetTypes().Where(type => type.IsSubclassOf(typeof(Metric))).Select(type => type.Name)];

            // Assert
            Assert.Contains("PartialLoad", metrics);
            Assert.DoesNotContain("Load", metrics);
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
