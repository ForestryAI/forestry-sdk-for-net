using System.ClientModel;
using System.Globalization;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
            Assert.Equal(telemetries.OfType<Stem>().Select(Keys).Order(StringComparer.Ordinal), ReadKeys("stem/"));
            Assert.Equal(telemetries.OfType<Log>().Select(Keys).Order(StringComparer.Ordinal), ReadKeys("log/"));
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
            Assert.Equal(telemetries.OfType<Stem>().Select(Keys).Order(StringComparer.Ordinal), ReadKeys("stem/"));
            Assert.Equal(telemetries.OfType<Log>().Select(Keys).Order(StringComparer.Ordinal), ReadKeys("log/"));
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

        // StanForD spec 005, T004 - US2-3, FR-010: choosing an interpretation keeps the user's reading options, whichever is
        // set first. The document has a category nothing takes: it is only read when the option to ignore it is kept
        [Theory]
        [InlineData("reading option first")]
        [InlineData("interpretation first")]
        public async Task UseIdentification_ItShould_KeepTheReadingOptions(string order)
        {
            // Arrange
            string sample = await File.ReadAllTextAsync(Sample);
            string xml = sample.Replace("logVolumeCategory=\"m3sob\"", "logVolumeCategory=\"unknown\"", StringComparison.Ordinal);
            Assert.NotEqual(sample, xml);
            void Ignore(UploadOptions upload) => upload.CreateDeserializeOptions =
                () => new DeserializeXmlOptions().AddHarvesting(options => options.Unmatched = UnmatchedOccurrence.Ignore);
            void Choose(UploadOptions upload) => upload.UseIdentification(HarvestingIdentification.PapiNet);
            AzureDataExplorerClientOptions options = _storage.CreateOptions().AddHarvesting(harvesting =>
            {
                (Action<UploadOptions> first, Action<UploadOptions> second) = order == "reading option first"
                    ? ((Action<UploadOptions>)Ignore, (Action<UploadOptions>)Choose)
                    : (Choose, Ignore);
                first(harvesting);
                second(harvesting);
            });
            using MemoryStream document = new(System.Text.Encoding.UTF8.GetBytes(xml));

            // Act
            ClientResult<UploadResult> result = await CreateClient(options).UploadHarvestingAsync(document);

            // Assert
            Assert.Equal(108, result.Value.Blobs.Where(blob => blob.TelemetryType == typeof(Stem)).Sum(blob => blob.Count));
            Assert.Contains(_storage.Blobs.Keys, name => name.StartsWith("manifest/papinet/", StringComparison.Ordinal));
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
            IEnumerable<string> expected = (await ReadAsync(Sample)).Concat(await ReadAsync(otherSample)).OfType<Stem>().Select(Keys);
            Assert.Equal(expected.Order(StringComparer.Ordinal), ReadKeys("stem/"));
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
            BlobPartition first = definition.GetPartition(CreateStem("1001", 1))!;
            BlobPartition other = definition.GetPartition(CreateStem("1002", 2))!;
            BlobPartition again = definition.GetPartition(CreateStem("1001", 3))!;
            BlobPartition log = definition.GetPartition(CreateLog("1001"))!;

            // Assert
            Assert.Same(first, again);
            Assert.Same(first.Path, again.Path);
            Assert.Equal("stem/year=2026/month=12/day=02/contract=1001", first.Path);
            Assert.Equal("stem/year=2026/month=12/day=02/contract=1002", other.Path);
            Assert.Equal("log/year=2026/month=12/day=02/contract=1001", log.Path);
        }

        /// <summary>
        /// T036: the date is the document's in UTC, not where the machine works
        /// </summary>
        [Fact]
        public void GetPartition_WhenTheDateDiffersInUtc_ItShould_UseUtc()
        {
            // Arrange
            Stem stem = CreateStem("1001", 1);
            stem.HarvestingCreationTime = new DateTimeOffset(2026, 12, 3, 0, 30, 0, TimeSpan.FromHours(1));

            // Act
            BlobPartition partition = new HarvestingBlobDefinition().GetPartition(stem)!;

            // Assert
            Assert.Equal("stem/year=2026/month=12/day=02/contract=1001", partition.Path);
            Assert.Equal("7-20261202T233000Z-1", partition.GetBlobName(stem));
        }

        /// <summary>
        /// StanForD spec 003, T056 (FR-022, quickstart 9): a stem or log without a contract fails, naming it and saying
        /// why a contract is needed
        /// </summary>
        [Fact]
        public void GetPartition_WhenTheContractIsEmpty_ItShould_Fail()
        {
            // Arrange
            HarvestingBlobDefinition definition = new();

            // Act
            InvalidDataException stem = Assert.Throws<InvalidDataException>(() => definition.GetPartition(CreateStem(string.Empty, 619254)));
            InvalidDataException log = Assert.Throws<InvalidDataException>(() => definition.GetPartition(CreateLog(string.Empty)));

            // Assert
            Assert.All([stem.Message, log.Message], message =>
            {
                Assert.Contains("has no contract", message, StringComparison.Ordinal);
                Assert.Contains("partitions blobs by contract", message, StringComparison.Ordinal);
                Assert.Contains("the Forestry AI interpretation needs one", message, StringComparison.Ordinal);
            });
            Assert.Contains("619254", stem.Message, StringComparison.Ordinal);
            Assert.StartsWith("Stem", stem.Message, StringComparison.Ordinal);
            Assert.StartsWith("Log", log.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// StanForD spec 003, T056 (FR-023, quickstart 10): a contract holding anything but digits fails, naming the stem
        /// and the contract, so no path segment ever needs encoding
        /// </summary>
        [Theory]
        [InlineData("A/B")]
        [InlineData("03-687")]
        [InlineData("1001 ")]
        [InlineData("１００１")]
        public void GetPartition_WhenTheContractIsNotDigits_ItShould_Fail(string contract)
        {
            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => new HarvestingBlobDefinition().GetPartition(CreateStem(contract, 619254)));

            // Assert
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
            Assert.Contains($"has contract \"{contract}\"", exception.Message, StringComparison.Ordinal);
            Assert.Contains("needs a contract made of digits", exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// StanForD spec 003, T056 (FR-023): a contract of digits is the path's segment as written, leading zeros kept,
        /// and the uploaded <c>OperationalContractNumber</c> equals it, so the <c>Contract</c> column does too
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WhenTheContractIsDigits_ItShould_KeepItAsWritten()
        {
            // Arrange
            FakeBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());

            // Act
            using (FileStream document = File.OpenRead(Sample))
            {
                await client.UploadHarvestingAsync(document);
            }

            // Assert
            KeyValuePair<string, CommittedBlob>[] telemetries = [.. storage.Blobs.Where(blob => !blob.Key.StartsWith("manifest/", StringComparison.Ordinal))];
            Assert.All(telemetries, blob =>
            {
                string contract = Regex.Match(blob.Key, "/contract=([^/]+)/").Groups[1].Value;
                Assert.Matches("^[0-9]+$", contract);
                Assert.All(blob.Value.ReadLines(), line => Assert.Equal(contract, (string?)JsonNode.Parse(line)!["OperationalContractNumber"]));
            });
            Assert.StartsWith("0", Regex.Match(telemetries[0].Key, "/contract=([^/]+)/").Groups[1].Value, StringComparison.Ordinal);
        }

        /// <summary>
        /// T036: anything but a stem or a log is ignored
        /// </summary>
        [Fact]
        public void GetPartition_WhenItIsNeitherStemNorLog_ItShould_IgnoreIt()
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
            Stem stem = CreateStem("1001", 1);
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
            Stem stem = CreateStem("1001", 1);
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
        /// T037, US5-4, FR-023, A1: the bridge brings nothing but Forestry.ADX, the StanForD packages reading a message (ADX spec 005, constitution
        /// 1.3.0) and what those bring
        /// </summary>
        [Fact]
        public void Bridge_ItShould_ReferenceOnlyWhatItBridges()
        {
            // Arrange
            string[] allowed =
            [
                "Forestry.ADX", "Forestry.StanForD.Harvesting", "Forestry.StanForD.Forwarding", "Forestry.StanForD",
                "Forestry.Serialization", "Forestry.Serialization.JsonLines", "Forestry.Serialization.Xml", "System.ClientModel"
            ];

            // Act
            IEnumerable<string> references = typeof(HarvestingUpload).Assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

            // Assert: the rest is .NET itself
            string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            Assert.All(references.Except(allowed), name => Assert.True(File.Exists(Path.Combine(runtime, $"{name}.dll")), name));
        }

        private static readonly DateTimeOffset Created = new(2026, 12, 2, 10, 15, 0, TimeSpan.Zero);

        private static Log CreateLog(string contract) =>
            new() { Id = "M_1_1", OperationalContractNumber = contract, StemKey = 1, LogKey = 1, MachineUserID = "7", HarvestingCreationTime = Created };

        private static Stem CreateStem(string contract, int key) =>
            new() { Id = $"M_{key}", OperationalContractNumber = contract, StemKey = key, MachineUserID = "7", HarvestingCreationTime = Created };

        /// <summary>
        /// Deserializes a document without the client
        /// </summary>
        private static async Task<List<Telemetry>> ReadAsync(string path)
        {
            List<Telemetry> telemetries = [];
            using Stream document = File.OpenRead(path);

            DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting();

            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, options))
            {
                telemetries.Add(telemetry);
            }

            return telemetries;
        }

        /// <summary>
        /// A stem's or log's machine, contract and keys, as one text to compare
        /// </summary>
        private static string Keys(Telemetry metric) => metric switch
        {
            Stem stem => $"{stem.MachineKey} {stem.MachineUserID} {stem.OperationalContractNumber} {stem.StemKey} ",
            Log log => $"{log.MachineKey} {log.MachineUserID} {log.OperationalContractNumber} {log.StemKey} {log.LogKey}",
            _ => throw new ArgumentOutOfRangeException(nameof(metric))
        };

        /// <summary>
        /// The same of the telemetries in the blobs of a folder, in order
        /// </summary>
        private IEnumerable<string> ReadKeys(string folder) =>
            _storage.Blobs.Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).SelectMany(blob => blob.Value.ReadLines()).Select(line =>
            {
                JsonObject json = JsonNode.Parse(line)!.AsObject();
                return $"{json["MachineKey"]} {json["MachineUserID"]} {json["OperationalContractNumber"]} {json["StemKey"]} {json["LogKey"]}";
            }).Order(StringComparer.Ordinal);

        /// <summary>
        /// Every blob's name and lines, in name order; a manifest, plain JSON, as its text
        /// </summary>
        private static IEnumerable<string> Contents(FakeBlobStorage storage) =>
            storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).SelectMany(blob => blob.Key.StartsWith("manifest/", StringComparison.Ordinal)
                ? [blob.Key, System.Text.Encoding.UTF8.GetString(blob.Value.Content)]
                : blob.Value.ReadLines().Prepend(blob.Key));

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
