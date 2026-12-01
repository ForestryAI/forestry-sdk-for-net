using Forestry.Serialization.Collecting;
using Forestry.Serialization.Tests.Fixtures;
using Xunit;
using static Forestry.Serialization.Tests.Fixtures.CollectingFixtures;

namespace Forestry.Serialization.Tests
{
    /// <summary>
    /// Spec 006 US1: refusals (tasks.md T019, research R78), each before anything is written
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4). <c>InvalidOperationException</c> with a message naming the cause,
    /// except a group name that is not path-safe (<c>ArgumentException</c>, from the group's constructor).
    /// </remarks>
    public sealed class CollectingRefusalTests
    {
        // T019 - collecting overloads without collections switched on
        [Fact]
        public void Serialize_WithoutCollectionsSwitchedOn_ItShould_Throw()
        {
            // Arrange
            TestingSerializeOptions options = new();
            options.Telemetries.Add<CollectedStem>();
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            CollectedStem stem = Stem(1);
            enumeration.Attach(stem);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(stem, options));
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize([stem], options));
        }

        // T019 - a telemetry with no enumeration
        [Fact]
        public void Serialize_ForATelemetryWithoutAnEnumeration_ItShould_Throw()
        {
            // Arrange
            MemoryTelemetryCollectionFactory factory = new();
            TestingSerializeOptions options = Options(factory);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(Stem(1), options));
            Assert.Equal(0, factory.BufferCount);
        }

        // T019 - a telemetry of an ended enumeration
        [Fact]
        public void Serialize_ForATelemetryOfAnEndedEnumeration_ItShould_Throw()
        {
            // Arrange
            TestingSerializeOptions options = Options();
            TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            CollectedStem stem = Stem(1);
            enumeration.Attach(stem);
            enumeration.Complete();

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(stem, options));
        }

        // T019 - a telemetry its group does not accept
        [Fact]
        public void Serialize_ForATelemetryItsGroupDoesNotAccept_ItShould_ThrowBeforeWriting()
        {
            // Arrange
            MemoryTelemetryCollectionFactory factory = new();
            TestingSerializeOptions options = Options(factory, new NamedGrouping("stems", typeof(CollectedStem)));
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            CollectedLog log = Log(1, 1);
            enumeration.Attach(log);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(log, options));
            Assert.Equal(0, factory.BufferCount);
        }

        // T019 - collections spanning documents are not supported yet
        [Fact]
        public void Serialize_ForEndOfSourceSealsFalse_ItShould_ThrowWhenTheOptionsLock()
        {
            // Arrange
            TestingSerializeOptions options = new()
            {
                Collecting = new CollectingOptions { Factory = new MemoryTelemetryCollectionFactory(), EndOfSourceSeals = false }
            };
            options.Telemetries.Add<CollectedStem>();
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            CollectedStem stem = Stem(1);
            enumeration.Attach(stem);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(stem, options));
        }

        // T019 - group names must be path-safe
        [Theory]
        [InlineData("")]
        [InlineData("..")]
        [InlineData("Log/../Stem")]
        [InlineData("Log//Stem")]
        [InlineData("/Log")]
        [InlineData("Log*")]
        [InlineData("Log\\Stem")]
        public void Constructor_ForANameThatIsNotPathSafe_ItShould_Throw(string name)
        {
            // Act + Assert
            Assert.ThrowsAny<ArgumentException>(() => new TelemetryCollectionGroup(name));
        }

        // T019 - path-safe names are accepted
        [Theory]
        [InlineData("collection")]
        [InlineData("Stem")]
        [InlineData("Log/species=Spruce")]
        [InlineData("month=2026-11/contract_K-001.a")]
        public void Constructor_ForAPathSafeName_ItShould_KeepIt(string name)
        {
            // Act
            TelemetryCollectionGroup group = new(name);

            // Assert
            Assert.Equal(name, group.Name);
        }
    }
}
