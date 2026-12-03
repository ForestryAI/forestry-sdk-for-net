using System.ClientModel;
using System.IO.Pipelines;
using System.Text.Json;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// Creating the client and uploading a document (ADX spec 001, User Story 1)
    /// </summary>
    public class UploadTests
    {
        /// <summary>
        /// Small enough that a document of 200 readings is put as many blocks
        /// </summary>
        private const long SmallBlock = 1024;

        private readonly FakeBlobStorage _storage = new();

        private AzureDataExplorerClient CreateClient() =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

        /// <summary>
        /// T010, US1-1: the document's readings are in one committed blob, in order
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenReadingsShareAPartition_ItShould_CommitThemInOneBlob()
        {
            // Arrange
            AzureDataExplorerClient client = CreateClient();
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            await client.UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            (string name, CommittedBlob blob) = Assert.Single(_storage.Blobs);
            Assert.Equal(TestDocuments.BlobName, name);
            Assert.Equal(Enumerable.Range(1, 10).Select(n => (long)n), blob.ReadLines().Select(ReadSequence));
        }

        /// <summary>
        /// T010, SC-002: the result says what was committed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenCommitted_ItShould_ReturnTheBlob()
        {
            // Arrange
            AzureDataExplorerClient client = CreateClient();
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            ClientResult<UploadResult> result = await client.UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            UploadedBlob blob = Assert.Single(result.Value.Blobs);
            Assert.Equal(UploadResponseType.Committed, blob.ResponseType);
            Assert.Equal(TestDocuments.BlobName, blob.Name);
            Assert.Equal(typeof(TestReading), blob.TelemetryType);
            Assert.Equal(1, blob.First);
            Assert.Equal(10, blob.Last);
            Assert.Equal(10, blob.Count);
        }

        /// <summary>
        /// T011, US1-2: a Stream and a PipeReader give the same blobs
        /// </summary>
        [Fact]
        public async Task UploadAsync_FromAPipeReader_ItShould_CommitTheSameBlobsAsFromAStream()
        {
            // Arrange
            byte[] document = TestDocuments.Create(10, contracts: ["A", "B"]);
            FakeBlobStorage fromStream = new();
            AzureDataExplorerClient streamClient = new(FakeBlobStorage.Container, new FakeTokenProvider(), fromStream.CreateOptions());
            using Stream stream = TestDocuments.AsStream(document);
            await streamClient.UploadAsync(stream, TestDocuments.CreateUploadOptions());
            PipeReader pipe = TestDocuments.AsPipeReader(document);

            // Act
            await CreateClient().UploadAsync(pipe, TestDocuments.CreateUploadOptions());

            // Assert
            Assert.Equal(2, _storage.Blobs.Count);
            Assert.Equal(Contents(fromStream), Contents(_storage));
        }

        /// <summary>
        /// T012, US1-3: blocks are put while the document is still being read, before anything is committed
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_PutBlocksWhileReading()
        {
            // Arrange
            (int Blocks, int Commits) atLastReading = default;
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(_ =>
                atLastReading = (_storage.Count(BlobCall.PutBlock), _storage.Count(BlobCall.PutBlockList))));
            UploadOptions options = TestDocuments.CreateUploadOptions(() => deserialize);
            options.BlockSize = SmallBlock;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            Assert.True(atLastReading.Blocks > 1, $"{atLastReading.Blocks} blocks were put before the last reading");
            Assert.Equal(0, atLastReading.Commits);
        }

        /// <summary>
        /// T012, FR-009: a blob of several blocks is committed once, after its final block, with all of them
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenABlobHasSeveralBlocks_ItShould_CommitOnceAfterTheFinalBlock()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = SmallBlock;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            BlobCall[] calls = [.. _storage.Calls.Select(call => call.Call)];
            Assert.True(calls.Length > 3, $"{calls.Length} calls are too few for several blocks and a commit");
            Assert.All(calls[..^1], call => Assert.Equal(BlobCall.PutBlock, call));
            Assert.Equal(BlobCall.PutBlockList, calls[^1]);
            Assert.Equal(200, Assert.Single(_storage.Blobs).Value.ReadLines().Count);
        }

        /// <summary>
        /// T012, FR-009: with several blobs, the first commit comes after the last block of them all
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenThereAreSeveralBlobs_ItShould_CommitOnlyAfterEveryBlock()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = SmallBlock;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200, contracts: ["A", "B"]));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            BlobCall[] calls = [.. _storage.Calls.Select(call => call.Call)];
            Assert.Equal(2, _storage.Count(BlobCall.PutBlockList));
            Assert.True(Array.LastIndexOf(calls, BlobCall.PutBlock) < Array.IndexOf(calls, BlobCall.PutBlockList));
        }

        /// <summary>
        /// T014, US1-5: a call refused for a moment is retried, and the blob is committed once
        /// </summary>
        [Theory]
        [InlineData(BlobCall.PutBlock)]
        [InlineData(BlobCall.PutBlockList)]
        public async Task UploadAsync_WhenACallFailsOnce_ItShould_RetryIt(BlobCall call)
        {
            // Arrange
            _storage.Fail(call, 503, "ServerBusy", times: 1);
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            ClientResult<UploadResult> result = await CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            Assert.Equal(2, _storage.Count(call));
            Assert.Equal(UploadResponseType.Committed, Assert.Single(result.Value.Blobs).ResponseType);
            Assert.Equal(10, Assert.Single(_storage.Blobs).Value.ReadLines().Count);
        }

        /// <summary>
        /// T015, US1-6, FR-009: a document that cannot be read to its end leaves nothing for ADX to see, and the
        /// caller gets the deserialization's own exception
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheDocumentCannotBeRead_ItShould_ThrowAndCommitNothing()
        {
            // Arrange
            byte[] document = TestDocuments.Create(200, unreadable: 150);
            Exception expected = await Assert.ThrowsAnyAsync<Exception>(() => ReadAsync(document));
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = SmallBlock;
            using Stream stream = TestDocuments.AsStream(document);

            // Act
            Exception? actual = await Record.ExceptionAsync(() => CreateClient().UploadAsync(stream, options));

            // Assert
            Assert.IsType(expected.GetType(), actual);
            Assert.True(_storage.Count(BlobCall.PutBlock) > 1);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// T015, US1-7, FR-009: cancelling in the middle of a document commits nothing
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenCancelledWhileReading_ItShould_ThrowAndCommitNothing()
        {
            // Arrange
            using CancellationTokenSource cancellation = new();
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(telemetry =>
            {
                if (((TestReading)telemetry).Sequence == 150)
                {
                    cancellation.Cancel();
                }
            }));
            UploadOptions options = TestDocuments.CreateUploadOptions(() => deserialize);
            options.BlockSize = SmallBlock;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200));

            // Act
            Task<ClientResult<UploadResult>> Upload() => CreateClient().UploadAsync(document, options, cancellation.Token);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Upload);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// T017, edge case: a document without telemetries sends nothing
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheDocumentHasNoTelemetries_ItShould_SendNothing()
        {
            // Arrange
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(0));

            // Act
            ClientResult<UploadResult> result = await CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions());

            // Assert
            Assert.Empty(_storage.Calls);
            Assert.Empty(result.Value.Blobs);
        }

        /// <summary>
        /// T017, edge case: the caller's own observers keep working beside the client's
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheCallerObservesToo_ItShould_LetItHearEveryReading()
        {
            // Arrange
            List<long> heard = [];
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(telemetry => heard.Add(((TestReading)telemetry).Sequence)));
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            await CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions(() => deserialize));

            // Assert
            Assert.Equal(Enumerable.Range(1, 10).Select(n => (long)n), heard);
        }

        /// <summary>
        /// T017, R8: upload options are reused, but each upload gets a blob definition of its own
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenOptionsAreReused_ItShould_CreateABlobDefinitionPerUpload()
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
            using Stream second = TestDocuments.AsStream(TestDocuments.Create(5, created: TestDocuments.Created.AddHours(1)));

            // Act
            await client.UploadAsync(first, options);
            await client.UploadAsync(second, options);

            // Assert
            Assert.Equal([10, 5], definitions.Select(definition => definition.PartitionCalls));
        }

        /// <summary>
        /// R7: uploads one after another share deserialize options
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenUploadsFollowEachOther_ItShould_CreateDeserializeOptionsOnce()
        {
            // Arrange
            int created = 0;
            UploadOptions options = TestDocuments.CreateUploadOptions(() =>
            {
                created++;
                return TestDocuments.CreateDeserializeOptions();
            });
            AzureDataExplorerClient client = CreateClient();
            using Stream first = TestDocuments.AsStream(TestDocuments.Create(10));
            using Stream second = TestDocuments.AsStream(TestDocuments.Create(5, created: TestDocuments.Created.AddHours(1)));

            // Act
            await client.UploadAsync(first, options);
            await client.UploadAsync(second, options);

            // Assert
            Assert.Equal(1, created);
            Assert.Equal([10, 5], _storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).Select(blob => blob.Value.ReadLines().Count));
        }

        /// <summary>
        /// R7: an upload starting in the middle of another works, also with enumeration policies, whose options read one
        /// document at a time; each document's readings end up in its own blob
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenUploadsOverlap_ItShould_UploadBothDocuments()
        {
            // Arrange
            AzureDataExplorerClient client = CreateClient();
            using Stream first = TestDocuments.AsStream(TestDocuments.Create(10));
            using Stream second = TestDocuments.AsStream(TestDocuments.Create(5, created: TestDocuments.Created.AddHours(1)));
            UploadOptions options = null!;
            Task<ClientResult<UploadResult>>? overlapping = null;
            bool isStarted = false;
            options = TestDocuments.CreateUploadOptions(() =>
            {
                DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.Policies.Add(new UnchangedPolicy());
                deserialize.AsyncObservers.Add(() => new CallbackObserver(_ =>
                {
                    if (!isStarted)
                    {
                        isStarted = true;
                        overlapping = client.UploadAsync(second, options);
                    }
                }));
                return deserialize;
            });

            // Act
            ClientResult<UploadResult> result = await client.UploadAsync(first, options);
            ClientResult<UploadResult> overlappingResult = await overlapping!;

            // Assert
            Assert.Equal(10, Assert.Single(result.Value.Blobs).Count);
            Assert.Equal(5, Assert.Single(overlappingResult.Value.Blobs).Count);
            Assert.Equal([10, 5], _storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).Select(blob => blob.Value.ReadLines().Count));
        }

        /// <summary>
        /// R7: deserialize options used before cannot be observed, and the message says what to do
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenDeserializeOptionsWereUsed_ItShould_Throw()
        {
            // Arrange
            DeserializeOptions used = TestDocuments.CreateDeserializeOptions();
            await ReadAsync(TestDocuments.Create(1), used);
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            Task Upload() => CreateClient().UploadAsync(document, TestDocuments.CreateUploadOptions(() => used));

            // Assert
            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(Upload);
            Assert.Contains(nameof(UploadOptions.CreateDeserializeOptions), exception.Message);
            Assert.Empty(_storage.Calls);
        }

        /// <summary>
        /// T017: missing arguments are refused by name, before anything is sent
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAnArgumentIsNull_ItShould_ThrowNamingIt()
        {
            // Arrange
            AzureDataExplorerClient client = CreateClient();
            UploadOptions options = TestDocuments.CreateUploadOptions();

            // Act
            Task Stream() => client.UploadAsync((Stream)null!, options);
            Task Pipe() => client.UploadAsync((PipeReader)null!, options);
            Task Options() => client.UploadAsync(System.IO.Stream.Null, null!);

            // Assert
            await Assert.ThrowsAsync<ArgumentNullException>("document", Stream);
            await Assert.ThrowsAsync<ArgumentNullException>("document", Pipe);
            await Assert.ThrowsAsync<ArgumentNullException>("options", Options);
        }

        private static long ReadSequence(string line)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            return json.RootElement.GetProperty(nameof(TestReading.Sequence)).GetInt64();
        }

        /// <summary>
        /// Every blob's name and lines, in name order
        /// </summary>
        private static IEnumerable<string> Contents(FakeBlobStorage storage) =>
            storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).SelectMany(blob => blob.Value.ReadLines().Prepend(blob.Key));

        /// <summary>
        /// Reads a document without the client
        /// </summary>
        private static async Task ReadAsync(byte[] document, DeserializeOptions? options = null)
        {
            using Stream stream = TestDocuments.AsStream(document);

            await foreach (Telemetry _ in TelemetrySerialization.DeserializeAsync(stream, options ?? TestDocuments.CreateDeserializeOptions()))
            {
            }
        }

        /// <summary>
        /// Changes nothing, but makes its options read one document at a time
        /// </summary>
        private sealed class UnchangedPolicy : EnumerationPolicy
        {
            public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next) => next(telemetry);
        }
    }
}
