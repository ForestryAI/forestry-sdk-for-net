using System.Collections.Concurrent;
using System.ClientModel;
using System.Diagnostics.Tracing;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003, User Story 2 (#211), T026: the <c>FingerprintMismatch</c> event and its counter (research R14)
    /// </summary>
    /// <remarks>
    /// An event source is one per process and xUnit runs test classes in parallel, so each test uploads a contract of its
    /// own and listens only to its manifest's events. The event's payload, as these shells expect it: <c>identification</c>,
    /// <c>manifest</c>, <c>key</c>, <c>fingerprint</c>, <c>listedFingerprints</c> (joined with <c>", "</c>) and
    /// <c>reaction</c> (its name), all text.
    /// </remarks>
    public class DiagnosticsTests
    {
        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private readonly FakeBlobStorage _storage = new();

        /// <summary>
        /// T026, scenario 4: one event per likely wipe, naming the identification, the manifest, the key, the new
        /// fingerprint, the listed ones and the reaction, whatever the reaction. <see cref="IdentityReaction.Fail"/> stops
        /// at the first
        /// </summary>
        [Theory]
        [InlineData(IdentityReaction.Set, "W1", 2)]
        [InlineData(IdentityReaction.Ignore, "W2", 2)]
        [InlineData(IdentityReaction.Fail, "W3", 1)]
        public async Task UploadAsync_WhenAFingerprintMismatches_ItShould_WriteTheEvent(IdentityReaction reaction, string contract, int events)
        {
            // Arrange
            using FingerprintMismatchListener listener = new($"manifest/test/M7-{contract}.json");
            await UploadAsync(TestDocuments.Create(2, [contract], parts: 2), IdentityReaction.Set);

            // Act
            try
            {
                await UploadAsync(TestDocuments.Create(2, [contract], created: Later, parts: 2, value: 0.7m), reaction);
            }
            catch (InvalidDataException) when (reaction == IdentityReaction.Fail)
            {
            }

            // Assert
            Assert.Equal(events, listener.Events.Count);
            IReadOnlyDictionary<string, object?> first = listener.Events.First();
            Assert.Equal("test", first["identification"]);
            Assert.Equal($"manifest/test/M7-{contract}.json", first["manifest"]);
            Assert.Equal("1", first["key"]);
            Assert.Equal("0.7:1", first["fingerprint"]);
            Assert.Equal("0.5:1", first["listedFingerprints"]);
            Assert.Equal(reaction.ToString(), first["reaction"]);
        }

        /// <summary>
        /// T026: the listed fingerprints are all named, in the order listed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAKeyHasSeveralFingerprints_ItShould_NameThemAll()
        {
            // Arrange
            using FingerprintMismatchListener listener = new("manifest/test/M7-W4.json");
            await UploadAsync(TestDocuments.Create(1, ["W4"]), IdentityReaction.Set);
            await UploadAsync(TestDocuments.Create(1, ["W4"], created: Later, value: 0.7m), IdentityReaction.Set);

            // Act
            await UploadAsync(TestDocuments.Create(1, ["W4"], created: Later.AddHours(1), value: 0.9m), IdentityReaction.Set);

            // Assert
            Assert.Equal("0.5:0, 0.7:0", listener.Events.Last()["listedFingerprints"]);
        }

        /// <summary>
        /// T026: a copy writes no event, nor does a listed key when the identification gives no fingerprint
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenNothingMismatches_ItShould_WriteNoEvent()
        {
            // Arrange
            using FingerprintMismatchListener copies = new("manifest/test/M7-W5.json");
            using FingerprintMismatchListener unprinted = new("manifest/test/M7-W6.json");
            byte[] document = TestDocuments.Create(3, ["W5"], parts: 1);
            TestIdentification withoutFingerprint = new() { WithFingerprint = false };
            await UploadAsync(document, IdentityReaction.Set);
            await UploadAsync(TestDocuments.Create(3, ["W6"], parts: 1), IdentityReaction.Set, withoutFingerprint);

            // Act
            await UploadAsync(document, IdentityReaction.Set);
            await UploadAsync(TestDocuments.Create(3, ["W6"], created: Later, parts: 1, value: 0.7m), IdentityReaction.Set, withoutFingerprint);

            // Assert
            Assert.Empty(copies.Events);
            Assert.Empty(unprinted.Events);
        }

        /// <summary>
        /// T026: the <c>fingerprint-mismatch</c> counter counts the events
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAFingerprintMismatches_ItShould_IncrementTheCounter()
        {
            // Arrange
            using FingerprintMismatchListener listener = new("manifest/test/M7-W7.json", counterInterval: 1);
            await UploadAsync(TestDocuments.Create(2, ["W7"]), IdentityReaction.Set);

            // Act
            await UploadAsync(TestDocuments.Create(2, ["W7"], created: Later, value: 0.7m), IdentityReaction.Set);

            // Assert
            double increments = await listener.CounterIncrement.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(increments >= 2, $"the counter grew by {increments}");
        }

        /// <summary>
        /// T026, S0: nothing written holds the credential's token
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_WriteNoToken()
        {
            // Arrange
            using FingerprintMismatchListener listener = new("manifest/test/M7-W8.json");
            await UploadAsync(TestDocuments.Create(2, ["W8"], parts: 1), IdentityReaction.Set);

            // Act
            await UploadAsync(TestDocuments.Create(2, ["W8"], created: Later, parts: 1, value: 0.7m), IdentityReaction.Set);

            // Assert
            Assert.NotEmpty(listener.Events);
            Assert.All(listener.Events.SelectMany(payload => payload.Values), value =>
                Assert.DoesNotContain(FakeTokenProvider.Token, value?.ToString() ?? string.Empty, StringComparison.Ordinal));
        }

        private async Task UploadAsync(byte[] document, IdentityReaction fingerprintMismatch, TestIdentification? identification = null)
        {
            identification ??= new TestIdentification();
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.CreateIdentification = () => identification;
            options.FingerprintMismatch = fingerprintMismatch;

            using Stream stream = TestDocuments.AsStream(document);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());
            ClientResult<UploadResult> _ = await client.UploadAsync(stream, options);
        }

        /// <summary>
        /// Listens to <see cref="AzureDataExplorerDiagnostics.EventSourceName"/>: the <c>FingerprintMismatch</c> events of
        /// one manifest, and optionally the <c>fingerprint-mismatch</c> counter's increments, added up until they reach two
    /// (the upload's events may fall into two intervals; other tests' only add)
        /// </summary>
        private sealed class FingerprintMismatchListener : EventListener
        {
            private readonly string _manifest;
            private readonly int? _counterInterval;
            private readonly TaskCompletionSource<double> _counterIncrement = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly ConcurrentQueue<IReadOnlyDictionary<string, object?>> _events = new();
            private EventSource? _source;
            private double _increments;

            public FingerprintMismatchListener(string manifest, int? counterInterval = null)
            {
                _manifest = manifest;
                _counterInterval = counterInterval;

                // the source may have been created before this listener's fields were set
                if (_source is not null)
                {
                    Enable(_source);
                }
            }

            public IReadOnlyCollection<IReadOnlyDictionary<string, object?>> Events => [.. _events];

            public Task<double> CounterIncrement => _counterIncrement.Task;

            protected override void OnEventSourceCreated(EventSource eventSource)
            {
                if (eventSource.Name != AzureDataExplorerDiagnostics.EventSourceName)
                {
                    return;
                }

                // called from the base constructor too, before the fields above are set
                if (_manifest is null)
                {
                    _source = eventSource;
                    return;
                }

                Enable(eventSource);
            }

            protected override void OnEventWritten(EventWrittenEventArgs arguments)
            {
                if (_manifest is null)
                {
                    return;
                }

                if (arguments.EventName == AzureDataExplorerDiagnostics.FingerprintMismatchEventName)
                {
                    Dictionary<string, object?> payload = arguments.PayloadNames!
                        .Zip(arguments.Payload!)
                        .ToDictionary(pair => pair.First, pair => pair.Second);

                    if (Equals(payload.GetValueOrDefault("manifest"), _manifest))
                    {
                        _events.Enqueue(payload);
                    }
                }
                else if (arguments.EventName == "EventCounters"
                    && arguments.Payload is [IDictionary<string, object> counter, ..]
                    && Equals(counter["Name"], AzureDataExplorerDiagnostics.FingerprintMismatchCounterName)
                    && (_increments += Convert.ToDouble(counter["Increment"], System.Globalization.CultureInfo.InvariantCulture)) >= 2)
                {
                    _counterIncrement.TrySetResult(_increments);
                }
            }

            private void Enable(EventSource eventSource) =>
                EnableEvents(eventSource, EventLevel.Warning, EventKeywords.All, _counterInterval is { } interval
                    ? new Dictionary<string, string?> { ["EventCounterIntervalSec"] = interval.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                    : null);
        }
    }
}
