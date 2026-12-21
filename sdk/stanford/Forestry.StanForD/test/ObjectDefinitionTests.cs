using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 004, what both messages share: an object carries its start date, for a message package to copy onto
    /// its metrics (tasks.md T007, R40)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6), reading <c>Fragments/MachineAndObject.xml</c> with
    /// <c>AddStanForD</c> alone; it compiles once T012 adds the member
    /// </remarks>
    public sealed class ObjectDefinitionTests
    {
        private const string FirstObjectKey = "<ObjectKey>283</ObjectKey>";

        // T007 - R40: the start date as written, with the machine's offset, as a document's creation date
        [Fact]
        public void StartDate_ItShould_BeReadWithItsOffset()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject).Replace(
                FirstObjectKey, $"{FirstObjectKey}<StartDate>2026-01-02T03:04:05+02:00</StartDate>", StringComparison.Ordinal);

            // Act
            ObjectDefinition definition = Read(xml)[0];

            // Assert
            Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)), definition.StartDate);
            Assert.Equal(TimeSpan.FromHours(2), definition.StartDate!.Value.Offset);
        }

        // T007 - R42: a missing start date is null, not the year 1, and nothing fails
        [Fact]
        public void StartDate_WhenMissing_ItShould_BeNull()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject);

            // Act
            List<ObjectDefinition> definitions = Read(xml);

            // Assert
            Assert.Equal(2, definitions.Count);
            Assert.All(definitions, definition => Assert.Null(definition.StartDate));
        }

        /// <summary>
        /// The fragment's objects as they completed; they never come out, so a policy of the test's own keeps them
        /// </summary>
        private static List<ObjectDefinition> Read(string xml)
        {
            List<ObjectDefinition> definitions = [];
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddStanForD();
            options.Policies.Add<ObjectDefinition>(new KeepingObjects(definitions));

            _ = TelemetrySerialization.Deserialize(xml, options).ToList();
            return definitions;
        }

        /// <summary>
        /// Keeps every object that completes
        /// </summary>
        private sealed class KeepingObjects(List<ObjectDefinition> definitions) : EnumerationPolicy
        {
            public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
            {
                definitions.Add(telemetry.Telemetry.AsType<ObjectDefinition>());
                next(telemetry);
            }
        }
    }
}
