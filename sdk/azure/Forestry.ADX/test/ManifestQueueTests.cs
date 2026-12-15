using System.Collections.Concurrent;
using Forestry.ADX.Tests.Fixtures;
using Xunit;
using static Forestry.ADX.Tests.Fixtures.IdentifiedUploads;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 004, User Story 1 (#225), T008: uploads of one client waiting for the same manifest hold it one at a
    /// time, in the order they asked; the line has no deadline (research R1, R2). Time is the test clock's: no test
    /// sleeps
    /// </summary>
    public class ManifestQueueTests
    {
        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly IdentifiedUploads _uploads = new();

        // ---- Uploads in one client ----

        /// <summary>
        /// T008, scenario 1: three uploads of one scope hold the manifest one at a time, in the order they asked, and
        /// all succeed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenThreeUploadsOfOneScopeRunTogether_ItShould_HoldTheManifestInTheOrderAsked()
        {
            // Arrange
            using Pause first = new();
            ConcurrentQueue<int> finished = new();

            // Act
            List<Task<UploadResult>> uploads = [StartInLine(1, first, finished)];
            first.WaitUntilReached();
            uploads.Add(StartInLine(2, null, finished));
            _uploads.WaitUntilWaiting(1);
            uploads.Add(StartInLine(3, null, finished));
            _uploads.WaitUntilWaiting(2);
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), [.. uploads]);

            // Assert
            Assert.All(uploads, upload => Assert.True(upload.IsCompletedSuccessfully, upload.Exception?.Message));
            Assert.Equal([1, 2, 3], finished);
            Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], _uploads.StoredSequences("reading/"));
        }

        /// <summary>
        /// T008, SC-001: twenty uploads of one scope started together all succeed, in order, with the default
        /// <see cref="UploadOptions.MaxManifestWait"/>
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTwentyUploadsOfOneScopeRunTogether_ItShould_CompleteThemAllInOrder()
        {
            // Arrange
            using Pause first = new();
            ConcurrentQueue<int> finished = new();

            // Act
            List<Task<UploadResult>> uploads = [StartInLine(1, first, finished)];
            first.WaitUntilReached();

            for (int document = 2; document <= 20; document++)
            {
                uploads.Add(StartInLine(document, null, finished));
                _uploads.WaitUntilWaiting(document - 1);
            }

            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), [.. uploads]);

            // Assert
            Assert.All(uploads, upload => Assert.True(upload.IsCompletedSuccessfully, upload.Exception?.Message));
            Assert.Equal(Enumerable.Range(1, 20), finished);
            Assert.Equal(60, _uploads.ListedKeys().Count);
        }

        /// <summary>
        /// T008, scenario 2, R2: an upload behind uploads that take longer than
        /// <see cref="UploadOptions.MaxManifestWait"/> still succeeds: the line has no deadline, only the lease does
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheLineTakesLongerThanMaxManifestWait_ItShould_StillSucceed()
        {
            // Arrange
            using Pause first = new();
            UploadOptions holding = CreateOptions(first.Observe);
            UploadOptions waiting = CreateOptions();
            waiting.MaxManifestWait = TimeSpan.FromSeconds(5);

            // Act
            Task<UploadResult> one = Start(TestDocuments.Create(3), holding);
            first.WaitUntilReached();
            Task<UploadResult> other = Start(TestDocuments.Create(3, firstSequence: 4, created: Later), waiting);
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
        /// T008, scenario 3, FR-003: an upload cancelled in the line leaves it at once, nothing committed, and the next
        /// upload is not delayed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenCancelledInTheLine_ItShould_LeaveAtOnceAndNotDelayTheNext()
        {
            // Arrange
            using Pause first = new();
            using CancellationTokenSource cancel = new();

            // Act
            Task<UploadResult> one = Start(TestDocuments.Create(3), CreateOptions(first.Observe));
            first.WaitUntilReached();
            Task<UploadResult> cancelled = Start(TestDocuments.Create(3, firstSequence: 4, created: Later), CreateOptions(), cancel.Token);
            _uploads.WaitUntilWaiting(1);
            Task<UploadResult> next = Start(TestDocuments.Create(3, firstSequence: 7, created: Later.AddHours(1)), CreateOptions());
            _uploads.WaitUntilWaiting(2);
            await cancel.CancelAsync();
            bool leftAtOnce = SpinWait.SpinUntil(() => cancelled.IsCompleted, TimeSpan.FromSeconds(10));
            int waitingAfterCancel = _uploads.Waiting();
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, next);

            // Assert
            Assert.True(leftAtOnce, "the cancelled upload kept waiting");
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
            Assert.Equal(1, waitingAfterCancel);
            Assert.True(next.IsCompletedSuccessfully, next.Exception?.Message);
            Assert.Equal([1, 2, 3, 7, 8, 9], _uploads.StoredSequences("reading/"));
        }

        /// <summary>
        /// T008, scenario 4: uploads of two scopes in one client never wait for each other
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenUploadsOfTwoScopesRunTogether_ItShould_NotWaitForEachOther()
        {
            // Arrange
            using Pause first = new();

            // Act
            Task<UploadResult> scopeA = Start(TestDocuments.Create(3), CreateOptions(first.Observe));
            first.WaitUntilReached();
            Task<UploadResult> scopeB = Start(TestDocuments.Create(3, contracts: ["B"], firstSequence: 4), CreateOptions());
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), scopeB);
            bool bDoneWhileAHolds = scopeB.IsCompletedSuccessfully && !scopeA.IsCompleted;
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), scopeA);

            // Assert
            Assert.True(bDoneWhileAHolds, "the upload of scope B waited for scope A");
            Assert.True(scopeA.IsCompletedSuccessfully, scopeA.Exception?.Message);
        }

        /// <summary>
        /// T008, R1: while an upload of the client holds the manifest, the uploads waiting behind it make no Blob Storage
        /// calls: only the head of the line tries the lease
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhileAnUploadOfTheClientHolds_ItShould_NotLetTheWaitersCallBlobStorage()
        {
            // Arrange
            using Pause first = new();

            // Act
            Task<UploadResult> one = Start(TestDocuments.Create(3), CreateOptions(first.Observe));
            first.WaitUntilReached();
            Task<UploadResult> two = Start(TestDocuments.Create(3, firstSequence: 4, created: Later), CreateOptions());
            Task<UploadResult> three = Start(TestDocuments.Create(3, firstSequence: 7, created: Later.AddHours(1)), CreateOptions());
            _uploads.WaitUntilWaiting(2);
            int callsBefore = _uploads.Storage.Calls.Count(call => call.Blob == ManifestA);

            for (int step = 0; step < 40; step++)
            {
                _uploads.Time.Advance(TimeSpan.FromMilliseconds(250));
                await Task.Delay(5);
            }

            int waitersCalls = _uploads.Storage.Calls.Count(call => call.Blob == ManifestA && call.Headers.GetValueOrDefault("x-ms-lease-action") != "renew") - callsBefore;
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, two, three);

            // Assert
            Assert.Equal(0, waitersCalls);
            Assert.Equal(3, _uploads.LeaseCalls("acquire"));
        }

        /// <summary>
        /// T008, R1: an upload that fails while it holds the manifest still passes the turn on
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheHolderFails_ItShould_PassTheTurnOn()
        {
            // Arrange
            using Pause first = new();
            int observed = 0;
            UploadOptions failingOptions = CreateOptions(telemetry =>
            {
                first.Observe(telemetry);

                if (Interlocked.Increment(ref observed) == 3)
                {
                    throw new InvalidDataException("The document is cut.");
                }
            });

            // Act
            Task<UploadResult> failing = Start(TestDocuments.Create(3), failingOptions);
            first.WaitUntilReached();
            Task<UploadResult> next = Start(TestDocuments.Create(3, firstSequence: 4, created: Later), CreateOptions());
            _uploads.WaitUntilWaiting(1);
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), failing, next);

            // Assert
            Assert.False(failing.IsCompletedSuccessfully, "the first upload did not fail");
            Assert.True(next.IsCompletedSuccessfully, next.Exception?.Message);
            Assert.Equal(["4", "5", "6"], _uploads.ListedKeys());
        }

        /// <summary>
        /// T008, FR-004: once the uploads finish, the client keeps no line, whatever the scopes
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheUploadsFinish_ItShould_KeepNoLine()
        {
            // Arrange
            using Pause first = new();

            // Act
            Task<UploadResult> one = Start(TestDocuments.Create(3), CreateOptions(first.Observe));
            first.WaitUntilReached();
            Task<UploadResult> two = Start(TestDocuments.Create(3, firstSequence: 4, created: Later), CreateOptions());
            Task<UploadResult> other = Start(TestDocuments.Create(3, contracts: ["B"], firstSequence: 7), CreateOptions());
            _uploads.WaitUntilWaiting(1);
            first.Release();
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, two, other);

            // Assert
            Assert.All(new[] { one, two, other }, upload => Assert.True(upload.IsCompletedSuccessfully, upload.Exception?.Message));
            Assert.Equal(0, _uploads.SharedClient.Queue.Count);
        }

        /// <summary>
        /// T008, R1 "Limit", proposed for the review gate: two uploads of one client taking two scopes in opposite orders
        /// would wait for each other forever in a line without a deadline. An upload that already holds a manifest waits
        /// in the line only up to <see cref="UploadOptions.MaxManifestWait"/>, then fails with
        /// <see cref="TimeoutException"/> and releases what it holds. As spec 003's test across processes: no deadlock
        /// lasts; here both join each other's line at the same instant of the test clock, so both may time out
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTwoUploadsOfOneClientTakeScopesInOppositeOrders_ItShould_NotDeadlock()
        {
            // Arrange
            const string ManifestB = "manifest/test/M7-B.json";
            UploadOptions first = CreateOptions(WaitAtSecondFor(ManifestB));
            UploadOptions second = CreateOptions(WaitAtSecondFor(ManifestA));

            // Act
            Task<UploadResult> one = Start(TestDocuments.Create(2, contracts: ["A", "B"]), first);
            Task<UploadResult> other = Start(TestDocuments.Create(2, contracts: ["B", "A"], created: Later), second);
            await _uploads.RunAsync(TimeSpan.FromMilliseconds(250), one, other);

            // Assert
            Assert.True(one.IsCompleted && other.IsCompleted, "the uploads are still waiting");
            Assert.Contains(new[] { one, other }, upload => upload.Exception?.InnerException is TimeoutException);
            Assert.False(_uploads.Storage.IsLeased(ManifestA));
            Assert.False(_uploads.Storage.IsLeased(ManifestB));
            Assert.Equal(0, _uploads.SharedClient.Queue.Count);
        }

        // ---- The line alone ----

        /// <summary>
        /// T008, R1: a turn passed while the next waiter is being cancelled goes to the waiter after it
        /// </summary>
        [Fact]
        public async Task PassTurn_WhenTheNextWaiterWasCancelled_ItShould_GiveTheTurnToTheOneAfter()
        {
            // Arrange
            ManifestQueue queue = new();
            using CancellationTokenSource cancel = new();
            await queue.TakeTurnAsync(ManifestA, CancellationToken.None);
            Task cancelled = queue.TakeTurnAsync(ManifestA, cancel.Token).AsTask();
            Task after = queue.TakeTurnAsync(ManifestA, CancellationToken.None).AsTask();

            // Act
            await cancel.CancelAsync();
            queue.PassTurn(ManifestA);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
            await after.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(0, queue.Waiting(ManifestA));
        }

        /// <summary>
        /// T008, R1: a line not held is taken at once, without waiting
        /// </summary>
        [Fact]
        public void TakeTurnAsync_WhenTheLineIsFree_ItShould_CompleteAtOnce()
        {
            // Arrange
            ManifestQueue queue = new();

            // Act
            ValueTask turn = queue.TakeTurnAsync(ManifestA, CancellationToken.None);

            // Assert
            Assert.True(turn.IsCompletedSuccessfully);
            Assert.Equal(1, queue.Count);
        }

        /// <summary>
        /// T008, FR-004: the last turn passed with nobody waiting removes the line
        /// </summary>
        [Fact]
        public async Task PassTurn_WhenNobodyWaits_ItShould_RemoveTheLine()
        {
            // Arrange
            ManifestQueue queue = new();
            await queue.TakeTurnAsync(ManifestA, CancellationToken.None);

            // Act
            queue.PassTurn(ManifestA);

            // Assert
            Assert.Equal(0, queue.Count);
        }

        private Task<UploadResult> Start(byte[] document, UploadOptions options, CancellationToken cancellationToken = default) =>
            _uploads.StartAsync(document, options, cancellationToken, _uploads.SharedClient);

        /// <summary>
        /// Starts document <paramref name="number"/> of a line of one scope in the shared client (three readings each,
        /// sequences following on), recording when it finishes
        /// </summary>
        private Task<UploadResult> StartInLine(int number, Pause? pause, ConcurrentQueue<int> finished)
        {
            byte[] document = TestDocuments.Create(3, firstSequence: (number - 1) * 3 + 1, created: TestDocuments.Created.AddHours(number));
            Task<UploadResult> upload = Start(document, CreateOptions(pause is null ? null : pause.Observe));
            return upload.ContinueWith(done =>
            {
                finished.Enqueue(number);
                return done;
            }, TaskScheduler.Default).Unwrap();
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
