using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199): StanForD identifies a stem by its machine's <c>MachineKey</c>
    /// and its <c>StemKey</c>, and a log by its <c>LogKey</c> too, each a member of its own since spec 005 (tasks.md T029, US2-1 to US2-4, FR-002, FR-006); and what spec 001
    /// already required of identification (missing user id, undefined definitions, only stems and logs)
    /// </summary>
    /// <remarks>
    /// Test shells rewritten before the review gate (C6). The values are the
    /// handwritten fragments'; the machine keys of other machines are made up.
    /// </remarks>
    public sealed class IdentificationTests
    {
        /// <summary>
        /// The fragments' machine key as written, on every metric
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
                    Assert.Equal(Key, stem.MachineKey);
                },
                stem => Assert.Equal((Key, 619255), (stem.MachineKey, stem.StemKey)));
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
            Assert.Equal([(Key, 619254, 1), (Key, 619254, 2), (Key, 619255, 1)], logs.Select(log => (log.MachineKey, log.StemKey, log.LogKey)));
        }

        // T029 - US2-2: the stem the next document repeats has the same keys in both, with its log
        [Fact]
        public void StemRepeatedInNextDocument_ItShould_HaveTheSameKeys()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);
            string next = Fragment.Read(Fragment.MinimalHarvestingNext);

            // Act
            List<(string, int, int?)> keys = [.. Read(xml).Select(Keys)];
            List<(string, int, int?)> nextKeys = [.. Read(next).Select(Keys)];

            // Assert
            Assert.Equal([(Key, 619255, null), (Key, 619255, 1)], keys.Intersect(nextKeys).Order());
        }

        // T029 - US2-3, C1: two machines with equal stem keys give no keys twice, even under one user id
        [Fact]
        public void TwoMachinesWithEqualStemKeys_ItShould_GiveNoKeysTwice()
        {
            // Arrange: another machine key, the same user id and keys
            string first = Fragment.Read(Fragment.MinimalHarvesting);
            string second = WithMachineKey(first, "0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d");

            // Act
            List<(string, int, int?)> keys = [.. Read(first).Concat(Read(second)).Select(Keys)];

            // Assert
            Assert.Equal(10, keys.Count);
            Assert.Equal(keys.Count, keys.Distinct().Count());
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
            Assert.Equal((key, 619254), (stems[0].MachineKey, stems[0].StemKey));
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

        // T029 - FR-022: a stem of an object without a contract number still has its keys; its contract is empty
        [Fact]
        public void StemOfAnObjectWithoutContractNumber_ItShould_StillBeIdentified()
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalHarvesting), "ContractNumber");

            // Act
            List<Stem> stems = [.. Read(xml).OfType<Stem>()];

            // Assert
            Assert.Equal((Key, 619254), (stems[0].MachineKey, stems[0].StemKey));
            Assert.Equal(string.Empty, stems[0].OperationalContractNumber);
        }

        /// <summary>
        /// T020, edge case "log keys restart per stem": log key 1 under two stems is two logs
        /// </summary>
        [Fact]
        public void LogKeysRestartingPerStem_ItShould_BeToldApartByTheStem()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Log> firstLogs = Read(xml).OfType<Log>().Where(log => log.LogKey == 1).ToList();

            // Assert
            Assert.Equal(2, firstLogs.Count);
            Assert.NotEqual(firstLogs[0].StemKey, firstLogs[1].StemKey);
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
        /// T023, FR-004: the same document deserialized twice gives the same keys
        /// </summary>
        [Fact]
        public void SameDocumentTwice_ItShould_GiveTheSameKeys()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<(string, int, int?)> first = [.. Read(xml).Select(Keys)];
            List<(string, int, int?)> second = [.. Read(xml).Select(Keys)];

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

        /// <summary>
        /// A stem's machine key and stem key, and a log's log key too
        /// </summary>
        private static (string MachineKey, int StemKey, int? LogKey) Keys(Telemetry telemetry) => telemetry switch
        {
            Stem stem => (stem.MachineKey, stem.StemKey, null),
            Log log => (log.MachineKey, log.StemKey, log.LogKey),
            _ => throw new ArgumentOutOfRangeException(nameof(telemetry)),
        };
    }
}
