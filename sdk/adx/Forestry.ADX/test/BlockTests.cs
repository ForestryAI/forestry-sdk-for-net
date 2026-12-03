using System.ClientModel;
using System.Text;
using System.Text.Json;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// Splitting large documents into blocks and blobs (ADX spec 001, User Story 3)
    /// </summary>
    public class BlockTests
    {
        private const int BlockSize = 1024;
        private const int TargetSize = 4 * 1024;

        private readonly FakeBlobStorage _storage = new();

        private AzureDataExplorerClient CreateClient() =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

        /// <summary>
        /// T042, US3-1, FR-007: a block is sent as soon as it reaches the block size, after a whole reading, and can be
        /// decompressed on its own
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_SendBlocksOfTheBlockSize()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = BlockSize;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            CommittedBlob blob = Assert.Single(_storage.Blobs).Value;
            string[][] blocks = [.. blob.Blocks.Select(block => CommittedBlob.ReadLines(block).ToArray())];
            Assert.True(blocks.Length > 10, $"{blocks.Length} blocks");
            Assert.All(blocks[..^1], block => AssertFilled(block, BlockSize));
            Assert.True(Size(blocks[^1]) < BlockSize + Size(blocks[^1][^1..]));
            Assert.Equal(blob.ReadLines(), blocks.SelectMany(block => block));
        }

        /// <summary>
        /// T043, US3-2, FR-008: a blob reaching the target size is followed by another one, named by its own first
        /// reading; together they hold every reading once, and all are committed after the document
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenABlobReachesTheTargetSize_ItShould_StartAnother()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = BlockSize;
            options.TargetSize = TargetSize;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200));

            // Act
            ClientResult<UploadResult> result = await CreateClient().UploadAsync(document, options);

            // Assert
            string[][] blobs = [.. result.Value.Blobs.Select(blob => _storage.Blobs[blob.Name].ReadLines().ToArray())];
            Assert.True(blobs.Length > 3, $"{blobs.Length} blobs");
            Assert.All(blobs[..^1], blob => AssertFilled(blob, TargetSize));
            Assert.Equal(Enumerable.Range(1, 200).Select(n => (long)n), blobs.SelectMany(blob => blob).Select(ReadSequence));
            Assert.All(result.Value.Blobs.Zip(blobs), pair =>
            {
                Assert.EndsWith($"-{ReadSequence(pair.Second[0])}.jsonl.gz", pair.First.Name, StringComparison.Ordinal);
                Assert.Equal((ReadSequence(pair.Second[0]), ReadSequence(pair.Second[^1])), (pair.First.First, pair.First.Last));
            });
            BlobCall[] calls = [.. _storage.Calls.Select(call => call.Call)];
            Assert.All(calls[^blobs.Length..], call => Assert.Equal(BlobCall.PutBlockList, call));
            Assert.Equal(blobs.Length, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// T043: only the partition whose blob is full starts another
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenOnePartitionIsFull_ItShould_KeepTheOthersBlob()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = BlockSize;
            options.TargetSize = TargetSize;
            string[] contracts = [.. Enumerable.Repeat("A", 19), "B"];
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200, contracts));

            // Act
            await CreateClient().UploadAsync(document, options);

            // Assert
            Assert.True(_storage.Blobs.Keys.Count(name => name.Contains("contract=A", StringComparison.Ordinal)) > 3);
            Assert.Equal(10, Assert.Single(_storage.Blobs, blob => blob.Key.Contains("contract=B", StringComparison.Ordinal)).Value.ReadLines().Count);
        }

        /// <summary>
        /// T044, US3-3: a document failing after a blob was full commits nothing, not even that blob
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenReadingFailsAfterABlobWasFull_ItShould_CommitNothing()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = BlockSize;
            options.TargetSize = TargetSize;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(200, unreadable: 150));

            // Act
            Exception? exception = await Record.ExceptionAsync(() => CreateClient().UploadAsync(document, options));

            // Assert
            Assert.NotNull(exception);
            Assert.True(_storage.Calls.Select(call => call.Blob).Distinct().Count() > 1);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// Sizes that contradict each other are refused before anything is sent
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheBlockSizeIsAboveTheTargetSize_ItShould_Throw()
        {
            // Arrange
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = TargetSize;
            options.TargetSize = BlockSize;
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10));

            // Act
            Task Upload() => CreateClient().UploadAsync(document, options);

            // Assert
            await Assert.ThrowsAsync<ArgumentException>("options", Upload);
            Assert.Empty(_storage.Calls);
        }

        /// <summary>
        /// The lines reach the size, and did not before the last one
        /// </summary>
        private static void AssertFilled(string[] lines, int size)
        {
            Assert.True(Size(lines) >= size, $"{Size(lines)} bytes are under {size}");
            Assert.True(Size(lines[..^1]) < size, $"{Size(lines[..^1])} bytes were already {size}");
        }

        /// <summary>
        /// Bytes of JSON Lines, with a line feed per line
        /// </summary>
        private static int Size(string[] lines) => lines.Sum(line => Encoding.UTF8.GetByteCount(line) + 1);

        private static long ReadSequence(string line)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            return json.RootElement.GetProperty(nameof(TestReading.Sequence)).GetInt64();
        }
    }
}
