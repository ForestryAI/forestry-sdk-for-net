using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199): a stem's <c>Id</c> is its machine's <c>MachineKey</c> and its
    /// <c>StemKey</c>, a log's adds its <c>LogKey</c> (tasks.md T029, US2-1 to US2-4, FR-002, FR-006); and what spec 001
    /// already required of identification (missing user id, undefined definitions, only stems and logs)
    /// </summary>
    /// <remarks>
    /// Test shells rewritten before the review gate (C6); the <c>Id</c> tests fail until T042. The values are the
    /// handwritten fragments'; the machine keys of other machines are made up.
    /// </remarks>
    public sealed class IdentificationTests
    {
        /// <summary>
        /// The fragments' machine key as written, the start of every Id
        /// </summary>
        private static readonly string Key = Fragment.MachineKey.ToString("D");

        private static List<Telemetry> Read(string xml, Action<HarvestingOptions>? configure = null) =>
            TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting(configure)).ToList();

        private static string WithMachineKey(string xml, string key) =>
            xml.Replace($"<MachineKey>{Key}</MachineKey>", $"<MachineKey>{key}</MachineKey>", StringComparison.Ordinal);

        // T029 - US2-1, FR-002: a stem is its machine key and stem key, both still members of their own
        [Fact]
        public void Stem_ItShould_BeIdentifiedByMachineKeyAndStemKey()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Stem> stems = [.. Read(xml).OfType<Stem>()];

            // Assert
            Assert.Collection(
                stems,
                stem =>
                {
                    Assert.Equal(619254, stem.StemKey);
                    Assert.Equal("10000001", stem.OperationalContractNumber);
                    Assert.Equal("EX-H01", stem.MachineUserID);
                    Assert.Equal($"{Key}_619254", stem.Id);
                },
                stem => Assert.Equal($"{Key}_619255", stem.Id));
        }

        // T029 - US2-1, FR-002: a log adds its log key to its stem's
        [Fact]
        public void Log_ItShould_BeIdentifiedByMachineKeyStemKeyAndLogKey()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Log> logs = [.. Read(xml).OfType<Log>()];

            // Assert
            Assert.Equal([$"{Key}_619254_1", $"{Key}_619254_2", $"{Key}_619255_1"], logs.Select(log => log.Id));
        }

        // T029 - US2-2: the stem the next document repeats has one Id in both, with its log
        [Fact]
        public void StemRepeatedInNextDocument_ItShould_HaveOneId()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);
            string next = Fragment.Read(Fragment.MinimalHarvestingNext);

            // Act
            List<string> ids = [.. Read(xml).Select(Id)];
            List<string> nextIds = [.. Read(next).Select(Id)];

            // Assert
            Assert.Equal([$"{Key}_619255", $"{Key}_619255_1"], ids.Intersect(nextIds, StringComparer.Ordinal).Order(StringComparer.Ordinal));
        }

        // T029 - US2-3, C1: two machines with equal stem keys give no Id twice, even under one user id
        [Fact]
        public void TwoMachinesWithEqualStemKeys_ItShould_GiveNoIdTwice()
        {
            // Arrange: another machine key, the same user id and keys
            string first = Fragment.Read(Fragment.MinimalHarvesting);
            string second = WithMachineKey(first, "0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d");

            // Act
            List<string> ids = [.. Read(first).Concat(Read(second)).Select(Id)];

            // Assert
            Assert.Equal(10, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        }

        // T029 - US2-4, S0, FR-018: a GUID and an 18-digit key are used as written; Harvesting rejects neither
        [Theory]
        [InlineData("6F1D2C3B-4A5E-4F60-8A71-92B3C4D5E6F7")]
        [InlineData("{6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7}")]
        [InlineData("123456789012345678")]
        public void MachineKeyOfAnyForm_WithHarvestingsDefaults_ItShould_BeUsedAsWritten(string key)
        {
            // Arrange
            string xml = WithMachineKey(Fragment.Read(Fragment.MinimalHarvesting), key);

            // Act
            List<Stem> stems = [.. Read(xml).OfType<Stem>()];

            // Assert
            Assert.Equal($"{key}_619254", stems[0].Id);
        }

        // T029 - spec edge case: a machine key holding the delimiter is used as written
        [Fact]
        public void MachineKeyHoldingTheDelimiter_ItShould_BeUsedAsWritten()
        {
            // Arrange
            string xml = WithMachineKey(Fragment.Read(Fragment.MinimalHarvesting), "M_1");

            // Act
            List<Stem> stems = [.. Read(xml).OfType<Stem>()];

            // Assert
            Assert.Equal("M_1_619254", stems[0].Id);
        }

        // T029 - FR-006: without a machine key a stem cannot be identified, whatever the machine key setting
        [Theory]
        [InlineData(PolicyReaction.Fail, false)]
        [InlineData(PolicyReaction.Warn, false)]
        [InlineData(PolicyReaction.Ignore, false)]
        [InlineData(PolicyReaction.Fail, true)]
        [InlineData(PolicyReaction.Warn, true)]
        [InlineData(PolicyReaction.Ignore, true)]
        public void StemOfAMachineWithoutMachineKey_ItShould_Throw(PolicyReaction reaction, bool empty)
        {
            // Arrange
            string fragment = Fragment.Read(Fragment.MinimalHarvesting);
            string xml = empty ? WithMachineKey(fragment, string.Empty) : Fragment.Without(fragment, "MachineKey");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml, harvesting => harvesting.MachineKeyNotGuid = reaction));

            // Assert
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
            Assert.Contains(nameof(Machine.MachineKey), exception.Message, StringComparison.Ordinal);
        }

        // T029 - FR-022: a stem of an object without a contract number still gets its Id; its contract is empty
        [Fact]
        public void StemOfAnObjectWithoutContractNumber_ItShould_StillBeIdentified()
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalHarvesting), "ContractNumber");

            // Act
            List<Stem> stems = [.. Read(xml).OfType<Stem>()];

            // Assert
            Assert.Equal($"{Key}_619254", stems[0].Id);
            Assert.Equal(string.Empty, stems[0].OperationalContractNumber);
        }

        /// <summary>
        /// T020, edge case "log keys restart per stem": log key 1 under two stems gives two Ids
        /// </summary>
        [Fact]
        public void LogKeysRestartingPerStem_ItShould_GiveDifferentIds()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Log> firstLogs = Read(xml).OfType<Log>().Where(log => log.LogKey == 1).ToList();

            // Assert
            Assert.Equal(2, firstLogs.Count);
            Assert.NotEqual(firstLogs[0].Id, firstLogs[1].Id);
        }

        /// <summary>
        /// T021, quickstart 3, FR-005 (#155): a stem in a machine with no machine user id fails, naming the stem
        /// </summary>
        [Fact]
        public void StemWithoutMachineUserId_ItShould_Throw()
        {
            // Arrange
            string xml = """
                <HarvestedProduction>
                  <Machine>
                    <MachineKey>6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7</MachineKey>
                    <Stem>
                      <StemKey>619254</StemKey>
                    </Stem>
                  </Machine>
                </HarvestedProduction>
                """;

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
            Assert.Contains(nameof(Machine.MachineUserID), exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T022, quickstart 4, US2-3, FR-003: a stem or log referring to a common definition not defined
        /// before it fails, naming the stem and the key
        /// </summary>
        [Theory]
        [InlineData(nameof(Stem.ObjectKey))]
        [InlineData(nameof(Stem.SpeciesGroupKey))]
        [InlineData(nameof(Stem.OperatorKey))]
        [InlineData(nameof(Log.ProductKey))]
        public void ReferenceToUndefinedDefinition_ItShould_Throw(string key)
        {
            // Arrange
            string xml = Fragment.WithFirstStemValue(Fragment.Read(Fragment.MinimalHarvesting), key, "999");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
            Assert.Contains(key, exception.Message, StringComparison.Ordinal);
            Assert.Contains("999", exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T023, FR-004: the same document deserialized twice gives the same Ids
        /// </summary>
        [Fact]
        public void SameDocumentTwice_ItShould_GiveSameIds()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<string> first = Read(xml).Select(Id).ToList();
            List<string> second = Read(xml).Select(Id).ToList();

            // Assert
            Assert.Equal(first, second);
        }

        /// <summary>
        /// T024, R2: only stems and logs come out; the machine and the common definitions never do
        /// </summary>
        [Fact]
        public void HarvestingDocument_ItShould_GiveOnlyStemsAndLogs()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Telemetry> telemetries = Read(xml);

            // Assert
            Assert.Equal(2, telemetries.OfType<Stem>().Count());
            Assert.Equal(3, telemetries.OfType<Log>().Count());
            Assert.All(telemetries, telemetry => Assert.True(telemetry is Stem or Log, telemetry.GetType().Name));
        }

        // ADX spec 003, T012, R15: a replacement metric identification builds every stem's and log's Id
        [Fact]
        public void ReplacedMetricIdentification_ItShould_BuildEveryId()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<string> ids = [.. Read(xml, harvesting => harvesting.MetricIdentification = new UserIdIdentification()).Select(Id)];

            // Assert
            Assert.Equal(
                ["EX-H01_10000001_619254_1", "EX-H01_10000001_619254_2", "EX-H01_10000001_619254", "EX-H01_10000001_619255_1", "EX-H01_10000001_619255"],
                ids);
        }

        // ADX spec 003, T012, R15: the replacement sees the identification's dimensions already set
        [Fact]
        public void ReplacedMetricIdentification_ItShould_SeeTheDimensionsSet()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);
            RecordingIdentification recording = new();

            // Act
            _ = Read(xml, harvesting => harvesting.MetricIdentification = recording);

            // Assert
            Assert.Equal(
                [$"{Key}|10000001|EX-H01|619254|283", $"{Key}|10000001|EX-H01|619255|283"],
                recording.Stems.Select(stem => $"{stem.MachineKey}|{stem.OperationalContractNumber}|{stem.MachineUserID}|{stem.StemKey}|{stem.ObjectKey}"));
            Assert.Equal(
                [$"{Key}|10000001|EX-H01|619254|1|283|399", $"{Key}|10000001|EX-H01|619254|2|283|399", $"{Key}|10000001|EX-H01|619255|1|283|352"],
                recording.Logs.Select(log => $"{log.MachineKey}|{log.OperationalContractNumber}|{log.MachineUserID}|{log.StemKey}|{log.LogKey}|{log.ObjectKey}|{log.DBH}"));
        }

        // ADX spec 003, T012: the default is StanForD's, and null is refused
        [Fact]
        public void HarvestingOptions_ItShould_DefaultToStanForDsMetricIdentification()
        {
            // Arrange
            HarvestingOptions options = new();

            // Act
            void SetNull() => options.MetricIdentification = null!;

            // Assert
            Assert.Same(MetricIdentification.StanForD, options.MetricIdentification);
            Assert.Throws<ArgumentNullException>(SetNull);
        }

        private static string Id(Telemetry telemetry) => telemetry.AsType<Metric>().Id;

        /// <summary>
        /// An interpretation's identification of the tests' own: user ids and keys, not the machine key
        /// </summary>
        private sealed class UserIdIdentification : MetricIdentification
        {
            public override string StemId(Stem stem) => $"{stem.MachineUserID}_{stem.OperationalContractNumber}_{stem.StemKey}";

            public override string LogId(Log log) => $"{log.MachineUserID}_{log.OperationalContractNumber}_{log.StemKey}_{log.LogKey}";
        }

        /// <summary>
        /// StanForD's identification, recording what it was given
        /// </summary>
        private sealed class RecordingIdentification : MetricIdentification
        {
            public List<Stem> Stems { get; } = [];

            public List<Log> Logs { get; } = [];

            public override string StemId(Stem stem)
            {
                Stems.Add(stem);
                return StanForD.StemId(stem);
            }

            public override string LogId(Log log)
            {
                Logs.Add(log);
                return StanForD.LogId(log);
            }
        }
    }
}
