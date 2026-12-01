using Forestry.Serialization.Collecting;
using Forestry.Serialization.Tests.Fixtures;
using Xunit;
using static Forestry.Serialization.Tests.Fixtures.CollectingFixtures;

namespace Forestry.Serialization.Tests
{
    /// <summary>
    /// Spec 006 US1: groupings and groups (tasks.md T012, T013, T018), through the string test format
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4). For the review gate (T023), the assumed behaviour (research R72,
    /// R76): a grouping puts each telemetry in a <c>TelemetryCollectionGroup</c> (name, exact accepted types, keys);
    /// groups compare by value; "accepts" and "contains" compare exact types; a format with one schema per output
    /// (the string test format with <c>SingleTelemetryType</c>, so <c>RequiresSingleTelemetryType</c>) defaults to <c>FromType</c> and refuses a group
    /// accepting other than exactly one type before its first collection is created.
    /// </remarks>
    public sealed class CollectionGroupingTests
    {
        // T012 - US1-3: a custom grouping by a member's value
        [Fact]
        public void Complete_ForLogsGroupedBySpecies_ItShould_HandOneCollectionPerSpeciesWithItsKey()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(grouping: new SpeciesGrouping(), handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = [Stem(1), Log(1, 1, "Spruce"), Log(1, 2, "Pine"), Stem(2), Log(2, 3, "Spruce")];

            foreach (Telemetry telemetry in telemetries)
            {
                enumeration.Attach(telemetry);
                TelemetrySerialization.Serialize(telemetry, options);
            }

            // Act
            enumeration.Complete();

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(["Stem", "Log/species=Spruce", "Log/species=Pine"], set.Set.Groups.Select(g => g.Name));
            RecordedCollection spruce = Assert.Single(set.Collections, c => c.Group.Name == "Log/species=Spruce");
            TelemetryCollectionGroupHole hole = Assert.Single(spruce.Group.Holes);
            Assert.Equal(new TelemetryCollectionGroupHole(null, "Spruce", typeof(string)), hole);
            Assert.Equal([typeof(CollectedLog)], spruce.Group.TelemetryTypes);
            Assert.Equal(2, spruce.Count);
            RecordedCollection stems = Assert.Single(set.Collections, c => c.Group.Name == "Stem");
            Assert.Empty(stems.Group.Holes);
            Assert.Equal(2, stems.Count);
        }

        // T013 - US1-4: a format with one schema per output groups by type when no grouping is set
        [Fact]
        public void Complete_ForAOneSchemaFormatWithoutAGrouping_ItShould_GroupByType()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler, singleTelemetryType: true);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            foreach (Telemetry telemetry in telemetries)
            {
                TelemetrySerialization.Serialize(telemetry, options);
            }

            // Act
            enumeration.Complete();

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.All(set.Collections, c => Assert.Single(c.TelemetryTypes));
            Assert.Equal([nameof(CollectedStem), nameof(CollectedLog)], set.Set.Groups.Select(g => g.Name));
        }

        // T013 - US1-4: a format with one schema per output refuses a group accepting any type
        [Fact]
        public void Serialize_ForAOneSchemaFormatWithTheAnyGrouping_ItShould_ThrowBeforeWriting()
        {
            // Arrange
            MemoryTelemetryCollectionFactory factory = new();
            TestingSerializeOptions options = Options(factory, TelemetryCollectionGrouping.Any, singleTelemetryType: true);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            CollectedStem stem = Stem(1);
            enumeration.Attach(stem);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => TelemetrySerialization.Serialize(stem, options));
            Assert.Equal(0, factory.BufferCount);
        }

        // T018 - US1-9: a collection of a derived class does not contain the base class
        [Fact]
        public void Contains_ForOnlyADerivedStem_ItShould_BeFalseForTheBaseClass()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            DerivedStem stem = new() { StemKey = 1, Species = "Spruce", Extension = "B" };
            enumeration.Attach(stem);
            TelemetrySerialization.Serialize(stem, options);

            // Act
            enumeration.Complete();

            // Assert
            TelemetryCollection collection = Assert.Single(Assert.Single(handler.Sets).Collections).Collection;
            Assert.False(collection.Contains<CollectedStem>());
            Assert.True(collection.Contains<DerivedStem>());
            Assert.Equal(0, collection.CountOf<CollectedStem>());
            Assert.Equal(1, collection.CountOf<DerivedStem>());
        }

        // T018 - FromType's group for a derived class accepts only it
        [Fact]
        public void GroupOf_ForADerivedStemFromType_ItShould_AcceptOnlyTheDerivedClass()
        {
            // Arrange
            DerivedStem stem = new() { StemKey = 1 };

            // Act
            TelemetryCollectionGroup group = TelemetryCollectionGrouping.FromType.GroupOf(stem);

            // Assert
            Assert.Equal(nameof(DerivedStem), group.Name);
            Assert.True(group.Accepts<DerivedStem>());
            Assert.False(group.Accepts<CollectedStem>());
            Assert.Equal([typeof(DerivedStem)], group.TelemetryTypes);
        }

        // T018 - groups compare by value
        [Fact]
        public void Equals_ForGroupsWithEqualNameTypesAndKeys_ItShould_BeTrue()
        {
            // Arrange
            TelemetryCollectionGroup first = new("Log/species=Pine", [typeof(CollectedLog)], [new(null, "Pine", typeof(string))]);
            TelemetryCollectionGroup second = new("Log/species=Pine", [typeof(CollectedLog)], [new(null, "Pine", typeof(string))]);
            TelemetryCollectionGroup other = new("Log/species=Pine", [typeof(CollectedLog)], [new("x", "Pine", typeof(string))]);

            // Act + Assert
            Assert.Equal(first, second);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.NotEqual(first, other);
        }

        // T018 - the package's groupings return the same group instance per type
        [Fact]
        public void GroupOf_ForThePackagesGroupings_ItShould_ReturnTheSameInstance()
        {
            // Arrange
            CollectedStem first = Stem(1);
            CollectedStem second = Stem(2);

            // Act + Assert
            Assert.Same(TelemetryCollectionGrouping.Any.GroupOf(first), TelemetryCollectionGrouping.Any.GroupOf(Log(1, 1)));
            Assert.Same(TelemetryCollectionGrouping.FromType.GroupOf(first), TelemetryCollectionGrouping.FromType.GroupOf(second));
            Assert.Equal("collection", TelemetryCollectionGrouping.Any.GroupOf(first).Name);
            Assert.Empty(TelemetryCollectionGrouping.Any.GroupOf(first).TelemetryTypes);
            Assert.True(TelemetryCollectionGrouping.Any.GroupOf(first).Accepts<CollectedLog>());
        }
        // T012 - US1-3: an interpolated key reduces values by its format: every day of a month in one group, cached
        [Fact]
        public void GroupOf_ForTwoStemsOfTheSameMonthAndContract_ItShould_ReturnTheSameCachedGroup()
        {
            // Arrange
            TelemetryCollectionGroupKey<CutStem> byMonthAndContract = new(
                (stem, key) => key.Write($"{stem.CutAt:yyyy-MM}/{stem.Contract}"));
            CutStem early = new() { CutAt = new DateTimeOffset(2026, 11, 3, 8, 0, 0, TimeSpan.Zero), Contract = "K-001" };
            CutStem late = new() { CutAt = new DateTimeOffset(2026, 11, 27, 16, 30, 0, TimeSpan.Zero), Contract = "K-001" };

            // Act
            TelemetryCollectionGroup first = byMonthAndContract.GroupOf(early);
            TelemetryCollectionGroup second = byMonthAndContract.GroupOf(late);

            // Assert
            Assert.Same(first, second);
            Assert.Equal("2026-11/K-001", first.Name);
            Assert.Equal(
                [new TelemetryCollectionGroupHole("yyyy-MM", "2026-11", typeof(DateTimeOffset)), new TelemetryCollectionGroupHole(null, "K-001", typeof(string))],
                first.Holes);
            Assert.Equal([typeof(CutStem)], first.TelemetryTypes);
        }

        // T012 - US1-3: different text, different group
        [Fact]
        public void GroupOf_ForStemsOfTwoMonths_ItShould_ReturnTwoGroups()
        {
            // Arrange
            TelemetryCollectionGroupKey<CutStem> byMonth = new(
                (stem, key) => key.Write($"month={stem.CutAt:yyyy-MM}"));
            CutStem november = new() { CutAt = new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.Zero) };
            CutStem december = new() { CutAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero) };

            // Act
            TelemetryCollectionGroup first = byMonth.GroupOf(november);
            TelemetryCollectionGroup second = byMonth.GroupOf(december);

            // Assert
            Assert.Equal("month=2026-11", first.Name);
            Assert.Equal("month=2026-12", second.Name);
            Assert.NotEqual(first, second);
        }

        // T012 - US1-3: a hole formats with the invariant culture, whatever the current culture
        [Fact]
        public void GroupOf_UnderASwedishCulture_ItShould_FormatInvariant()
        {
            // Arrange
            TelemetryCollectionGroupKey<CutStem> byKeyAndTime = new(
                (stem, key) => key.Write($"{stem.StemKey:D3}/{stem.CutAt:yyyy-MM-dd}"));
            CutStem stem = new() { StemKey = 7, CutAt = new DateTimeOffset(2026, 11, 3, 8, 0, 0, TimeSpan.Zero) };
            System.Globalization.CultureInfo current = System.Globalization.CultureInfo.CurrentCulture;

            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("sv-SE");

                // Act
                TelemetryCollectionGroup group = byKeyAndTime.GroupOf(stem);

                // Assert
                Assert.Equal("007/2026-11-03", group.Name);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = current;
            }
        }

        // T019 - a key whose text is not a path-safe name is refused
        [Fact]
        public void GroupOf_ForAKeyThatIsNotPathSafe_ItShould_Throw()
        {
            // Arrange
            TelemetryCollectionGroupKey<CutStem> byContract = new(
                (stem, key) => key.Write($"{stem.Contract}"));
            CutStem stem = new() { Contract = "../K-001" };

            // Act + Assert
            Assert.ThrowsAny<ArgumentException>(() => byContract.GroupOf(stem));
        }

    }
}
