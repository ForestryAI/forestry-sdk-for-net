using System.Reflection;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 1 (#188): Forestry.StanForD holds what StanForD's production messages share and
    /// the tools message packages build on, and nothing particular to Harvesting (tasks.md T007, US1-2, quickstart 2)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). It fails until US1's move (T011-T013): today the package still
    /// holds the stems, logs and <c>AddHarvesting</c>. <see cref="Shared"/> holds <c>Metric</c> and
    /// <c>PolicyReaction</c> since the tools' shells declared them (T019-T022; planned for T026). The enum
    /// converter and <c>StanForDCategoryAttribute.Members</c> become public in the move, since the moved Harvesting
    /// code uses them from another assembly (R24, proposed at this gate).
    /// </remarks>
    public sealed class PublicSurfaceTests
    {
        private static readonly Assembly Package = typeof(Machine).Assembly;

        /// <summary>
        /// The public types Forestry.StanForD holds after the move, by full name
        /// </summary>
        private static readonly string[] Shared =
        [
            // The dimensions shared by StanForD's production messages
            "Forestry.StanForD.Machine",
            "Forestry.StanForD.ObjectDefinition",
            "Forestry.StanForD.SpeciesGroupDefinition",
            "Forestry.StanForD.ProductDefinition",
            "Forestry.StanForD.OperatorDefinition",

            // Their parts
            "Forestry.StanForD.SubObject",
            "Forestry.StanForD.ContactInformation",
            "Forestry.StanForD.ClassifiedProductDefinition",
            "Forestry.StanForD.ProductDestination",
            "Forestry.StanForD.LoggingContractor",

            // What both Harvesting and Forwarding use (spec 004 T008, R43)
            "Forestry.StanForD.CoordinateReferenceSystem",
            "Forestry.StanForD.Latitude",
            "Forestry.StanForD.Longitude",
            "Forestry.StanForD.UnmatchedOccurrence",

            // The tools message packages build on (R24)
            "Forestry.StanForD.StanForDCategoryAttribute",
            "Forestry.StanForD.Converters.StanForDEnumConverter`1",
            "Forestry.StanForD.Identification",
            "Forestry.StanForD.Metric",
            "Forestry.StanForD.PolicyReaction",
            "Forestry.StanForD.StanForDContext",
            "Forestry.StanForD.StanForDOptions",
            "Forestry.StanForD.StanForDOptionsExtensions",
        ];

        /// <summary>
        /// What only Harvesting documents use, by simple name: none of it stays (R23)
        /// </summary>
        private static readonly string[] Harvesting =
        [
            "Stem", "Log", "HarvestedProductionHeader", "HarvestingOptions", "HarvestingOptionsExtensions",
            "CuttingReason", "ProcessingCategory",
            "StemCoordinates", "BoomPositioning", "SingleTreeProcessedStem",
            "LogVolume", "LogMeasurement", "LogDiameter",
        ];

        // T007 - US1-2: the shared dimensions, their parts and the tools, and nothing else
        [Fact]
        public void ExportedTypes_AfterTheMove_ItShould_BeTheSharedDimensionsAndTheTools()
        {
            // Arrange
            string[] expected = [.. Shared.Order(StringComparer.Ordinal)];

            // Act
            string[] exported = [.. Package.GetExportedTypes().Select(type => type.FullName!).Order(StringComparer.Ordinal)];

            // Assert
            Assert.Equal(expected, exported);
        }

        // T007 - US1-2: no stem, log, Harvesting header, Harvesting policy, part or enum, and no AddHarvesting
        [Fact]
        public void Types_AfterTheMove_ItShould_HoldNothingOfHarvesting()
        {
            // Arrange
            HashSet<string> harvesting = [.. Harvesting];

            // Act
            string[] left = [.. Package.GetTypes().Select(type => type.Name).Where(harvesting.Contains)];

            // Assert
            Assert.Empty(left);
        }

        // T034 - FR-003, R27 (spec 003 US2, #199): the definitions are context-only, not metrics, so they have no Id
        [Theory]
        [InlineData(typeof(ObjectDefinition))]
        [InlineData(typeof(SpeciesGroupDefinition))]
        [InlineData(typeof(ProductDefinition))]
        [InlineData(typeof(OperatorDefinition))]
        public void Definition_ItShould_HaveNoId(Type definition)
        {
            // Arrange, Act
            System.Reflection.PropertyInfo? id = definition.GetProperty("Id");

            // Assert
            Assert.Null(id);
            Assert.False(definition.IsSubclassOf(typeof(Metric)), definition.Name);
        }
    }
}
