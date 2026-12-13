using System.ClientModel;
using Forestry.ADX.Tests.Fixtures;
using Xunit;
using static Forestry.ADX.Tests.Fixtures.IdentifiedUploads;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003, User Story 4 (#214), T043: a failure at any step loses no stem: commit, then save, then release, so
    /// a failure before the save leaves the manifest as it was, and the next upload stores the stems again (research R7)
    /// </summary>
    public class ManifestFailureTests
    {
        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly IdentifiedUploads _uploads = new();

        private readonly byte[] _saved;

        public ManifestFailureTests()
        {
            // a manifest saved before: key 1
            Manifest saved = new("test", ["M7", "A"]);
            saved.Add("1", "0.5:1");
            _saved = saved.Write();
            _uploads.Storage.Seed(ManifestA, _saved);
        }

        /// <summary>
        /// T043, R7 row 1, scenario 1: a failure before the commits commits nothing, leaves the manifest as it was and
        /// releases it
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenItFailsBeforeTheCommits_ItShould_LeaveTheManifestAsItWas()
        {
            // Arrange
            _uploads.Storage.Fail(BlobCall.PutBlock, 403, "AuthorizationPermissionMismatch");
            UploadOptions options = CreateOptions();
            options.BlockSize = 1;

            // Act
            Task Upload() => _uploads.UploadAsync(TestDocuments.Create(3, parts: 1), options);

            // Assert
            await Assert.ThrowsAsync<ClientResultException>(Upload);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.Equal(_saved, _uploads.Storage.Blobs[ManifestA].Content);
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
        }

        /// <summary>
        /// T043, R7 row 2: a commit refused leaves the others committed and the manifest unsaved and released, as the
        /// result says
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenACommitIsRefused_ItShould_ReleaseTheManifestUnsaved()
        {
            // Arrange
            _uploads.Storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch", times: 1);

            // Act
            UploadResult result = await _uploads.UploadAsync(TestDocuments.Create(3, parts: 1, created: Later));

            // Assert
            Assert.Contains(result.Blobs, blob => blob.ResponseType == UploadResponseType.NotCommitted);
            Assert.Contains(result.Blobs, blob => blob.ResponseType == UploadResponseType.Committed);
            UploadedManifest manifest = Assert.Single(result.Manifests);
            Assert.Equal((2L, false), (manifest.Added, manifest.Saved));
            Assert.Equal(_saved, _uploads.Storage.Blobs[ManifestA].Content);
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
        }

        /// <summary>
        /// T043, R7 row 3, scenarios 2-3, SC-003: a save refused after the commits leaves the manifest at its last saved
        /// version, and the next upload of the document stores its stems again: duplicates, never a loss
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheSaveFails_ItShould_StoreTheStemsAgainNextTime()
        {
            // Arrange
            byte[] document = TestDocuments.Create(3, parts: 1, created: Later);
            _uploads.Storage.Fail(BlobCall.PutBlob, 403, "AuthorizationPermissionMismatch", times: 1, blob: "manifest/", skip: 1);
            UploadResult failed = await _uploads.UploadAsync(document);

            // Act
            UploadResult again = await _uploads.UploadAsync(TestDocuments.Create(3, parts: 1, created: Later.AddHours(1)));

            // Assert
            Assert.False(Assert.Single(failed.Manifests).Saved);
            Assert.True(Assert.Single(again.Manifests).Saved);
            Assert.Equal([2, 2, 3, 3], _uploads.StoredSequences("reading/"));
            Assert.Equal(["1", "2", "3"], _uploads.ListedKeys());
        }

        /// <summary>
        /// T043, scenario 3: a manifest released unsaved is read at its last saved version
        /// </summary>
        [Fact]
        public async Task UploadAsync_AfterAnUnsavedManifest_ItShould_ReadTheLastSavedVersion()
        {
            // Arrange
            _uploads.Storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch", times: 1);
            await _uploads.UploadAsync(TestDocuments.Create(3, parts: 1, created: Later));

            // Act
            UploadResult result = await _uploads.UploadAsync(TestDocuments.Create(3, parts: 1, created: Later.AddHours(1)));

            // Assert
            Assert.Equal(1, result.Copies[typeof(TestReading)]);
            Assert.Equal(2, Assert.Single(result.Manifests).Added);
        }

        /// <summary>
        /// T043: cancelled while reading, the upload fails as before the commits: nothing committed, the manifest as it
        /// was and released
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenCancelledWhileReading_ItShould_LeaveTheManifestAsItWas()
        {
            // Arrange
            using CancellationTokenSource cancellation = new();
            int observed = 0;
            UploadOptions options = CreateOptions(_ =>
            {
                if (Interlocked.Increment(ref observed) == 3)
                {
                    cancellation.Cancel();
                }
            });

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(5, created: Later), options, cancellation.Token);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), upload);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => upload);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.Equal(_saved, _uploads.Storage.Blobs[ManifestA].Content);
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
        }

        /// <summary>
        /// T043: cancelled while waiting for a manifest another upload holds, the upload fails with nothing committed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenCancelledWhileWaiting_ItShould_CommitNothing()
        {
            // Arrange
            using CancellationTokenSource cancellation = new();
            _uploads.Storage.Hold(ManifestA);

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(3, created: Later), CreateOptions(), cancellation.Token);
            Assert.True(SpinWait.SpinUntil(() => _uploads.LeaseCalls("acquire") > 0, TimeSpan.FromSeconds(10)), "the upload never tried to lease");
            cancellation.Cancel();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), upload);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => upload);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.Equal(_saved, _uploads.Storage.Blobs[ManifestA].Content);
        }

        /// <summary>
        /// T043, contract: a manifest that cannot be read fails the upload with <see cref="InvalidDataException"/>,
        /// nothing committed, released
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheManifestIsNotReadable_ItShould_Fail()
        {
            // Arrange
            _uploads.Storage.Seed(ManifestA, "not a manifest"u8.ToArray());

            // Act
            Task Upload() => _uploads.UploadAsync(TestDocuments.Create(3, created: Later));

            // Assert
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(Upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
        }

        /// <summary>
        /// T043, contract: a lease or manifest call refused fails the upload with <see cref="ClientResultException"/>,
        /// naming the manifest, nothing committed
        /// </summary>
        [Theory]
        [InlineData(BlobCall.Lease)]
        [InlineData(BlobCall.GetBlob)]
        [InlineData(BlobCall.PutBlob)]
        public async Task UploadAsync_WhenAManifestCallIsRefused_ItShould_Fail(BlobCall call)
        {
            // Arrange
            _uploads.Storage.Fail(call, 403, "AuthorizationPermissionMismatch", blob: "manifest/");

            // Act
            Task Upload() => _uploads.UploadAsync(TestDocuments.Create(3, created: Later));

            // Assert
            ClientResultException error = await Assert.ThrowsAsync<ClientResultException>(Upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Contains("Storage Blob Data Contributor", error.Message, StringComparison.Ordinal);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.Equal(_saved, _uploads.Storage.Blobs[ManifestA].Content);
        }
    }
}
