using System.ClientModel;
using System.Text.Json;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// What a blob's name and metadata say, and what happens to documents sent again (ADX spec 001, User Story 4)
    /// </summary>
    public class IdentityTests
    {
        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly FakeBlobStorage _storage = new();

        private AzureDataExplorerClient CreateClient() =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

        /// <summary>
        /// T049, US4-1, FR-015: the blob is named by source, document and first reading, and its metadata says what it holds
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_NameTheBlobAndDescribeIt()
        {
            // Act
            await UploadAsync(TestDocuments.Create(10));

            // Assert
            (string name, CommittedBlob blob) = Assert.Single(_storage.Blobs);
            Assert.EndsWith("/M7-20261202T101500Z-1.jsonl.gz", name, StringComparison.Ordinal);
            Assert.Equal(("1", "10", "10"), (blob.Metadata["first"], blob.Metadata["last"], blob.Metadata["count"]));
            Assert.Equal("application/x-ndjson", blob.ContentType);
            Assert.DoesNotContain(_storage.Calls, call => call.Headers.Keys.Any(header => header.Contains("content-encoding", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>
        /// T050, US4-2, FR-016, SC-005: the same document sent again changes nothing, and the result says so
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentIsSentAgain_ItShould_LeaveItsBlobsAsTheyAre()
        {
            // Arrange
            byte[] document = TestDocuments.Create(10, contracts: ["A", "B"]);
            await UploadAsync(document);
            IReadOnlyDictionary<string, CommittedBlob> before = _storage.Blobs;

            // Act
            UploadResult result = await UploadAsync(document);

            // Assert
            Assert.Equal([UploadResponseType.AlreadyUploaded, UploadResponseType.AlreadyUploaded], result.Blobs.Select(blob => blob.ResponseType));
            Assert.Equal(2, _storage.Blobs.Count);
            Assert.All(_storage.Blobs, blob => Assert.Same(before[blob.Key], blob.Value));
        }

        /// <summary>
        /// T051, US4-3: a later document starting with the same reading, and holding more, is stored in full beside the
        /// first
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenALaterDocumentRepeatsReadings_ItShould_LoseNothing()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(10));
            CommittedBlob first = _storage.Blobs[TestDocuments.BlobName];

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(15, created: Later));

            // Assert
            UploadedBlob later = Assert.Single(result.Blobs);
            Assert.Equal(UploadResponseType.Committed, later.ResponseType);
            Assert.Same(first, _storage.Blobs[TestDocuments.BlobName]);
            Assert.Equal(15, _storage.Blobs[later.Name].ReadLines().Count);
        }

        /// <summary>
        /// T052, R4: the same document uploaded twice at the same time is stored once, and the blocks of the two uploads
        /// do not mix
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentIsSentTwiceAtOnce_ItShould_StoreItOnce()
        {
            // Arrange
            byte[] document = TestDocuments.Create(200);
            AzureDataExplorerClient client = CreateClient();
            UploadOptions options = null!;
            using Stream first = TestDocuments.AsStream(document);
            using Stream second = TestDocuments.AsStream(document);
            Task<ClientResult<UploadResult>>? overlapping = null;
            int heard = 0;
            options = TestDocuments.CreateUploadOptions(() =>
            {
                DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.AsyncObservers.Add(() => new CallbackObserver(_ =>
                {
                    if (++heard == 100)
                    {
                        overlapping = client.UploadAsync(second, options);
                    }
                }));
                return deserialize;
            });
            options.BlockSize = 1024;

            // Act
            UploadResult result = (await client.UploadAsync(first, options)).Value;
            UploadResult overlappingResult = (await overlapping!).Value;

            // Assert
            Assert.Equal(
                [UploadResponseType.Committed, UploadResponseType.AlreadyUploaded],
                result.Blobs.Concat(overlappingResult.Blobs).Select(blob => blob.ResponseType).Order());
            Assert.Equal(Enumerable.Range(1, 200).Select(n => (long)n), Assert.Single(_storage.Blobs).Value.ReadLines().Select(ReadSequence));
            string[] blocks = [.. _storage.Calls.Where(call => call.Call == BlobCall.PutBlock).Select(call => call.Uri.Query)];
            Assert.Equal(blocks.Length, blocks.Distinct().Count());
        }

        /// <summary>
        /// T053, FR-010, R11: one refused commit does not hide the others, and the result says which is missing and why
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenOneCommitIsRefused_ItShould_CommitTheOthersAndReportIt()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationFailure", blob: "contract=A");

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(10, contracts: ["A", "B"]));

            // Assert
            Assert.Equal(
                [(UploadResponseType.NotCommitted, 403, "AuthorizationFailure"), (UploadResponseType.Committed, null, null)],
                result.Blobs.Select(blob => (blob.ResponseType, blob.Status, blob.ErrorCode)));
            Assert.Contains("contract=B", Assert.Single(_storage.Blobs).Key, StringComparison.Ordinal);
        }

        /// <summary>
        /// T053, R11: the same when no answer comes, after the retries
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenACommitGetsNoAnswer_ItShould_CommitTheOthersAndReportIt()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 0, "", blob: "contract=A");

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(10, contracts: ["A", "B"]));

            // Assert
            Assert.Equal(
                [(UploadResponseType.NotCommitted, null, null), (UploadResponseType.Committed, (int?)null, (string?)null)],
                result.Blobs.Select(blob => (blob.ResponseType, blob.Status, blob.ErrorCode)));
        }

        /// <summary>
        /// T053, FR-016: only an answer saying the blob exists means it is already uploaded. Blob Storage answers 409 for
        /// other reasons too, and then the readings are not stored
        /// </summary>
        [Theory]
        [InlineData(409, "BlobAlreadyExists", UploadResponseType.AlreadyUploaded)]
        [InlineData(412, "ConditionNotMet", UploadResponseType.AlreadyUploaded)]
        [InlineData(409, "ContainerBeingDeleted", UploadResponseType.NotCommitted)]
        [InlineData(404, "ContainerNotFound", UploadResponseType.NotCommitted)]
        public async Task UploadAsync_WhenACommitIsRefused_ItShould_TellWhetherTheBlobExists(int status, string errorCode, UploadResponseType expected)
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, status, errorCode);

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(10));

            // Assert
            Assert.Equal(expected, Assert.Single(result.Blobs).ResponseType);
        }

        private async Task<UploadResult> UploadAsync(byte[] document)
        {
            using Stream stream = TestDocuments.AsStream(document);
            return (await CreateClient().UploadAsync(stream, TestDocuments.CreateUploadOptions())).Value;
        }

        private static long ReadSequence(string line)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            return json.RootElement.GetProperty(nameof(TestReading.Sequence)).GetInt64();
        }
    }
}
