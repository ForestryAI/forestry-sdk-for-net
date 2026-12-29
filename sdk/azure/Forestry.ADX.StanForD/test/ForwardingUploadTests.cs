using System.ClientModel;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json.Nodes;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Forwarding;
using Forestry.StanForD.Harvesting;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// ADX spec 005, User Story 1: a Forwarding document is uploaded in one call, its partial loads and object ends placed
    /// by date and contract as stems and logs are (tasks.md T004, FR-001 to FR-004, FR-008)
    /// </summary>
    public class ForwardingUploadTests
    {
        private const string PartialLoads = "partial-load/";
        private const string ObjectEnds = "object-end/";

        private readonly FakeBlobStorage _storage = new();

        /// <summary>
        /// One partial load (load key 253) and the end of its object
        /// </summary>
        private static string Ended { get; } = Sample("2026-01-28-1001.fpr.xml");

        /// <summary>
        /// Four partial loads, whose load keys have 18 digits
        /// </summary>
        private static string LongKeys { get; } = Sample("2026-02-20-1331.fpr.xml");

        /// <summary>
        /// No loads, and an object that has not ended
        /// </summary>
        private static string Empty { get; } = Sample("2026-01-15-0740.fpr.xml");

        public static TheoryData<string> Samples => [.. MaskedSamples.Forwarding.Select(path => Path.GetFileName(path))];

        // US1-1, US1-2, FR-002, FR-003: created 2026-01-28 10:01:30+01:00, so 09:01:30 in UTC
        [Fact]
        public async Task UploadForwardingAsync_ItShould_PlaceAndNameTheBlobs()
        {
            // Arrange
            List<Telemetry> telemetries = Read(Ended);
            PartialLoad partialLoad = Assert.Single(telemetries.OfType<PartialLoad>());
            ObjectEnd end = Assert.Single(telemetries.OfType<ObjectEnd>());

            // Act
            UploadResult result = await UploadAsync(File.ReadAllText(Ended));

            // Assert
            const string Folder = "year=2026/month=01/day=28/contract=03686401";
            string document = $"{partialLoad.MachineUserID}-20260128T090130Z";
            Assert.Equal(
                [$"object-end/{Folder}/{document}-{end.ObjectKey}.jsonl.gz", $"partial-load/{Folder}/{document}-253.jsonl.gz"],
                result.Blobs.Select(blob => blob.Name).Order(StringComparer.Ordinal));
            Assert.All(result.Blobs, blob => Assert.Equal(UploadResponseType.Committed, blob.ResponseType));
        }

        // FR-002: nothing is lost or stored twice, compared with reading the document without the client
        [Theory]
        [MemberData(nameof(Samples))]
        public async Task UploadForwardingAsync_ItShould_UploadEveryPartialLoadAndObjectEndOnce(string sample)
        {
            // Arrange
            List<Telemetry> telemetries = Read(Sample(sample));

            // Act
            await UploadAsync(File.ReadAllText(Sample(sample)));

            // Assert
            Assert.Equal(
                telemetries.OfType<PartialLoad>().Select(load => (load.LoadKey, load.PartialLoadKey)).Order(),
                Lines(PartialLoads).Select(line => ((long)line["LoadKey"]!, (int)line["PartialLoadKey"]!)).Order());
            Assert.Equal(
                telemetries.OfType<ObjectEnd>().Select(end => end.ObjectKey),
                Lines(ObjectEnds).Select(line => (int)line["ObjectKey"]!));
        }

        // FR-001: a PipeReader gives the same blobs as a Stream
        [Fact]
        public async Task UploadForwardingAsync_FromAPipeReader_ItShould_UploadTheSameBlobs()
        {
            // Arrange
            FakeBlobStorage fromStream = new();
            using Stream first = File.OpenRead(LongKeys);
            await CreateClient(fromStream.CreateOptions()).UploadForwardingAsync(first);
            using Stream second = File.OpenRead(LongKeys);

            // Act
            await CreateClient().UploadForwardingAsync(PipeReader.Create(second));

            // Assert
            Assert.Equal(Contents(fromStream), Contents(_storage));
        }

        // FR-002: the date is the document's in UTC, not where the machine works, for both telemetries
        [Fact]
        public void GetPartition_WhenTheDateDiffersInUtc_ItShould_UseUtc()
        {
            // Arrange
            DateTimeOffset created = new(2026, 12, 3, 0, 30, 0, TimeSpan.FromHours(1));
            PartialLoad partialLoad = CreatePartialLoad("1001");
            ObjectEnd end = CreateObjectEnd("1001");
            partialLoad.ForwardingCreationTime = created;
            end.ForwardingCreationTime = created;
            ForwardingBlobDefinition definition = new();

            // Act
            BlobPartition load = definition.GetPartition(partialLoad)!;
            BlobPartition ended = definition.GetPartition(end)!;

            // Assert
            Assert.Equal("partial-load/year=2026/month=12/day=02/contract=1001", load.Path);
            Assert.Equal("object-end/year=2026/month=12/day=02/contract=1001", ended.Path);
            Assert.Equal("F7-20261202T233000Z-12", load.GetBlobName(partialLoad));
            Assert.Equal("F7-20261202T233000Z-3", ended.GetBlobName(end));
        }

        // FR-003: a machine's name is cleaned as Harvesting's is (R2)
        [Fact]
        public void GetBlobName_WhenTheMachineNameHasOtherCharacters_ItShould_ReplaceThem()
        {
            // Arrange
            PartialLoad partialLoad = CreatePartialLoad("1001");
            partialLoad.MachineUserID = "Skotare Å/7";

            // Act
            string name = new ForwardingBlobDefinition().GetPartition(partialLoad)!.GetBlobName(partialLoad);

            // Assert
            Assert.Equal("Skotare-A-7-20261202T101500Z-12", name);
        }

        // US1-3, FR-004: the message names the partial load or object end, so it can be found in the document
        [Theory]
        [InlineData("", "has no contract")]
        [InlineData("03-687", "has contract \"03-687\"")]
        public void GetPartition_WhenTheContractIsNotDigits_ItShould_FailNamingTheTelemetry(string contract, string problem)
        {
            // Arrange
            ForwardingBlobDefinition definition = new();

            // Act
            InvalidDataException load = Assert.Throws<InvalidDataException>(() => definition.GetPartition(CreatePartialLoad(contract)));
            InvalidDataException end = Assert.Throws<InvalidDataException>(() => definition.GetPartition(CreateObjectEnd(contract)));

            // Assert
            Assert.StartsWith($"Partial load 2 of load 12 {problem}", load.Message, StringComparison.Ordinal);
            Assert.StartsWith($"The end of object 3 {problem}", end.Message, StringComparison.Ordinal);
        }

        // US1-3, FR-004: nothing of the document is stored
        [Fact]
        public async Task UploadForwardingAsync_WhenTheContractIsNotDigits_ItShould_StoreNothing()
        {
            // Arrange
            string xml = Replace(File.ReadAllText(LongKeys), ">03700739</ContractNumber>", ">A-1</ContractNumber>");

            // Act
            await Assert.ThrowsAsync<InvalidDataException>(() => UploadAsync(xml));

            // Assert
            Assert.DoesNotContain(_storage.Blobs.Keys, name => !name.StartsWith("manifest/", StringComparison.Ordinal));
        }

        // Only partial loads and object ends are stored
        [Fact]
        public void GetPartition_WhenItIsNeitherPartialLoadNorObjectEnd_ItShould_IgnoreIt()
        {
            // Act
            BlobPartition? partition = new ForwardingBlobDefinition().GetPartition(new Machine());

            // Assert
            Assert.Null(partition);
        }

        // US1-4: one client uploads both messages, each adjusted on its own
        [Fact]
        public async Task Client_ItShould_UploadHarvestingAndForwardingEachWithItsPreset()
        {
            // Arrange
            AzureDataExplorerClientOptions options = _storage.CreateOptions()
                .AddHarvesting(harvesting => harvesting.TargetSize = 64 * 1024 * 1024)
                .AddForwarding(forwarding => forwarding.TargetSize = 32 * 1024 * 1024);
            AzureDataExplorerClient client = CreateClient(options);
            using Stream harvesting = File.OpenRead(MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal)));
            using Stream forwarding = File.OpenRead(Ended);

            // Act
            ClientResult<UploadResult> stems = await client.UploadHarvestingAsync(harvesting);
            ClientResult<UploadResult> loads = await client.UploadForwardingAsync(forwarding);

            // Assert
            Assert.Equal([typeof(Log), typeof(Stem)], stems.Value.Blobs.Select(blob => blob.TelemetryType).OrderBy(type => type.Name));
            Assert.Equal([typeof(ObjectEnd), typeof(PartialLoad)], loads.Value.Blobs.Select(blob => blob.TelemetryType).OrderBy(type => type.Name));
            Assert.Equal(64 * 1024 * 1024, options.Uploads[HarvestingUpload.Name].TargetSize);
            Assert.Equal(32 * 1024 * 1024, options.Uploads[ForwardingUpload.Name].TargetSize);
        }

        // US1-5, FR-008: the document gives a volume under bark and no mass; an amount given as 0 stays 0
        [Theory]
        [InlineData("0.1")]
        [InlineData("0")]
        public async Task UploadForwardingAsync_ItShould_TellAMissingAmountFrom0(string volume)
        {
            // Arrange
            string xml = Replace(File.ReadAllText(Ended), ">0.1</LoadVolume>", $">{volume}</LoadVolume>");

            // Act
            await UploadAsync(xml);

            // Assert
            JsonObject line = Assert.Single(Lines(PartialLoads));
            Assert.Equal(decimal.Parse(volume, System.Globalization.CultureInfo.InvariantCulture), (decimal)line["VolumeUnderBark"]!);
            Assert.True(line.ContainsKey("GreenMassUnloading"));
            Assert.Null(line["GreenMassUnloading"]);
        }

        // Edge case: a double keeps 15-17 digits, so the text of the line is what is checked
        [Fact]
        public async Task UploadForwardingAsync_WhenTheLoadKeyHas18Digits_ItShould_KeepEveryDigit()
        {
            // Arrange
            string xml = File.ReadAllText(LongKeys);

            // Act
            await UploadAsync(xml);

            // Assert
            KeyValuePair<string, CommittedBlob> blob = Assert.Single(_storage.Blobs, blob => blob.Key.StartsWith(PartialLoads, StringComparison.Ordinal));
            Assert.EndsWith("-202602201331501054.jsonl.gz", blob.Key, StringComparison.Ordinal);
            Assert.Contains("\"LoadKey\":202602201331501054,", blob.Value.ReadLines()[0], StringComparison.Ordinal);
        }

        // Edge case: a document sent before the first load
        [Fact]
        public async Task UploadForwardingAsync_WhenThereIsNothingToStore_ItShould_SucceedWithoutBlobs()
        {
            // Arrange
            string xml = File.ReadAllText(Empty);

            // Act
            UploadResult result = await UploadAsync(xml);

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Empty(_storage.Blobs);
        }

        // StanForD spec 005, T004 - US2-3, FR-010: choosing an interpretation keeps the user's reading options, whichever is
        // set first. The document has a category nothing takes: it is only read when the option to ignore it is kept
        [Theory]
        [InlineData("reading option first")]
        [InlineData("interpretation first")]
        public async Task UseIdentification_ItShould_KeepTheReadingOptions(string order)
        {
            // Arrange
            string xml = Replace(File.ReadAllText(Ended), "loadVolumeCategory=\"Volume, m3sub\"", "loadVolumeCategory=\"unknown\"");
            void Ignore(UploadOptions upload) => upload.CreateDeserializeOptions =
                () => new DeserializeXmlOptions().AddForwarding(options => options.Unmatched = UnmatchedOccurrence.Ignore);
            void Choose(UploadOptions upload) => upload.UseIdentification(ForwardingIdentification.StanForD);
            AzureDataExplorerClientOptions options = _storage.CreateOptions().AddForwarding(forwarding =>
            {
                (Action<UploadOptions> first, Action<UploadOptions> second) = order == "reading option first"
                    ? ((Action<UploadOptions>)Ignore, (Action<UploadOptions>)Choose)
                    : (Choose, Ignore);
                first(forwarding);
                second(forwarding);
            });
            using MemoryStream document = new(System.Text.Encoding.UTF8.GetBytes(xml));

            // Act
            ClientResult<UploadResult> result = await CreateClient(options).UploadForwardingAsync(document);

            // Assert
            Assert.Equal(2, result.Value.Blobs.Count);
            Assert.Contains(_storage.Blobs.Keys, name => name.StartsWith("manifest/stanford-forwarding/", StringComparison.Ordinal));
        }

        // FR-001: AddForwarding changes one setting and keeps the rest; called twice, it adjusts the same options
        [Fact]
        public void AddForwarding_WhenCalledTwice_ItShould_AdjustTheSameOptions()
        {
            // Arrange
            AzureDataExplorerClientOptions options = new();
            UploadOptions preset = ForwardingUpload.CreateOptions();

            // Act
            options.AddForwarding(forwarding => forwarding.BlockSize = 1024).AddForwarding(forwarding => forwarding.MaxManifestSize = 2048);

            // Assert
            UploadOptions forwarding = Assert.Single(options.Uploads).Value;
            Assert.Same(forwarding, options.Uploads[ForwardingUpload.Name]);
            Assert.Equal((1024, 2048), (forwarding.BlockSize, forwarding.MaxManifestSize));
            Assert.Equal(preset.TargetSize, forwarding.TargetSize);
            Assert.IsType<ForwardingBlobDefinition>(forwarding.CreateBlobDefinition());
        }

        private static string Sample(string name) => MaskedSamples.Forwarding.Single(path => Path.GetFileName(path) == name);

        /// <summary>
        /// Replaces text that must be there, so a changed sample fails the test rather than passing it
        /// </summary>
        private static string Replace(string xml, string text, string replacement)
        {
            Assert.Contains(text, xml, StringComparison.Ordinal);
            return xml.Replace(text, replacement, StringComparison.Ordinal);
        }

        private static PartialLoad CreatePartialLoad(string contract) => new()
        {
            Id = "M_12_2", LoadKey = 12, PartialLoadKey = 2, OperationalContractNumber = contract, MachineUserID = "F7",
            ForwardingCreationTime = new DateTimeOffset(2026, 12, 2, 10, 15, 0, TimeSpan.Zero)
        };

        private static ObjectEnd CreateObjectEnd(string contract) => new()
        {
            Id = "M_3", ObjectKey = 3, OperationalContractNumber = contract, MachineUserID = "F7",
            ForwardingCreationTime = new DateTimeOffset(2026, 12, 2, 10, 15, 0, TimeSpan.Zero)
        };

        private AzureDataExplorerClient CreateClient(AzureDataExplorerClientOptions? options = null) =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), options ?? _storage.CreateOptions());

        private async Task<UploadResult> UploadAsync(string xml)
        {
            using MemoryStream document = new(Encoding.UTF8.GetBytes(xml));
            return (await CreateClient().UploadForwardingAsync(document)).Value;
        }

        /// <summary>
        /// Deserializes a document without the client
        /// </summary>
        private static List<Telemetry> Read(string path) =>
            [.. TelemetrySerialization.Deserialize(File.ReadAllText(path), new DeserializeXmlOptions().AddForwarding())];

        /// <summary>
        /// The lines of a folder's blobs
        /// </summary>
        private IEnumerable<JsonObject> Lines(string folder) =>
            _storage.Blobs
                .Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal))
                .SelectMany(blob => blob.Value.ReadLines())
                .Select(line => JsonNode.Parse(line)!.AsObject());

        /// <summary>
        /// Every blob's name and lines, in name order; a manifest, plain JSON, as its text
        /// </summary>
        private static IEnumerable<string> Contents(FakeBlobStorage storage) =>
            storage.Blobs.OrderBy(blob => blob.Key, StringComparer.Ordinal).SelectMany(blob => blob.Key.StartsWith("manifest/", StringComparison.Ordinal)
                ? [blob.Key, Encoding.UTF8.GetString(blob.Value.Content)]
                : blob.Value.ReadLines().Prepend(blob.Key));
    }
}
