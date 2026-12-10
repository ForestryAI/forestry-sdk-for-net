using System.ClientModel;
using System.Globalization;
using System.IO.Pipelines;
using System.Text.Json;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// Uploading Harvesting documents in one call (ADX spec 001, User Story 5), with the repository's masked samples
    /// </summary>
    public class HarvestingUploadTests
    {
        private readonly FakeBlobStorage _storage = new();

        /// <summary>
        /// A sample with 108 stems and 255 logs, small enough for every test
        /// </summary>
        private static string Sample { get; } = MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal));

        public static TheoryData<string> Samples => [.. MaskedSamples.Harvesting.Select(path => Path.GetFileName(path))];

        private AzureDataExplorerClient CreateClient(AzureDataExplorerClientOptions? options = null) =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), options ?? _storage.CreateOptions());

        /// <summary>
        /// T033, US5-1: with nothing set, stems and logs get a blob each, placed by date and contract, and named by
        /// machine, document and first stem
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_ItShould_PlaceAndNameTheBlobs()
        {
            // Arrange
            List<Telemetry> telemetries = await ReadAsync(Sample);
            Stem[] stems = [.. telemetries.OfType<Stem>()];
            Log[] logs = [.. telemetries.OfType<Log>()];
            using Stream document = File.OpenRead(Sample);

            // Act
            ClientResult<UploadResult> result = await CreateClient().UploadHarvestingAsync(document);

            // Assert
            DateTimeOffset created = stems[0].HarvestingCreationTime.ToUniversalTime();
            string folder = created.ToString("'year='yyyy'/month='MM'/day='dd", CultureInfo.InvariantCulture) + $"/contract={stems[0].OperationalContractNumber}";
            string prefix = $"{stems[0].MachineUserID}-{created.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}";
            UploadedBlob stemBlob = Assert.Single(result.Value.Blobs, blob => blob.TelemetryType == typeof(Stem));
            UploadedBlob logBlob = Assert.Single(result.Value.Blobs, blob => blob.TelemetryType == typeof(Log));
            Assert.Equal($"stem/{folder}/{prefix}-{stems[0].StemKey}.jsonl.gz", stemBlob.Name);
            Assert.Equal($"log/{folder}/{prefix}-{logs[0].StemKey}.jsonl.gz", logBlob.Name);
            Assert.Equal((stems[0].StemKey, stems[^1].StemKey), (stemBlob.First, stemBlob.Last));
            Assert.Equal((logs[0].StemKey, logs[^1].StemKey), (logBlob.First, logBlob.Last));
            Assert.All(result.Value.Blobs, blob => Assert.Equal(UploadResponseType.Committed, blob.ResponseType));
        }

        /// <summary>
        /// T033, SC-002: every stem and log of every sample is in a blob once, as when the document is deserialized
        /// without the client
        /// </summary>
        [Theory]
        [MemberData(nameof(Samples))]
        public async Task UploadHarvestingAsync_ItShould_UploadEveryStemAndLogOnce(string sample)
        {
            // Arrange
            string path = MaskedSamples.Harvesting.Single(path => Path.GetFileName(path) == sample);
            List<Telemetry> telemetries = await ReadAsync(path);
            using Stream document = File.OpenRead(path);

            // Act
            await CreateClient().UploadHarvestingAsync(document);

            // Assert
            Assert.Equal(telemetries.OfType<Stem>().Select(stem => stem.Id).Order(StringComparer.Ordinal), ReadIds("stem/"));
            Assert.Equal(telemetries.OfType<Log>().Select(log => log.Id).Order(StringComparer.Ordinal), ReadIds("log/"));
        }

        /// <summary>
        /// T034, US5-2: a PipeReader gives the same blobs as a Stream
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_FromAPipeReader_ItShould_UploadTheSameBlobs()
        {
            // Arrange
            FakeBlobStorage fromStream = new();
            using Stream first = File.OpenRead(Sample);
            await CreateClient(fromStream.CreateOptions()).UploadHarvestingAsync(first);
            using Stream second = File.OpenRead(Sample);

            // Act
            await CreateClient().UploadHarvestingAsync(PipeReader.Create(second));

            // Assert
            Assert.Equal(Contents(fromStream), Contents(_storage));
        }

        /// <summary>
        /// T035, US5-3: AddHarvesting changes one setting and keeps the rest of the preset
        /// </summary>
        [Fact]
        public async Task AddHarvesting_WhenTheTargetSizeIsAdjusted_ItShould_KeepTheRestOfThePreset()
        {
            // Arrange
            AzureDataExplorerClientOptions options = _storage.CreateOptions().AddHarvesting(harvesting =>
            {
                harvesting.BlockSize = 16 * 1024;
                harvesting.TargetSize = 64 * 1024;
            });
            using Stream document = File.OpenRead(Sample);

            // Act
            ClientResult<UploadResult> result = await CreateClient(options).UploadHarvestingAsync(document);

            // Assert
            List<Telemetry> telemetries = await ReadAsync(Sample);
            Assert.True(result.Value.Blobs.Count(blob => blob.TelemetryType == typeof(Log)) > 1);
            Assert.Equal(telemetries.OfType<Stem>().Select(stem => stem.Id).Order(StringComparer.Ordinal), ReadIds("stem/"));
            Assert.Equal(telemetries.OfType<Log>().Select(log => log.Id).Order(StringComparer.Ordinal), ReadIds("log/"));
        }

        /// <summary>
        /// T035: adjusting twice adjusts the same upload options
        /// </summary>
        [Fact]
        public void AddHarvesting_WhenCalledTwice_ItShould_AdjustTheSameOptions()
        {
            // Arrange
            AzureDataExplorerClientOptions options = new();

            // Act
            options.AddHarvesting(harvesting => harvesting.BlockSize = 1024).AddHarvesting(harvesting => harvesting.TargetSize = 2048);

            // Assert
            UploadOptions harvesting = Assert.Single(options.Uploads).Value;
            Assert.Same(harvesting, options.Uploads[HarvestingUpload.Name]);
            Assert.Equal((1024, 2048), (harvesting.BlockSize, harvesting.TargetSize));
        }

        /// <summary>
        /// R7: a Harvesting upload starting in the middle of another works, though Harvesting's deserialize options read
        /// one document at a time
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WhenUploadsOverlap_ItShould_UploadBothDocuments()
        {
            // Arrange
            string otherSample = MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-01-23-0537.hpr.xml", StringComparison.Ordinal));
            using Stream document = File.OpenRead(Sample);
            using Stream other = File.OpenRead(otherSample);
            AzureDataExplorerClient client = null!;
            Task<ClientResult<UploadResult>>? overlapping = null;
            bool isStarted = false;
            AzureDataExplorerClientOptions options = _storage.CreateOptions().AddHarvesting(harvesting =>
            {
                Func<DeserializeOptions> create = harvesting.CreateDeserializeOptions;
                harvesting.CreateDeserializeOptions = () =>
                {
                    DeserializeOptions deserialize = create();
                    deserialize.AsyncObservers.Add(() => new CallbackObserver(_ =>
                    {
                        if (!isStarted)
                        {
                            isStarted = true;
                            overlapping = client.UploadHarvestingAsync(other);
                        }
                    }));
                    return deserialize;
                };
            });
            client = CreateClient(options);

            // Act
            await client.UploadHarvestingAsync(document);
            await overlapping!;

            // Assert
            IEnumerable<string> expected = (await ReadAsync(Sample)).Concat(await ReadAsync(otherSample)).OfType<Stem>().Select(stem => stem.Id);
            Assert.Equal(expected.Order(StringComparer.Ordinal), ReadIds("stem/"));
        }

        /// <summary>
        /// T036, R9: the telemetries of one contract share a partition, whose path is built once; another contract, and
        /// logs, have their own
        /// </summary>
        [Fact]
        public void GetPartition_ItShould_ReuseThePartitionOfAContract()
        {
            // Arrange
            HarvestingBlobDefinition definition = new();

            // Act
            BlobPartition first = definition.GetPartition(CreateStem("A", 1))!;
            BlobPartition other = definition.GetPartition(CreateStem("B", 2))!;
            BlobPartition again = definition.GetPartition(CreateStem("A", 3))!;
            BlobPartition log = definition.GetPartition(new Log { Id = "M_1_1", OperationalContractNumber = "A", MachineUserID = "7", HarvestingCreationTime = Created })!;

            // Assert
            Assert.Same(first, again);
            Assert.Same(first.Path, again.Path);
            Assert.Equal("stem/year=2026/month=12/day=02/contract=A", first.Path);
            Assert.Equal("stem/year=2026/month=12/day=02/contract=B", other.Path);
            Assert.Equal("log/year=2026/month=12/day=02/contract=A", log.Path);
        }

        /// <summary>
        /// T036: the date is the document's in UTC, not where the machine works
        /// </summary>
        [Fact]
        public void GetPartition_WhenTheDateDiffersInUtc_ItShould_UseUtc()
        {
            // Arrange
            Stem stem = CreateStem("A", 1);
            stem.HarvestingCreationTime = new DateTimeOffset(2026, 12, 3, 0, 30, 0, TimeSpan.FromHours(1));

            // Act
            BlobPartition partition = new HarvestingBlobDefinition().GetPartition(stem)!;

            // Assert
            Assert.Equal("stem/year=2026/month=12/day=02/contract=A", partition.Path);
            Assert.Equal("7-20261202T233000Z-1", partition.GetBlobName(stem));
        }

        /// <summary>
        /// T036: anything but a stem or a log is left out
        /// </summary>
        [Fact]
        public void GetPartition_WhenItIsNeitherStemNorLog_ItShould_LeaveItOut()
        {
            // Act
            BlobPartition? partition = new HarvestingBlobDefinition().GetPartition(new Machine());

            // Assert
            Assert.Null(partition);
        }

        /// <summary>
        /// T036, R9: a person names the machine, so its name can hold characters a blob name cannot. Letters lose their
        /// marks and other characters become '-', in the blob's name only; the telemetries keep the machine's name
        /// </summary>
        [Theory]
        [InlineData("Skördare 7/B", "Skordare-7-B")]
        [InlineData("Västerås_2", "Vasteras-2")]
        [InlineData("ÅÄÖ", "AAO")]
        [InlineData("Sko\u0308rdare", "Skordare")]
        [InlineData("Sørbø Æ1", "Sorbo-AE1")]
        [InlineData("Ponsse №9", "Ponsse--9")]
        public void GetBlobName_WhenTheMachineNameHasOtherCharacters_ItShould_ReplaceThem(string machine, string expected)
        {
            // Arrange
            Stem stem = CreateStem("A", 1);
            stem.MachineUserID = machine;

            // Act
            string name = new HarvestingBlobDefinition().GetPartition(stem)!.GetBlobName(stem);

            // Assert
            Assert.Equal($"{expected}-20261202T101500Z-1", name);
            Assert.Equal(machine, stem.MachineUserID);
        }

        /// <summary>
        /// T036, R9: every marked letter has its plain one
        /// </summary>
        [Fact]
        public void GetBlobName_ItShould_KeepTheLetterOfEveryMarkedOne()
        {
            // Arrange
            Stem stem = CreateStem("A", 1);
            stem.MachineUserID = "ÁÀÂÃÓÒÔÕØÉÈÊËÜÚÙÛÍÌÎÏÇÑÝáàâãóòôõøéèêëüúùûíìîïçñýÿ";

            // Act
            string name = new HarvestingBlobDefinition().GetPartition(stem)!.GetBlobName(stem);

            // Assert
            Assert.Equal("AAAAOOOOOEEEEUUUUIIIICNYaaaaoooooeeeeuuuuiiiicnyy-20261202T101500Z-1", name);
        }

        /// <summary>
        /// A client can be mocked: the call reaches it with the preset
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WhenTheClientIsMocked_ItShould_CallItWithThePreset()
        {
            // Arrange
            MockClient client = new();

            // Act
            await client.UploadHarvestingAsync(Stream.Null);

            // Assert
            Assert.IsType<HarvestingBlobDefinition>(client.Used?.CreateBlobDefinition());
        }

        /// <summary>
        /// T037, US5-4, FR-023, A1: the bridge brings nothing but Forestry.ADX, Forestry.StanForD.Harvesting and what those bring
        /// </summary>
        [Fact]
        public void Bridge_ItShould_ReferenceOnlyWhatItBridges()
        {
            // Arrange
            string[] allowed =
            [
                "Forestry.ADX", "Forestry.StanForD.Harvesting", "Forestry.StanForD",
                "Forestry.Serialization", "Forestry.Serialization.JsonLines", "Forestry.Serialization.Xml", "System.ClientModel"
            ];

            // Act
            IEnumerable<string> references = typeof(HarvestingUpload).Assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

            // Assert: the rest is .NET itself
            string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            Assert.All(references.Except(allowed), name => Assert.True(File.Exists(Path.Combine(runtime, $"{name}.dll")), name));
        }

        private static readonly DateTimeOffset Created = new(2026, 12, 2, 10, 15, 0, TimeSpan.Zero);

        private static Stem CreateStem(string contract, int key) =>
            new() { Id = $"M_{key}", OperationalContractNumber = contract, StemKey = key, MachineUserID = "7", HarvestingCreationTime = Created };

        /// <summary>
        /// Deserializes a document without the client
        /// </summary>
        private static async Task<List<Telemetry>> ReadAsync(string path)
        {
            List<Telemetry> telemetries = [];
            using Stream document = File.OpenRead(path);

            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, new DeserializeXmlOptions().AddHarvesting()))
            {
                telemetries.Add(telemetry);
            }

            return telemetries;
        }

        /// <summary>
        /// The ids of the telemetries in the blobs of a folder, in order
        /// </summary>
        private IEnumerable<string> ReadIds(string folder) =>
            _storage.Blobs.Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).SelectMany(blob => blob.Value.ReadLines()).Select(line =>
            {
                using JsonDocument json = JsonDocument.Parse(line);
                return json.RootElement.GetProperty(nameof(Stem.Id)).GetString()!;
            }).Order(StringComparer.Ordinal);

        /// <summary>
        /// Every blob's name and lines, in name order
        /// </summary>
        private static IEnumerable<string> Contents(FakeBlobStorage storage) =>
            storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).SelectMany(blob => blob.Value.ReadLines().Prepend(blob.Key));

        private sealed class MockClient : AzureDataExplorerClient
        {
            public UploadOptions? Used { get; private set; }

            public override Task<ClientResult<UploadResult>> UploadAsync(Stream document, UploadOptions options, CancellationToken cancellationToken = default)
            {
                Used = options;
                return Task.FromResult<ClientResult<UploadResult>>(null!);
            }
        }
    }
}
