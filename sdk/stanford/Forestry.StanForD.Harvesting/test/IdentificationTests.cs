using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// Spec 001, User Story 2: identification (tasks.md T017-T024; spec FR-001 to FR-005)
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C6), so they do not compile until the US2 implementation
    /// declares the surface they assume. For the review gate (T025), the assumed surface, in namespace
    /// <c>Forestry.StanForD</c>:
    /// <list type="bullet">
    /// <item><c>DeserializeXmlOptions AddHarvesting(this DeserializeXmlOptions options,
    /// Action&lt;HarvestingOptions&gt;? configure = null)</c>: adds <see cref="Stem"/> and <see cref="Log"/>
    /// (the only telemetries that come out), <see cref="Machine"/> and the common definitions (never come out),
    /// converters for the StanForD enums the telemetries use, and the policies.</item>
    /// <item>Identification is set when a telemetry completes: <see cref="Machine"/> is found as an ancestor,
    /// the stem of a log as an ancestor, and the common definitions are kept in the deserialization
    /// context until the document ends.</item>
    /// <item><c>Id</c> is <c>{operational contract number}-{machine user id}-{stem key}</c> on a stem and
    /// adds <c>-{log key}</c> on a log (StanForD spec 002, #155); never a global identifier.</item>
    /// <item>A stem or log with no machine user id, or referring to a common definition the document has not
    /// defined before it, throws <see cref="InvalidDataException"/> naming the stem and the key.</item>
    /// </list>
    /// </remarks>
    public sealed class IdentificationTests
    {
        /// <summary>
        /// The fragment's operational contract number and machine user id, the start of every Id
        /// </summary>
        private const string Prefix = "10000001-EX-H01";

        private static List<Telemetry> Read(string xml) =>
            TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting()).ToList();

        /// <summary>
        /// T017, quickstart 1, US2-1, FR-001 (#155): a stem carries its contract, machine user id, stem key and
        /// all three as its Id
        /// </summary>
        [Fact]
        public void Stem_ItShould_CarryContractMachineUserIdStemKeyAndId()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Stem> stems = Read(xml).OfType<Stem>().ToList();

            // Assert
            Assert.Collection(
                stems,
                stem =>
                {
                    Assert.Equal("10000001", stem.OperationalContractNumber);
                    Assert.Equal("EX-H01", stem.MachineUserID);
                    Assert.Equal(619254, stem.StemKey);
                    Assert.Equal($"{Prefix}-619254", stem.Id);
                },
                stem =>
                {
                    Assert.Equal(619255, stem.StemKey);
                    Assert.Equal($"{Prefix}-619255", stem.Id);
                });
        }

        /// <summary>
        /// T018, quickstart 1, US2-2, FR-002 (#155): a log carries its stem's contract, machine user id and
        /// key, its log key, and all four as its Id
        /// </summary>
        [Fact]
        public void Log_ItShould_CarryContractMachineUserIdStemKeyLogKeyAndId()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Log> logs = Read(xml).OfType<Log>().ToList();

            // Assert
            Assert.Collection(
                logs,
                log =>
                {
                    Assert.Equal("10000001", log.OperationalContractNumber);
                    Assert.Equal("EX-H01", log.MachineUserID);
                    Assert.Equal(619254, log.StemKey);
                    Assert.Equal(1, log.LogKey);
                    Assert.Equal($"{Prefix}-619254-1", log.Id);
                },
                log =>
                {
                    Assert.Equal(619254, log.StemKey);
                    Assert.Equal(2, log.LogKey);
                    Assert.Equal($"{Prefix}-619254-2", log.Id);
                },
                log =>
                {
                    Assert.Equal(619255, log.StemKey);
                    Assert.Equal(1, log.LogKey);
                    Assert.Equal($"{Prefix}-619255-1", log.Id);
                });
        }

        /// <summary>
        /// T019, quickstart 2, US2-4, SC-001 (#155): two machines with other user ids, using the same stem and
        /// log keys, give no Id twice
        /// </summary>
        [Fact]
        public void TwoMachinesWithOtherUserIds_ItShould_GiveNoIdTwice()
        {
            // Arrange
            string first = Fragment.Read(Fragment.MinimalHarvesting);
            string second = first.Replace(">EX-H01<", ">EX-H02<", StringComparison.Ordinal);

            // Act
            List<string> ids = Read(first).Concat(Read(second))
                .Select(telemetry => telemetry switch { Stem stem => stem.Id, Log log => log.Id, _ => throw new InvalidOperationException() })
                .ToList();

            // Assert
            Assert.Equal(10, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        }

        /// <summary>
        /// StanForD spec 002 (#155), a known limit: the Id is not global. Two machines whose users gave them the
        /// same user id, working the same contract with the same keys, give the same Ids
        /// </summary>
        [Fact]
        public void TwoMachinesWithTheSameUserId_ItShould_GiveTheSameIds()
        {
            // Arrange: another machine key, the same user id
            string first = Fragment.Read(Fragment.MinimalHarvesting);
            string second = first.Replace(Fragment.MachineKey.ToString("D"), "0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d", StringComparison.Ordinal);

            // Act
            List<string> ids = Read(first).Select(Id).ToList();
            List<string> otherIds = Read(second).Select(Id).ToList();

            // Assert
            Assert.NotEqual(first, second);
            Assert.Equal(ids, otherIds);
        }

        /// <summary>
        /// StanForD spec 002 (#155): the machine's own key is not read, so one that is not a GUID (real machines
        /// write 18 digits) reads as well
        /// </summary>
        [Fact]
        public void MachineKeyThatIsNoGuid_ItShould_ReadAsWell()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace(Fragment.MachineKey.ToString("D"), "123456789012345678", StringComparison.Ordinal);

            // Act
            List<Stem> stems = Read(xml).OfType<Stem>().ToList();

            // Assert
            Assert.Equal($"{Prefix}-619254", stems[0].Id);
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
        /// StanForD spec 002 (#155): the contract is part of the Id, so a stem of an object without a contract
        /// number cannot be identified and fails, naming the stem and the object (real documents have such
        /// objects)
        /// </summary>
        [Fact]
        public void StemOfAnObjectWithoutContractNumber_ItShould_Throw()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("      <ContractNumber>10000001</ContractNumber>\n", string.Empty, StringComparison.Ordinal);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.DoesNotContain("<ContractNumber>", xml, StringComparison.Ordinal);
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
            Assert.Contains("ContractNumber", exception.Message, StringComparison.Ordinal);
            Assert.Contains("283", exception.Message, StringComparison.Ordinal);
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
        /// FR-004, findings-us5.md section 2: the stem a document repeats from the previous one has the same
        /// Ids in both, so duplicates can be removed downstream
        /// </summary>
        [Fact]
        public void StemRepeatedInNextDocument_ItShould_HaveSameIds()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);
            string next = Fragment.Read(Fragment.MinimalHarvestingNext);

            // Act
            List<string> ids = Read(xml).Select(Id).ToList();
            List<string> nextIds = Read(next).Select(Id).ToList();

            // Assert
            Assert.Equal(
                [$"{Prefix}-619255", $"{Prefix}-619255-1"],
                ids.Intersect(nextIds, StringComparer.Ordinal).Order(StringComparer.Ordinal));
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

        private static string Id(Telemetry telemetry) => telemetry switch
        {
            Stem stem => stem.Id,
            Log log => log.Id,
            _ => throw new InvalidOperationException(telemetry.GetType().Name)
        };
    }
}
