using Forestry.ADX.Tests.Fixtures;
using Xunit;
using static Forestry.ADX.Tests.Fixtures.IdentifiedUploads;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 004, User Story 5 (#229), T035, research R5: <see cref="UploadResult.Timings"/> gives the time an upload
    /// spent in each phase. The fake storage takes a set time on the test clock for the calls of a phase, and the clock
    /// moves in 10 ms steps, so each phase is known within a few steps
    /// </summary>
    public class TimingTests
    {
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(10);

        // a phase may end up to a few clock steps after its calls are answered
        private const double Slack = 40;

        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly IdentifiedUploads _uploads = new();

        private async Task<UploadResult> UploadAsync(byte[] document, UploadOptions? options = null)
        {
            Task<UploadResult> upload = _uploads.StartAsync(document, options ?? CreateOptions());
            await _uploads.RunAsync(Step, upload);
            return await upload;
        }

        private static void Near(TimeSpan actual, double milliseconds) =>
            Assert.InRange(actual.TotalMilliseconds, milliseconds, milliseconds + Slack);

        private int Calls(BlobCall call, string blob = "") =>
            _uploads.Storage.Calls.Count(recorded => recorded.Call == call && recorded.Blob.Contains(blob, StringComparison.Ordinal));

        /// <summary>
        /// The identification's phases, each from the calls that make it: reading the manifest (400 ms), saving it
        /// (500 ms; the save carries the lease id, the manifest's creation does not) and releasing it (100 ms)
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_TimeTheIdentificationPhases()
        {
            // Arrange
            _uploads.Storage.Slow(BlobCall.GetBlob, TimeSpan.FromMilliseconds(400), blob: "manifest/");
            _uploads.Storage.Slow(BlobCall.PutBlob, TimeSpan.FromMilliseconds(500), blob: "manifest/", header: "x-ms-lease-id");
            _uploads.Storage.Slow(BlobCall.Lease, TimeSpan.FromMilliseconds(100), leaseAction: "release");

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3));

            // Assert
            Near(result.Timings.IdentificationLoad, 400);
            Near(result.Timings.IdentificationSave, 500);
            Near(result.Timings.IdentificationRelease, 100);
            Assert.Equal(TimeSpan.Zero, result.Timings.DocumentWait);
            Assert.Equal(TimeSpan.Zero, result.Timings.IdentificationContention);
        }

        /// <summary>
        /// The metrics' phases: every block's request (200 ms each, summed over blocks) and the commits (300 ms, from the
        /// first block list to the last)
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_TimeTheMetricPhases()
        {
            // Arrange
            _uploads.Storage.Slow(BlobCall.PutBlock, TimeSpan.FromMilliseconds(200));
            _uploads.Storage.Slow(BlobCall.PutBlockList, TimeSpan.FromMilliseconds(300));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3));

            // Assert
            int blocks = Calls(BlobCall.PutBlock);
            int lists = Calls(BlobCall.PutBlockList);
            Assert.InRange(result.Timings.MetricUploads.TotalMilliseconds, 200 * blocks, 200 * blocks + Slack * blocks);
            Assert.InRange(result.Timings.MetricCommit.TotalMilliseconds, 300, 300 * lists + Slack);
        }

        /// <summary>
        /// Waiting behind another upload of this client: the second waits while the first holds the manifest
        /// (committing takes it 1 s), and the first waits for nothing
        /// </summary>
        [Fact]
        public async Task UploadAsync_BehindAnotherUploadOfTheClient_ItShould_TimeTheDocumentWait()
        {
            // Arrange
            _uploads.Storage.Slow(BlobCall.PutBlockList, TimeSpan.FromSeconds(1));
            AzureDataExplorerClient client = _uploads.SharedClient;
            using Pause pause = new();

            // Act
            Task<UploadResult> first = _uploads.StartAsync(TestDocuments.Create(2), CreateOptions(pause.Observe), client: client);
            pause.WaitUntilReached();
            Task<UploadResult> second = _uploads.StartAsync(TestDocuments.Create(2, created: Later), CreateOptions(), client: client);
            _uploads.WaitUntilWaiting(1);
            pause.Release();
            await _uploads.RunAsync(Step, first, second);

            // Assert
            Assert.Equal(TimeSpan.Zero, (await first).Timings.DocumentWait);
            Assert.InRange((await second).Timings.DocumentWait.TotalMilliseconds, 1000, double.MaxValue);
            Assert.Equal(TimeSpan.Zero, (await second).Timings.IdentificationContention);
        }

        /// <summary>
        /// Contention: another process holds the lease for 3 s; the upload waits for it from its turn, in jittered
        /// pauses of at most 2 s
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAnotherProcessHoldsTheLease_ItShould_TimeTheContention()
        {
            // Arrange
            _uploads.Storage.Seed(ManifestA, new Manifest("test", ["M7", "A"]).Write());   // as another process left it
            _uploads.Storage.Hold(ManifestA, TimeSpan.FromSeconds(3));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(2));

            // Assert
            Assert.InRange(result.Timings.IdentificationContention.TotalMilliseconds, 3000, 3000 + 2000 + Slack);
            Assert.Equal(TimeSpan.Zero, result.Timings.DocumentWait);
        }

        /// <summary>
        /// Without an identification there is no manifest: no document wait and no identification phases
        /// </summary>
        [Fact]
        public async Task UploadAsync_WithoutAnIdentification_ItShould_TimeOnlyTheMetrics()
        {
            // Arrange
            _uploads.Storage.Slow(BlobCall.PutBlock, TimeSpan.FromMilliseconds(200));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3), TestDocuments.CreateUploadOptions());

            // Assert
            UploadTimings timings = result.Timings;
            Assert.All(
                [timings.DocumentWait, timings.IdentificationContention, timings.IdentificationLoad, timings.IdentificationSave, timings.IdentificationRelease],
                phase => Assert.Equal(TimeSpan.Zero, phase));
            Assert.True(timings.MetricUploads > TimeSpan.Zero, "the blocks were timed");
        }

        /// <summary>
        /// A manifest not saved (its lease lost after the commits) takes no time saving
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenNothingIsSaved_ItShould_TimeNoSave()
        {
            // Arrange
            _uploads.Storage.Slow(BlobCall.PutBlob, TimeSpan.FromMilliseconds(500), blob: "manifest/", header: "x-ms-lease-id");
            _uploads.Storage.Fail(BlobCall.Lease, 409, "LeaseNotPresentWithLeaseOperation", skip: 1, leaseAction: "renew");

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3));

            // Assert
            Assert.False(Assert.Single(result.Manifests).Saved);
            Assert.Equal(TimeSpan.Zero, result.Timings.IdentificationSave);
        }

        /// <summary>
        /// SC-005: the phases partition the upload, so they add up to <see cref="UploadTimings.Total"/>, and none is
        /// negative
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_GivePhasesThatAddUpToTheTotal()
        {
            // Arrange: every kind of call takes time, and another process holds the lease for a while
            _uploads.Storage.Slow(BlobCall.PutBlock, TimeSpan.FromMilliseconds(200));
            _uploads.Storage.Slow(BlobCall.PutBlockList, TimeSpan.FromMilliseconds(300));
            _uploads.Storage.Slow(BlobCall.GetBlob, TimeSpan.FromMilliseconds(400), blob: "manifest/");
            _uploads.Storage.Slow(BlobCall.PutBlob, TimeSpan.FromMilliseconds(500), blob: "manifest/", header: "x-ms-lease-id");
            _uploads.Storage.Seed(ManifestA, new Manifest("test", ["M7", "A"]).Write());   // as another process left it
            _uploads.Storage.Hold(ManifestA, TimeSpan.FromSeconds(1));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(5));

            // Assert
            UploadTimings timings = result.Timings;
            TimeSpan[] phases =
            [
                timings.DocumentWait, timings.IdentificationContention, timings.IdentificationLoad, timings.MetricSerialization,
                timings.MetricUploads, timings.MetricCommit, timings.IdentificationSave, timings.IdentificationRelease
            ];
            Assert.All(phases, phase => Assert.True(phase >= TimeSpan.Zero, $"a phase is negative: {phase}"));
            Assert.Equal(timings.Total, phases.Aggregate(TimeSpan.Zero, (sum, phase) => sum + phase));
            Assert.True(timings.Total >= TimeSpan.FromSeconds(1), $"the total, {timings.Total}, is shorter than the contention");
        }
    }
}
