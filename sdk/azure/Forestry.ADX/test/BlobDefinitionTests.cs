using System.ClientModel;
using System.Text.Json;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization.Xml;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// Where a blob definition sends telemetries, and what the client refuses from it (ADX spec 001, User Story 2)
    /// </summary>
    public class BlobDefinitionTests
    {
        private static readonly DateOnly NextDay = TestDocuments.Day.AddDays(1);

        private readonly FakeBlobStorage _storage = new();

        private AzureDataExplorerClient CreateClient() =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

        /// <summary>
        /// T025, US2-1: readings of two contracts, taking turns, end up in a blob per contract
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenContractsTakeTurns_ItShould_CommitABlobPerContract()
        {
            // Arrange
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10, contracts: ["A", "B"]));

            // Act
            await CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            Assert.Equal(2, _storage.Blobs.Count);
            Assert.Equal(["A"], ReadContracts("reading/day=2026-12-02/contract=A/M7-20261202T101500Z-1.jsonl.gz"));
            Assert.Equal(["B"], ReadContracts("reading/day=2026-12-02/contract=B/M7-20261202T101500Z-2.jsonl.gz"));
        }

        /// <summary>
        /// T025: two days and two contracts give a blob for each day and contract
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentSpansDaysAndContracts_ItShould_CommitABlobForEach()
        {
            // Arrange
            byte[] readings = TestDocuments.Create(20, contracts: ["A", "A", "B", "B"], days: [TestDocuments.Day, NextDay]);
            using Stream document = TestDocuments.AsStream(readings);

            // Act
            await CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            Assert.Equal(
                [
                    "reading/day=2026-12-02/contract=A",
                    "reading/day=2026-12-02/contract=B",
                    "reading/day=2026-12-03/contract=A",
                    "reading/day=2026-12-03/contract=B"
                ],
                _storage.Blobs.Keys.Select(name => name[..name.LastIndexOf('/')]).Order(StringComparer.Ordinal));
        }

        /// <summary>
        /// T026, US2-2, FR-013: the path is asked for once per partition and the name once per blob, however many
        /// telemetries and blobs there are
        /// </summary>
        [Theory]
        [InlineData(100L * 1024 * 1024, false)]
        [InlineData(16L * 1024, true)]
        public async Task UploadAsync_ItShould_AskForEachPathAndNameOnce(long targetSize, bool isSeveralBlobsEach)
        {
            // Arrange
            TestBlobDefinition definition = new();
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.CreateBlobDefinition = () => definition;
            options.BlockSize = 4 * 1024;
            options.TargetSize = targetSize;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(1000, contracts: ["A", "B"]));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            Assert.Equal(isSeveralBlobsEach, _storage.Blobs.Count > 2);
            Assert.Equal(1000, definition.PartitionCalls);
            Assert.Equal(2, definition.PathCalls);
            Assert.Equal(_storage.Blobs.Count, definition.NameCalls);
        }

        /// <summary>
        /// T027, US2-3: telemetries without a partition are in no blob, and counted
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTelemetriesAreLeftOut_ItShould_CountThem()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions(() =>
            {
                DeserializeXmlOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.Telemetries.Add<TestNote>();
                return deserialize;
            });
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10, notes: 3));

            // Act
            ClientResult<UploadResult> result = await CreateClient().UploadAsync(document, options);

            // Assert
            Assert.Equal(10, Assert.Single(_storage.Blobs).Value.ReadLines().Count);
            KeyValuePair<Type, long> leftOut = Assert.Single(result.Value.LeftOut);
            Assert.Equal(typeof(TestNote), leftOut.Key);
            Assert.Equal(3, leftOut.Value);
        }

        /// <summary>
        /// T028, US2-4, FR-014: a path with a character that is not allowed is refused, never escaped
        /// </summary>
        [Theory]
        [InlineData(' ')]
        [InlineData('å')]
        [InlineData('?')]
        [InlineData('\\')]
        [InlineData('#')]
        public Task UploadAsync_WhenAPathHasACharacterNotAllowed_ItShould_RefuseIt(char character) =>
            AssertRefusedAsync(new TestBlobDefinition { Path = $"reading/contract=A{character}B" }, $"reading/contract=A{character}B", $"'{character}'");

        /// <summary>
        /// T028, US2-4, FR-014: the same for a blob's name
        /// </summary>
        [Theory]
        [InlineData(' ')]
        [InlineData('å')]
        [InlineData('?')]
        [InlineData('\\')]
        [InlineData('#')]
        public Task UploadAsync_WhenANameHasACharacterNotAllowed_ItShould_RefuseIt(char character) =>
            AssertRefusedAsync(new TestBlobDefinition { Name = $"M7{character}1" }, $"M7{character}1", $"'{character}'");

        /// <summary>
        /// T028: a path must be folders with names; <c>..</c> would even leave the container
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("/reading")]
        [InlineData("reading/")]
        [InlineData("reading//contract=A")]
        [InlineData("reading/./contract=A")]
        [InlineData("../other")]
        public Task UploadAsync_WhenAPathIsNotFolders_ItShould_RefuseIt(string path) =>
            AssertRefusedAsync(new TestBlobDefinition { Path = path }, $"'{path}'");

        /// <summary>
        /// T028: the same for a blob's name
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("/M7")]
        [InlineData("M7/")]
        [InlineData("../M7")]
        public Task UploadAsync_WhenANameIsNotAFile_ItShould_RefuseIt(string name) =>
            AssertRefusedAsync(new TestBlobDefinition { Name = name }, $"'{name}'");

        /// <summary>
        /// T028: two blobs of one upload with the same name would mix their blocks
        /// </summary>
        [Fact]
        public Task UploadAsync_WhenTwoBlobsHaveTheSameName_ItShould_RefuseTheSecond() =>
            AssertRefusedAsync(new TestBlobDefinition { Path = "reading", Name = "same" }, "reading/same.jsonl.gz");

        /// <summary>
        /// T029, US2-5: the second upload's blob definition knows nothing of the first's
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenOptionsAreReused_ItShould_StartWithAnEmptyBlobDefinition()
        {
            // Arrange
            List<TestBlobDefinition> definitions = [];
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.CreateBlobDefinition = () =>
            {
                definitions.Add(new TestBlobDefinition());
                return definitions[^1];
            };
            AzureDataExplorerClient client = CreateClient();
            using Stream first = TestDocuments.AsStream(TestDocuments.Create(10));
            using Stream second = TestDocuments.AsStream(TestDocuments.Create(10, created: TestDocuments.Created.AddHours(1)));

            // Act
            await client.UploadAsync(first, options);
            await client.UploadAsync(second, options);

            // Assert
            Assert.Equal([1, 1], definitions.Select(definition => definition.PathCalls));
        }

        /// <summary>
        /// Uploads readings of two contracts: the upload fails naming the telemetry type and what was wrong, and commits
        /// nothing
        /// </summary>
        private async Task AssertRefusedAsync(TestBlobDefinition definition, params string[] named)
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.CreateBlobDefinition = () => definition;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10, contracts: ["A", "B"]));

            // Act
            Task Upload() => CreateClient().UploadAsync(document, options);

            // Assert
            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(Upload);
            Assert.All(named.Prepend(nameof(TestReading)), part => Assert.Contains(part, exception.Message, StringComparison.Ordinal));
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// The contracts of a blob's readings, each once
        /// </summary>
        private IEnumerable<string?> ReadContracts(string blobName) =>
            _storage.Blobs[blobName].ReadLines().Select(line =>
            {
                using JsonDocument json = JsonDocument.Parse(line);
                return json.RootElement.GetProperty(nameof(TestReading.Contract)).GetString();
            }).Distinct();
    }
}
