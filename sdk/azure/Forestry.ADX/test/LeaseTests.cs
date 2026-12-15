using Forestry.ADX.Tests.Fixtures;
using Xunit;
using static Forestry.ADX.Tests.Fixtures.IdentifiedUploads;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003, User Story 3 (#213), T039: uploads of one scope at the same time wait for each other's manifest, and
    /// leases are renewed while an upload runs (research R6). Time is the test clock's: no test sleeps
    /// </summary>
    public class LeaseTests
    {
        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly IdentifiedUploads _uploads = new();

        /// <summary>
        /// T039, scenario 1, SC-004: an upload reaching a manifest another holds waits, then reads it as the other left it
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAnotherUploadHoldsTheManifest_ItShould_WaitThenReadIt()
        {
            // Arrange
            Manifest saved = new("test", ["M7", "A"]);
            saved.Add("1", "0.5:0");
            _uploads.Storage.Seed(ManifestA, saved.Write());
            _uploads.Storage.Hold(ManifestA, TimeSpan.FromSeconds(15));

            // Act
            UploadResult result = await _uploads.UploadAsync(TestDocuments.Create(3, created: Later));

            // Assert
            Assert.True(_uploads.LeaseCalls("acquire") > 1, "the upload did not wait");
            Assert.Equal([2, 3], _uploads.StoredSequences("reading/"));
            Assert.Equal(1, result.Copies[typeof(TestReading)]);
            Assert.Equal(["1", "2", "3"], _uploads.ListedKeys());
        }

        /// <summary>
        /// T039, scenario 2: waiting longer than <see cref="UploadOptions.MaxManifestWait"/> fails, naming the manifest,
        /// with nothing committed; since ADX spec 004 (T009) the message says another process held it
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheWaitIsTooLong_ItShould_FailNamingTheManifest()
        {
            // Arrange
            _uploads.Storage.Hold(ManifestA);
            UploadOptions options = CreateOptions();
            options.MaxManifestWait = TimeSpan.FromSeconds(5);

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(3), options);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), upload);

            // Assert
            TimeoutException error = await Assert.ThrowsAsync<TimeoutException>(() => upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Contains("another process", error.Message, StringComparison.Ordinal);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// ADX spec 004 (#225), T009, R2, FR-002: <see cref="UploadOptions.MaxManifestWait"/> counts from the upload's
        /// turn, not from asking: a long wait in the client's line followed by a short contention for the lease succeeds
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenItWaitedInTheLineFirst_ItShould_CountMaxManifestWaitFromItsTurn()
        {
            // Arrange
            using Pause first = new();
            UploadOptions waiting = CreateOptions();
            waiting.MaxManifestWait = TimeSpan.FromSeconds(5);

            // another process takes the lease four times after the first upload's: 250 + 500 + 1000 + 2000 ms of contention
            _uploads.Storage.Fail(BlobCall.Lease, 409, "LeaseAlreadyPresent", times: 4, skip: 1, leaseAction: "acquire");

            // Act
            Task<UploadResult> one = _uploads.StartAsync(TestDocuments.Create(3), CreateOptions(first.Observe), client: _uploads.SharedClient);
            first.WaitUntilReached();
            Task<UploadResult> other = _uploads.StartAsync(TestDocuments.Create(3, firstSequence: 4, created: Later), waiting, client: _uploads.SharedClient);
            _uploads.WaitUntilWaiting(1);

            for (int second = 0; second < 20; second++)
            {
                _uploads.Time.Advance(TimeSpan.FromSeconds(1));
                await Task.Delay(5);
            }

            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, other);

            // Assert
            Assert.True(other.IsCompletedSuccessfully, other.Exception?.Message);
            Assert.Equal([1, 2, 3, 4, 5, 6], _uploads.StoredSequences("reading/"));
        }

        /// <summary>
        /// T039, R6, and ADX spec 004 (#227), T022, R3: the pause still doubles from 250 ms to 2 s, and each wait is drawn
        /// between half the pause and the pause ("equal jitter"); with a fixed random source the waits are known
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhileWaiting_ItShould_WaitBetweenHalfTheStepAndTheStep()
        {
            // Arrange: 0 gives half the pause, 0.999 almost the whole pause, 0.5 three quarters
            _uploads.Random = new SequenceRandom(0, 0.999, 0.5, 0, 0.999);
            _uploads.Storage.Hold(ManifestA);
            UploadOptions options = CreateOptions();
            options.MaxManifestWait = TimeSpan.FromSeconds(8);

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(1), options);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(10), upload);

            // Assert
            await Assert.ThrowsAsync<TimeoutException>(() => upload);
            double[] waits = Waits();
            double[] expected = [125, 500, 750, 1000, 2000];
            Assert.All(expected.Zip(waits), pair => Assert.InRange(pair.Second, pair.First - 15, pair.First + 30));
        }

        /// <summary>
        /// ADX spec 004 (#227), T022, R3: with the default random source the waits are spread, not one fixed schedule,
        /// and each stays within its bounds
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhileWaiting_ItShould_SpreadItsWaits()
        {
            // Arrange
            _uploads.Random = new Random(219);
            _uploads.Storage.Hold(ManifestA);
            UploadOptions options = CreateOptions();
            options.MaxManifestWait = TimeSpan.FromSeconds(12);

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(1), options);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(10), upload);

            // Assert
            await Assert.ThrowsAsync<TimeoutException>(() => upload);
            double[] waits = Waits();
            double[] pauses = [250, 500, 1000, 2000, 2000, 2000, 2000];
            Assert.All(pauses.Zip(waits), pair => Assert.InRange(pair.Second, pair.First / 2 - 15, pair.First + 30));
            Assert.True(waits.Skip(3).Take(4).Distinct().Count() > 1, $"the 2 s waits were all equal: {string.Join(", ", waits)}");
        }

        /// <summary>
        /// ADX spec 004 (#227), T022, scenario 1: however the waits fall, the upload gives up at
        /// <see cref="UploadOptions.MaxManifestWait"/>, not after it
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhileWaitingWithJitter_ItShould_StayWithinMaxManifestWait()
        {
            // Arrange: always the whole pause, so the last wait must be cut short
            _uploads.Random = new SequenceRandom(0.999);
            _uploads.Storage.Hold(ManifestA);
            UploadOptions options = CreateOptions();
            options.MaxManifestWait = TimeSpan.FromSeconds(3);

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(1), options);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(10), upload);

            // Assert
            await Assert.ThrowsAsync<TimeoutException>(() => upload);
            DateTimeOffset[] attempts = LeaseAttempts();
            Assert.InRange((attempts[^1] - attempts[0]).TotalMilliseconds, 0, 3000 + 30);
        }

        /// <summary>
        /// T039, scenario 3: an upload outliving its 15 s lease renews it every 10 s, and once more before the commits and
        /// before the save
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenItOutlivesItsLease_ItShould_RenewIt()
        {
            // Arrange
            using ManualResetEventSlim resume = new();
            int observed = 0;
            UploadOptions options = CreateOptions(_ =>
            {
                if (Interlocked.Increment(ref observed) == 2)
                {
                    resume.Wait(TimeSpan.FromSeconds(30));
                }
            });

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(3), options);
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref observed) == 2, TimeSpan.FromSeconds(10)), "the upload never paused");
            _uploads.Time.Advance(TimeSpan.FromSeconds(10));
            _uploads.Time.Advance(TimeSpan.FromSeconds(10));
            bool renewedTwice = SpinWait.SpinUntil(() => _uploads.LeaseCalls("renew") == 2, TimeSpan.FromSeconds(10));
            bool heldAfter20Seconds = _uploads.Storage.IsLeased(ManifestA);
            resume.Set();
            UploadResult result = await upload;

            // Assert
            Assert.True(renewedTwice, $"renewed {_uploads.LeaseCalls("renew")} times in 20 s");
            Assert.True(heldAfter20Seconds);
            Assert.Equal(4, _uploads.LeaseCalls("renew"));
            Assert.True(Assert.Single(result.Manifests).Saved);
        }

        /// <summary>
        /// T039, R6: a renewal refused before the commits fails the upload, nothing committed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheLeaseIsLostBeforeTheCommits_ItShould_Fail()
        {
            // Arrange
            _uploads.Storage.Fail(BlobCall.Lease, 409, "LeaseNotPresentWithLeaseOperation", leaseAction: "renew");

            // Act
            Task Upload() => _uploads.UploadAsync(TestDocuments.Create(3));

            // Assert
            System.ClientModel.ClientResultException error = await Assert.ThrowsAsync<System.ClientModel.ClientResultException>(Upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Equal(0, _uploads.Storage.Count(BlobCall.PutBlockList));
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
        }

        /// <summary>
        /// T039, R6, R7: a renewal refused after the commits leaves the manifest unsaved: the blobs stay committed, and
        /// the result says the manifest was not saved
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheLeaseIsLostAfterTheCommits_ItShould_NotSave()
        {
            // Arrange
            _uploads.Storage.Fail(BlobCall.Lease, 409, "LeaseNotPresentWithLeaseOperation", skip: 1, leaseAction: "renew");

            // Act
            UploadResult result = await _uploads.UploadAsync(TestDocuments.Create(3));

            // Assert
            Assert.Equal([1, 2, 3], _uploads.StoredSequences("reading/"));
            Assert.False(Assert.Single(result.Manifests).Saved);
            Assert.Empty(_uploads.ListedKeys());
        }

        /// <summary>
        /// T039, edge case: two uploads taking two scopes in opposite orders wait for each other; one times out and
        /// releases what it holds, so no deadlock lasts
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTwoUploadsTakeScopesInOppositeOrders_ItShould_NotDeadlock()
        {
            // Arrange
            const string ManifestB = "manifest/test/M7-B.json";
            UploadOptions first = CreateOptions(WaitAtSecondFor(ManifestB));
            UploadOptions second = CreateOptions(WaitAtSecondFor(ManifestA));

            // Act
            Task<UploadResult> one = _uploads.StartAsync(TestDocuments.Create(2, contracts: ["A", "B"]), first);
            Task<UploadResult> other = _uploads.StartAsync(TestDocuments.Create(2, contracts: ["B", "A"], created: Later), second);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, other);

            // Assert
            Assert.True(one.IsCompleted && other.IsCompleted, "the uploads are still waiting");
            Assert.Contains(new[] { one, other }, upload => upload.Exception?.InnerException is TimeoutException);
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
            Assert.False(_uploads.Storage.IsLeased(ManifestB));
        }

        /// <summary>
        /// T039, R6: waiting pauses the reading: no telemetry after the waiting one is read until the manifest is free
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhileWaiting_ItShould_PauseTheReading()
        {
            // Arrange
            int observed = 0;
            _uploads.Storage.Seed(ManifestA, new Manifest("test", ["M7", "A"]).Write());
            _uploads.Storage.Hold(ManifestA, TimeSpan.FromSeconds(15));
            UploadOptions options = CreateOptions(_ => Interlocked.Increment(ref observed));

            // Act
            Task<UploadResult> upload = _uploads.StartAsync(TestDocuments.Create(5), options);
            Assert.True(SpinWait.SpinUntil(() => _uploads.LeaseCalls("acquire") > 0, TimeSpan.FromSeconds(10)), "the upload never tried to lease");
            for (int step = 0; step < 20; step++)
            {
                _uploads.Time.Advance(TimeSpan.FromMilliseconds(250));
                await Task.Delay(5);
            }

            int whileWaiting = Volatile.Read(ref observed);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), upload);
            await upload;

            // Assert
            Assert.Equal(1, whileWaiting);
            Assert.Equal(5, observed);
        }

        private DateTimeOffset[] LeaseAttempts() =>
            [.. _uploads.Storage.Calls.Where(call => call.Call == BlobCall.Lease && call.Headers["x-ms-lease-action"] == "acquire").Select(call => call.At)];

        /// <summary>
        /// The waits between the upload's attempts to lease, in milliseconds
        /// </summary>
        private double[] Waits()
        {
            DateTimeOffset[] attempts = LeaseAttempts();
            return [.. attempts.Zip(attempts.Skip(1), (first, next) => (next - first).TotalMilliseconds)];
        }

        /// <summary>
        /// At the document's second telemetry, waits until another upload holds <paramref name="manifest"/>
        /// </summary>
        private Action<Forestry.Serialization.Telemetry> WaitAtSecondFor(string manifest)
        {
            int observed = 0;
            return _ =>
            {
                if (Interlocked.Increment(ref observed) == 2)
                {
                    SpinWait.SpinUntil(() => _uploads.Storage.IsLeased(manifest), TimeSpan.FromSeconds(10));
                }
            };
        }
    }
}
