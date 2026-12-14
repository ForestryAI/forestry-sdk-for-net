using System.Reflection;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 1 (#188): what only Harvesting documents use is public in
    /// Forestry.StanForD.Harvesting, in the package's own namespace (tasks.md T009, US1-2, research R23)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once US1 moves <c>Stem</c> here (T013). The
    /// policies stay internal, as today.
    /// </remarks>
    public sealed class PublicSurfaceTests
    {
        private static readonly Assembly Package = typeof(Stem).Assembly;

        /// <summary>
        /// The public types of Forestry.StanForD.Harvesting, by simple name
        /// </summary>
        private static readonly string[] Moved =
        [
            // The metrics and the document's header
            "Stem", "Log", "HarvestedProductionHeader",

            // Their parts
            "StemCoordinates", "Latitude", "Longitude", "BoomPositioning", "SingleTreeProcessedStem",
            "LogVolume", "LogMeasurement", "LogDiameter",

            // Their enums
            "CuttingReason", "ProcessingCategory", "CoordinateReferenceSystem",

            // The options
            "HarvestingOptions", "HarvestingOptionsExtensions", "UnmatchedOccurrence",

            // How a metric's Id is built (ADX spec 003, R15)
            "MetricIdentification",
        ];

        // T009 - US1-2, R23: the moved types, public, in namespace Forestry.StanForD.Harvesting
        [Fact]
        public void ExportedTypes_AfterTheMove_ItShould_BeTheHarvestingTypesInTheirOwnNamespace()
        {
            // Arrange
            string[] expected = [.. Moved.Select(name => $"Forestry.StanForD.Harvesting.{name}").Order(StringComparer.Ordinal)];

            // Act
            string[] exported = [.. Package.GetExportedTypes().Select(type => type.FullName!).Order(StringComparer.Ordinal)];

            // Assert
            Assert.Equal(expected, exported);
        }

        // T034 - FR-016, R26 (spec 003 US2, #199): what is written out extends Metric
        [Theory]
        [InlineData(typeof(Stem))]
        [InlineData(typeof(Log))]
        public void StemAndLog_ItShould_ExtendMetric(Type metric)
        {
            // Arrange, Act
            bool extends = metric.IsSubclassOf(typeof(Metric));

            // Assert
            Assert.True(extends, metric.Name);
        }
    }
}
