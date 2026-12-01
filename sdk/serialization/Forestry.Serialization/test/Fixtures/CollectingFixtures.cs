using Forestry.Serialization.Collecting;

namespace Forestry.Serialization.Tests.Fixtures
{
    /// <summary>
    /// A stem for collecting tests (spec 006 tasks.md T009); not sealed, so <see cref="DerivedStem"/> can extend it
    /// </summary>
    public class CollectedStem : Telemetry
    {
        public int StemKey { get; set; }

        public string? Species { get; set; }
    }

    /// <summary>
    /// A class deriving from <see cref="CollectedStem"/>, as Forestry.Biometria's stems will: exact-type checks
    /// (US1-9) tell it apart from its base
    /// </summary>
    public sealed class DerivedStem : CollectedStem
    {
        public string? Extension { get; set; }
    }

    /// <summary>
    /// A log for collecting tests
    /// </summary>
    public sealed class CollectedLog : Telemetry
    {
        public int StemKey { get; set; }

        public int LogKey { get; set; }

        public string? Species { get; set; }
    }

    /// <summary>
    /// A custom grouping (US1-3): stems in group <c>Stem</c>; logs in groups named by an interpolated key on their
    /// species, <c>Log/species={value}</c>, the species recorded as the key's hole
    /// </summary>
    public sealed class SpeciesGrouping : TelemetryCollectionGrouping
    {
        public static TelemetryCollectionGroup StemGroup { get; } = new("Stem", [typeof(CollectedStem)]);

        private static readonly TelemetryCollectionGroupKey<CollectedLog> s_bySpecies =
            new((log, key) => key.Write($"Log/species={log.Species}"));

        public override TelemetryCollectionGroup GroupOf(Telemetry telemetry) => telemetry switch
        {
            CollectedLog log => s_bySpecies.GroupOf(log),
            _ => StemGroup
        };
    }

    /// <summary>
    /// A stem with a cut time and a contract, for group key tests only (US1-3): never serialized
    /// </summary>
    public sealed class CutStem : Telemetry
    {
        public DateTimeOffset CutAt { get; set; }

        public string? Contract { get; set; }

        public int StemKey { get; set; }
    }

    /// <summary>
    /// A grouping that throws, for US2-5
    /// </summary>
    public sealed class ThrowingGrouping : TelemetryCollectionGrouping
    {
        public override TelemetryCollectionGroup GroupOf(Telemetry telemetry) => throw new InvalidDataException("Grouping failed");
    }

    /// <summary>
    /// A grouping putting every telemetry in a group with the given name, accepting only <see cref="CollectedStem"/>,
    /// for the refusals of a telemetry its group does not accept, and of names that are not path-safe
    /// </summary>
    public sealed class NamedGrouping(string name, params Type[] telemetryTypes) : TelemetryCollectionGrouping
    {
        public override TelemetryCollectionGroup GroupOf(Telemetry telemetry) => new(name, telemetryTypes);
    }

    /// <summary>
    /// Options and telemetries for collecting tests through the string test format (C3)
    /// </summary>
    public static class CollectingFixtures
    {
        /// <summary>
        /// The string test format with collections switched on over <paramref name="factory"/> (a new memory factory
        /// when null), with <see cref="CollectedStem"/>, <see cref="DerivedStem"/> and <see cref="CollectedLog"/> added
        /// </summary>
        public static TestingSerializeOptions Options(
            TelemetryCollectionFactory? factory = null,
            TelemetryCollectionGrouping? grouping = null,
            TelemetryCollectionHandler? handler = null,
            Writing.TelemetryCollectionLimits? limits = null,
            bool singleTelemetryType = false)
        {
            TestingSerializeOptions options = new()
            {
                SingleTelemetryType = singleTelemetryType,
                Collecting = new CollectingOptions
                {
                    Factory = factory ?? new MemoryTelemetryCollectionFactory(),
                    Grouping = grouping,
                    Handler = handler,
                    Limits = limits
                }
            };

            options.Telemetries.Add<CollectedStem>();
            options.Telemetries.Add<DerivedStem>();
            options.Telemetries.Add<CollectedLog>();
            return options;
        }

        public static CollectedStem Stem(int stemKey, string species = "Spruce") => new() { StemKey = stemKey, Species = species };

        public static CollectedLog Log(int stemKey, int logKey, string species = "Spruce") => new() { StemKey = stemKey, LogKey = logKey, Species = species };

        /// <summary>
        /// Stem 1, log 1, log 2, stem 2, log 3 (US1-1), each attached to <paramref name="enumeration"/>
        /// </summary>
        public static Telemetry[] FiveInCallOrder(TelemetryEnumeration enumeration)
        {
            Telemetry[] telemetries = [Stem(1), Log(1, 1), Log(1, 2), Stem(2), Log(2, 3)];

            foreach (Telemetry telemetry in telemetries)
            {
                enumeration.Attach(telemetry);
            }

            return telemetries;
        }

        /// <summary>
        /// The string test format's line of a telemetry (members joined by <c>;</c>)
        /// </summary>
        public static string Line(Telemetry telemetry) => telemetry switch
        {
            DerivedStem stem => $"{stem.StemKey};{stem.Species};{stem.Extension}",
            CollectedStem stem => $"{stem.StemKey};{stem.Species}",
            CollectedLog log => $"{log.StemKey};{log.LogKey};{log.Species}",
            _ => throw new ArgumentException(telemetry.GetType().Name)
        };

        /// <summary>
        /// A temporary folder for a file factory, deleted when disposed
        /// </summary>
        public sealed class TemporaryFolder : IDisposable
        {
            public string Path { get; } = Directory.CreateTempSubdirectory("forestry-collections-").FullName;

            public void Dispose()
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
        }
    }
}
