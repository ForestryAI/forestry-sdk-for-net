using Forestry.Serialization.Collecting;
using Forestry.Serialization.Tests.Fixtures;
using Forestry.Serialization.Writing;
using Xunit;
using static Forestry.Serialization.Tests.Fixtures.CollectingFixtures;

namespace Forestry.Serialization.Tests
{
    /// <summary>
    /// Spec 006 US1: a document's telemetries become its collections (tasks.md T010, T011, T014-T017, T020), through
    /// the string test format and an enumeration the test begins (C3: the core's tests read no format)
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4); they compile against the surface declared in T003-T008, whose
    /// bodies throw until US1's implementation (T024-T031). For the review gate (T023), the assumed behaviour
    /// (research R68-R77):
    /// <list type="bullet">
    /// <item><c>TelemetryEnumeration.Begin()</c> and <c>Attach</c> stand in for a deserialize enumeration;
    /// <c>Complete()</c> ends it as a document read completely, as <c>MoveNext</c> returning false does.</item>
    /// <item><c>TelemetrySerialization.Serialize(telemetry, options)</c> writes into the telemetry's group's open
    /// collection, created on the group's first telemetry; a full collection is sealed and the next one opens.</item>
    /// <item>The handler receives the document's <c>TelemetryCollectionSet</c> once, at the enumeration's end; the
    /// recording handler reads every collection's text at that moment.</item>
    /// <item>Group names: <c>Any</c>'s is <c>collection</c>, <c>FromType</c>'s the type's name.</item>
    /// </list>
    /// </remarks>
    public sealed class CollectingLifetimeTests
    {
        /// <summary>
        /// Serialize each telemetry with collections, then complete the enumeration (a document read completely)
        /// </summary>
        private static void CollectAndComplete(TelemetryEnumeration enumeration, IEnumerable<Telemetry> telemetries, SerializeOptions options)
        {
            foreach (Telemetry telemetry in telemetries)
            {
                TelemetrySerialization.Serialize(telemetry, options);
            }

            enumeration.Complete();
        }

        /// <summary>
        /// <paramref name="stems"/> stems, each followed by <paramref name="logsPerStem"/> logs, attached to
        /// <paramref name="enumeration"/>
        /// </summary>
        private static List<Telemetry> StemsAndLogs(TelemetryEnumeration enumeration, int stems, int logsPerStem)
        {
            List<Telemetry> telemetries = [];
            int logKey = 0;

            for (int stemKey = 1; stemKey <= stems; stemKey++)
            {
                telemetries.Add(Stem(stemKey));

                for (int i = 0; i < logsPerStem; i++)
                {
                    telemetries.Add(Log(stemKey, ++logKey));
                }
            }

            foreach (Telemetry telemetry in telemetries)
            {
                enumeration.Attach(telemetry);
            }

            return telemetries;
        }

        // T010 - US1-1: the default grouping keeps the call order in one collection
        [Fact]
        public void Complete_ForFiveTelemetriesWithTheDefaultGrouping_ItShould_HandOneCollectionInCallOrder()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            // Act
            CollectAndComplete(enumeration, telemetries, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            RecordedCollection collection = Assert.Single(set.Collections);
            Assert.Equal("collection", collection.Group.Name);
            Assert.Equal(1, collection.Sequence);
            Assert.Equal(telemetries.Select(Line), collection.Lines);
            Assert.True(collection.Collection.Contains<CollectedStem>());
            Assert.True(collection.Collection.Contains<CollectedLog>());
            Assert.Equal(5, collection.Count);
            Assert.Equal(2, collection.Collection.CountOf<CollectedStem>());
            Assert.Equal(3, collection.Collection.CountOf<CollectedLog>());
            Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(collection.Text), collection.Size);
        }

        // T011 - US1-2: FromType gives one collection per type, each in call order
        [Fact]
        public void Complete_ForFiveTelemetriesFromType_ItShould_HandAStemAndALogCollection()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(grouping: TelemetryCollectionGrouping.FromType, handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            // Act
            CollectAndComplete(enumeration, telemetries, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(2, set.Collections.Count);
            RecordedCollection stems = Assert.Single(set.Collections, c => c.Group.Name == nameof(CollectedStem));
            RecordedCollection logs = Assert.Single(set.Collections, c => c.Group.Name == nameof(CollectedLog));
            Assert.Equal(telemetries.OfType<CollectedStem>().Select(Line), stems.Lines);
            Assert.Equal(telemetries.OfType<CollectedLog>().Select(Line), logs.Lines);
        }

        // T014 - US1-5: nothing is handed on before the enumeration ends
        [Fact]
        public void Serialize_ForTheLastTelemetryBeforeTheEnd_ItShould_HandNothingYet()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            // Act
            foreach (Telemetry telemetry in telemetries)
            {
                TelemetrySerialization.Serialize(telemetry, options);
            }

            // Assert
            Assert.Empty(handler.Sets);
            Assert.Equal(TelemetryEnumerationState.Running, enumeration.State);
        }

        // T015 - US1-6: no collection, and no buffer, for a type that never occurs
        [Fact]
        public void Complete_ForOnlyStemsFromType_ItShould_CreateNoLogCollection()
        {
            // Arrange
            MemoryTelemetryCollectionFactory factory = new();
            RecordingCollectionHandler handler = new() { Decision = HandlerDecision.Nothing };
            TestingSerializeOptions options = Options(factory, TelemetryCollectionGrouping.FromType, handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] stems = [Stem(1), Stem(2)];

            foreach (Telemetry stem in stems)
            {
                enumeration.Attach(stem);
            }

            // Act
            CollectAndComplete(enumeration, stems, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            RecordedCollection collection = Assert.Single(set.Collections);
            Assert.Equal(nameof(CollectedStem), collection.Group.Name);
            Assert.Single(set.Set.Groups);
            Assert.Equal(1, factory.BufferCount);
        }

        // T016 - US1-7 and research's worked example, FromType: Stem.1 (3), Log.1 (5), Log.2 (4)
        [Fact]
        public void Complete_ForThreeStemsAndNineLogsFromTypeWithMaxFive_ItShould_HandStem1Log1Log2()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(
                grouping: TelemetryCollectionGrouping.FromType,
                handler: handler,
                limits: new TelemetryCollectionLimits { MaxTelemetries = 5 });
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            List<Telemetry> telemetries = StemsAndLogs(enumeration, stems: 3, logsPerStem: 3);

            // Act
            CollectAndComplete(enumeration, telemetries, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(
                [(nameof(CollectedStem), 1, 3L), (nameof(CollectedLog), 1, 5L), (nameof(CollectedLog), 2, 4L)],
                set.Collections.Select(c => (c.Group.Name, c.Sequence, c.Count)).OrderBy(c => c.Name).ThenBy(c => c.Sequence));
            Assert.Equal(
                telemetries.OfType<CollectedLog>().Select(Line),
                set.Collections.Where(c => c.Group.Name == nameof(CollectedLog)).OrderBy(c => c.Sequence).SelectMany(c => c.Lines));
        }

        // T016 - US1-7 and research's worked example, Any: collection.1 (5), .2 (5), .3 (2), in read order
        [Fact]
        public void Complete_ForThreeStemsAndNineLogsWithTheDefaultGroupingAndMaxFive_ItShould_HandThreeCollectionsInReadOrder()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler, limits: new TelemetryCollectionLimits { MaxTelemetries = 5 });
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            List<Telemetry> telemetries = StemsAndLogs(enumeration, stems: 3, logsPerStem: 3);

            // Act
            CollectAndComplete(enumeration, telemetries, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal([(1, 5L), (2, 5L), (3, 2L)], set.Collections.Select(c => (c.Sequence, c.Count)));
            Assert.Equal(telemetries.Select(Line), set.Collections.SelectMany(c => c.Lines));
        }

        // T016 - US1-7: a full collection is not handed on before the end
        [Fact]
        public void Serialize_ForAFullCollectionBeforeTheEnd_ItShould_SealItButHandNothingYet()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler, limits: new TelemetryCollectionLimits { MaxTelemetries = 2 });
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            // Act
            foreach (Telemetry telemetry in telemetries)
            {
                TelemetrySerialization.Serialize(telemetry, options);
            }

            // Assert
            Assert.Empty(handler.Sets);
        }

        // T017 - US1-8: two enumerations on one options instance keep their own collections
        [Fact]
        public void Complete_ForTwoEnumerationsOnOneOptions_ItShould_HandEachItsOwnSet()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler);
            using TelemetryEnumeration first = TelemetryEnumeration.Begin();
            using TelemetryEnumeration second = TelemetryEnumeration.Begin();
            Telemetry[] firstTelemetries = FiveInCallOrder(first);
            Telemetry[] secondTelemetries = [Stem(9)];
            second.Attach(secondTelemetries[0]);

            // Act
            CollectAndComplete(first, firstTelemetries, options);
            CollectAndComplete(second, secondTelemetries, options);

            // Assert
            Assert.Equal(2, handler.Sets.Count);
            Assert.Equal(first.Id, handler.Sets[0].Set.EnumerationId);
            Assert.Equal(firstTelemetries.Select(Line), handler.Sets[0].Collections.SelectMany(c => c.Lines));
            Assert.Equal(second.Id, handler.Sets[1].Set.EnumerationId);
            Assert.Equal(secondTelemetries.Select(Line), handler.Sets[1].Collections.SelectMany(c => c.Lines));
        }

        // T020 - edge case: a telemetry larger than the target size gets a collection of its own
        [Fact]
        public void Complete_ForTelemetriesLargerThanTheTargetSize_ItShould_GiveEachACollectionOfItsOwn()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions options = Options(handler: handler, limits: new TelemetryCollectionLimits { TargetSize = 4 });
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();
            Telemetry[] telemetries = FiveInCallOrder(enumeration);

            // Act
            CollectAndComplete(enumeration, telemetries, options);

            // Assert
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(5, set.Collections.Count);
            Assert.All(set.Collections, c => Assert.Equal(1, c.Count));
            Assert.Equal(telemetries.Select(Line), set.Collections.SelectMany(c => c.Lines));
        }

        // T020 - edge case: an enumeration with nothing serialized hands no set
        [Fact]
        public void Complete_ForAnEnumerationWithNothingSerialized_ItShould_HandNoSet()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            _ = Options(handler: handler);
            using TelemetryEnumeration enumeration = TelemetryEnumeration.Begin();

            // Act
            enumeration.Complete();

            // Assert
            Assert.Empty(handler.Sets);
            Assert.Equal(TelemetryEnumerationState.Completed, enumeration.State);
        }
    }
}
