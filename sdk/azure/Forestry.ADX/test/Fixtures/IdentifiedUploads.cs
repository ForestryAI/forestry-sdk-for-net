using System.ClientModel;
using System.Text.Json;
using Forestry.Serialization;
using Microsoft.Extensions.Time.Testing;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Uploads of <see cref="TestDocuments"/> with <see cref="TestIdentification"/>, against Blob Storage in memory on a
    /// test clock (ADX spec 003, User Stories 3 and 4)
    /// </summary>
    public sealed class IdentifiedUploads
    {
        /// <summary>
        /// The manifest of contract A's readings
        /// </summary>
        public const string ManifestA = "manifest/test/M7-A.json";

        public IdentifiedUploads()
        {
            Storage = new FakeBlobStorage(Time);
        }

        public FakeTimeProvider Time { get; } = new();

        public FakeBlobStorage Storage { get; }

        public AzureDataExplorerClient CreateClient()
        {
            AzureDataExplorerClientOptions options = Storage.CreateOptions();

            if (Random is not null)
            {
                options.Random = Random;
            }

            return new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
        }

        /// <summary>
        /// The random source of the clients' lease retries (ADX spec 004, R3); the fake storage's seeded one when null
        /// </summary>
        public Random? Random { get; set; }

        /// <summary>
        /// One client for uploads that share it, as one process does (ADX spec 004, US1); <see cref="StartAsync"/>
        /// without a client gives each upload a client of its own, as separate processes
        /// </summary>
        public AzureDataExplorerClient SharedClient => _sharedClient ??= CreateClient();

        private AzureDataExplorerClient? _sharedClient;

        /// <summary>
        /// The uploads of <see cref="SharedClient"/> waiting in the line for <paramref name="manifest"/>
        /// </summary>
        public int Waiting(string manifest = ManifestA) => SharedClient.Queue.Waiting(manifest);

        /// <summary>
        /// Waits until <paramref name="count"/> uploads of <see cref="SharedClient"/> wait for <paramref name="manifest"/>
        /// </summary>
        public void WaitUntilWaiting(int count, string manifest = ManifestA)
        {
            if (!SpinWait.SpinUntil(() => Waiting(manifest) == count, TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException($"{Waiting(manifest)} uploads wait for '{manifest}', not {count}.");
            }
        }

        /// <summary>
        /// Upload options with <see cref="TestIdentification"/>, and a caller's observer if given
        /// </summary>
        public static UploadOptions CreateOptions(Action<Telemetry>? observe = null)
        {
            UploadOptions options = TestDocuments.CreateUploadOptions(observe is null ? null : () =>
            {
                DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.AsyncObservers.Add(() => new CallbackObserver(observe));
                return deserialize;
            });
            options.CreateIdentification = () => new TestIdentification();
            return options;
        }

        /// <summary>
        /// Starts an upload on the thread pool, so an observer that blocks never blocks the test
        /// </summary>
        /// <param name="client">The client to upload with; a new one, as another process, when not given</param>
        public Task<UploadResult> StartAsync(
            byte[] document, UploadOptions options, CancellationToken cancellationToken = default, AzureDataExplorerClient? client = null) =>
            Task.Run(async () =>
            {
                using Stream stream = TestDocuments.AsStream(document);
                ClientResult<UploadResult> result = await (client ?? CreateClient()).UploadAsync(stream, options, cancellationToken);
                return result.Value;
            }, CancellationToken.None);

        /// <summary>
        /// Moves the clock on by <paramref name="step"/> until the uploads end, giving them a moment between steps
        /// </summary>
        public async Task RunAsync(TimeSpan step, params Task[] uploads)
        {
            Task all = Task.WhenAll(uploads);

            for (int steps = 0; !all.IsCompleted && steps < 10_000; steps++)
            {
                Time.Advance(step);
                await Task.WhenAny(all, Task.Delay(5));
            }

            await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10)));
        }

        /// <summary>
        /// Uploads a document to its end, the clock moving on in steps of 250 ms
        /// </summary>
        public async Task<UploadResult> UploadAsync(byte[] document, UploadOptions? options = null)
        {
            Task<UploadResult> upload = StartAsync(document, options ?? CreateOptions());
            await RunAsync(TimeSpan.FromMilliseconds(250), upload);
            return await upload;
        }

        /// <summary>
        /// The keys a manifest lists, as stored
        /// </summary>
        public List<string> ListedKeys(string manifest = ManifestA)
        {
            using JsonDocument json = Storage.ReadJson(manifest)!;
            return [.. json.RootElement.GetProperty("keys").EnumerateObject().Select(key => key.Name)];
        }

        /// <summary>
        /// The sequences of the telemetries stored under a folder, by every upload, in order
        /// </summary>
        public List<long> StoredSequences(string folder) =>
        [
            .. Storage.Blobs
                .Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal))
                .SelectMany(blob => blob.Value.ReadLines())
                .Select(line =>
                {
                    using JsonDocument json = JsonDocument.Parse(line);
                    return json.RootElement.GetProperty(nameof(TestReading.Sequence)).GetInt64();
                })
                .Order()
        ];

        public int LeaseCalls(string action, string manifest = ManifestA) =>
            Storage.Calls.Count(call => call.Blob == manifest && call.Call == BlobCall.Lease && call.Headers["x-ms-lease-action"] == action);
    }
}
