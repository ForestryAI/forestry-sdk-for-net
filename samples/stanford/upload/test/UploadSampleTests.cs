using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.Samples.StanForD.Upload.Tests
{
    /// <summary>
    /// The upload sample, against Blob Storage in memory
    /// </summary>
    public sealed class UploadSampleTests
    {
        private readonly FakeBlobStorage _storage = new();

        private async Task<(int ExitCode, string Printed)> RunAsync(params string[] args)
        {
            using StringWriter printed = new();
            int exitCode = await UploadSample.RunAsync(args, printed, new FakeTokenProvider(), _storage.CreateOptions());
            return (exitCode, printed.ToString());
        }

        private Task<(int ExitCode, string Printed)> UploadAsync() =>
            RunAsync("--container", FakeBlobStorage.Container.ToString(), "--count", "1");

        [Fact]
        public async Task RunAsync_ItShould_UploadAndPrintEachBlob()
        {
            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotEmpty(_storage.Blobs);
            Assert.All(_storage.Blobs.Where(blob => !blob.Key.StartsWith("manifest/", StringComparison.Ordinal)), blob =>
                Assert.Contains($"Committed {blob.Key} ({blob.Value.ReadLines().Count})", printed, StringComparison.Ordinal));
            Assert.All(_storage.Blobs.Keys.Where(blob => blob.StartsWith("manifest/forestry-ai/", StringComparison.Ordinal)), manifest =>
                Assert.Contains($"Manifest {manifest}: ", printed, StringComparison.Ordinal));
        }

        /// <summary>
        /// Run again, every stem is a copy (ADX spec 003): nothing is committed, no blob is tried, and the copies are
        /// printed (T052)
        /// </summary>
        [Fact]
        public async Task RunAsync_WhenRunAgain_ItShould_CommitNothing()
        {
            // Arrange
            await UploadAsync();

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(0, exitCode);
            Assert.DoesNotContain("Committed", printed, StringComparison.Ordinal);
            Assert.Matches(@"Copies: (Log \d+, )?Stem \d+", printed);
            Assert.Contains(": 0 added, saved", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WithoutTheRole_ItShould_PrintTheRefusalAndExitWith1()
        {
            // Arrange
            // without the role every write is refused: the manifest's, then the blocks'
            _storage.Fail(BlobCall.PutBlob, 403, "AuthorizationPermissionMismatch");
            _storage.Fail(BlobCall.PutBlock, 403, "AuthorizationPermissionMismatch");

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("Storage Blob Data Contributor", printed, StringComparison.Ordinal);
            Assert.Empty(_storage.Blobs);
        }

        [Fact]
        public async Task RunAsync_WhenNothingAnswers_ItShould_ExitWith1()
        {
            // Arrange: e.g. a wrong account name
            _storage.Fail(BlobCall.PutBlock, 0, string.Empty);

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("Nothing committed", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WhenACommitIsRefused_ItShould_ExitWith1()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch");

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("[403 AuthorizationPermissionMismatch]", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WithoutDocuments_ItShould_ExitWith1()
        {
            // Act
            (int exitCode, _) = await RunAsync("--container", FakeBlobStorage.Container.ToString(), "--contract", "00000000");

            // Assert
            Assert.Equal(1, exitCode);
        }

        [Theory]
        [InlineData()]
        [InlineData("--container")]
        [InlineData("--container", "telemetries")]
        [InlineData("--container", "https://forestry.blob.test")]
        [InlineData("--container", "https://forestry.blob.test/telemetries?sig=secret")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--count", "0")]
        [InlineData("--unknown", "1")]
        public async Task RunAsync_WithWrongOptions_ItShould_ExitWith2(params string[] args)
        {
            // Act
            (int exitCode, string printed) = await RunAsync(args);

            // Assert
            Assert.Equal(2, exitCode);
            Assert.Contains("Usage", printed, StringComparison.Ordinal);
            Assert.DoesNotContain("secret", printed, StringComparison.Ordinal);
        }
    }
}
