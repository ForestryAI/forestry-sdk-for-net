using System.ClientModel;
using System.Globalization;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// Forestry.ADX's README examples, so the README cannot drift from the code (ADX spec 001, User Story 6, T057). The
    /// quick start is tested by Forestry.ADX.StanForD, whose preset it uses
    /// </summary>
    public class ReadmeTests
    {
        private readonly FakeBlobStorage _storage = new();

        // README: blob definition
        public sealed class Reading : Telemetry
        {
            public string Sensor { get; set; } = string.Empty;

            public long Number { get; set; }

            public DateTimeOffset Time { get; set; }
        }

        public sealed class ReadingBlobDefinition : BlobDefinition
        {
            private Day? _day;

            // called for every telemetry: the same day gives the same instance
            public override BlobPartition? GetPartition(Telemetry telemetry)
            {
                if (telemetry is not Reading reading)
                {
                    return null;   // ignored
                }

                DateOnly date = DateOnly.FromDateTime(reading.Time.UtcDateTime);
                return _day?.Date == date ? _day : _day = new Day(date);
            }

            private sealed class Day(DateOnly date) : BlobPartition
            {
                public DateOnly Date => date;

                public override string Path { get; } = $"reading/year={date:yyyy}/month={date:MM}/day={date:dd}";

                // tells documents apart: sensor, time and number of the first reading
                public override string GetBlobName(Telemetry first)
                {
                    Reading reading = (Reading)first;
                    return $"{reading.Sensor}-{reading.Time.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{reading.Number}";
                }

                public override long GetSequence(Telemetry telemetry) => ((Reading)telemetry).Number;
            }
        }
        // END README

        // README: identification
        public sealed class ReadingIdentification : TelemetryIdentification
        {
            public override string Name => "readings";   // the manifests' folder

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                Reading { Sensor.Length: > 0 } reading => TelemetryIdentity.Identified(
                    [reading.Sensor],                                         // scope: a manifest per sensor
                    reading.Number.ToString(CultureInfo.InvariantCulture)),   // key: unique within the scope
                _ => null                                                     // no identity: see InvalidIdentity
            };
        }
        // END README

        // T057 (3) - README "Documents of your own"
        [Fact]
        public async Task Readme_UploadOptions_ItShould_UploadWithTheBlobDefinition()
        {
            // Arrange
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());
            using Stream document = new MemoryStream(
                "<Readings><Reading><Sensor>S1</Sensor><Number>7</Number><Time>2026-12-02T10:15:00Z</Time></Reading></Readings>"u8.ToArray());

            // Act
            // README: upload options
            SerializeJsonLinesOptions serialize = new();
            serialize.Telemetries.Add<Reading>();

            UploadOptions readings = new(CreateDeserializeOptions, serialize)
            {
                CreateBlobDefinition = () => new ReadingBlobDefinition()
            };

            await client.UploadAsync(document, readings);   // keep the options: they serve every document of this kind

            static DeserializeOptions CreateDeserializeOptions()
            {
                DeserializeXmlOptions deserialize = new();
                deserialize.Telemetries.Add<Reading>();
                return deserialize;
            }
            // END README

            // Assert
            Assert.Equal("reading/year=2026/month=12/day=02/S1-20261202T101500Z-7.jsonl.gz", Assert.Single(_storage.Blobs).Key);
        }

        // T057 (4) - README "Results and failures"
        [Fact]
        public async Task Readme_Results_ItShould_TellWhatIsStored()
        {
            // Arrange
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());
            UploadOptions options = TestDocuments.CreateUploadOptions();
            using Stream document = TestDocuments.AsStream(TestDocuments.Create(10, contracts: ["A", "B"]));
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationFailure", blob: "contract=B");
            List<string> messages = [];

            // Act
            // README: results
            try
            {
                ClientResult<UploadResult> result = await client.UploadAsync(document, options);

                foreach (UploadedBlob blob in result.Value.Blobs)
                {
                    messages.Add(blob.ResponseType switch
                    {
                        UploadResponseType.Committed => $"{blob.Name}: {blob.Count} stored",
                        UploadResponseType.AlreadyUploaded => $"{blob.Name}: stored before",
                        _ => $"{blob.Name}: not stored, {blob.Status} {blob.ErrorCode}"   // upload the document again
                    });
                }
            }
            catch (ClientResultException exception)
            {
                messages.Add(exception.Message);   // a block was refused: nothing of the document is stored
            }
            // END README

            // Assert
            Assert.Equal(
                [
                    "reading/day=2026-12-02/contract=A/M7-20261202T101500Z-1.jsonl.gz: 5 stored",
                    "reading/day=2026-12-02/contract=B/M7-20261202T101500Z-2.jsonl.gz: not stored, 403 AuthorizationFailure"
                ],
                messages);
        }

        // ADX spec 003, T049 - README "Leaving out copies"
        [Fact]
        public async Task Readme_Identification_ItShould_LeaveOutCopies()
        {
            // Arrange
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());
            SerializeJsonLinesOptions serialize = new();
            serialize.Telemetries.Add<Reading>();
            UploadOptions readings = new(CreateDeserializeOptions, serialize) { CreateBlobDefinition = () => new ReadingBlobDefinition() };
            byte[] earlier = "<Readings><Reading><Sensor>S1</Sensor><Number>7</Number><Time>2026-12-02T10:15:00Z</Time></Reading></Readings>"u8.ToArray();
            await client.UploadAsync(new MemoryStream(earlier), new UploadOptions(CreateDeserializeOptions, serialize)
            {
                CreateBlobDefinition = () => new ReadingBlobDefinition(),
                CreateIdentification = () => new ReadingIdentification()
            });
            using Stream document = new MemoryStream(
                "<Readings><Reading><Sensor>S1</Sensor><Number>7</Number><Time>2026-12-02T10:15:00Z</Time></Reading><Reading><Sensor>S1</Sensor><Number>8</Number><Time>2026-12-02T10:16:00Z</Time></Reading></Readings>"u8.ToArray());
            List<string> messages = [];

            // Act
            // README: identification options
            readings.CreateIdentification = () => new ReadingIdentification();

            UploadResult result = (await client.UploadAsync(document, readings)).Value;

            foreach ((Type type, long count) in result.Copies)
            {
                messages.Add($"{type.Name}: {count} stored before");
            }

            foreach (UploadedManifest manifest in result.Manifests)
            {
                messages.Add($"{manifest.Name}: {manifest.Added} keys added, {(manifest.Saved ? "saved" : "not saved")}");
            }
            // END README

            // Assert
            Assert.Equal(["Reading: 1 stored before", "manifest/readings/S1.json: 1 keys added, saved"], messages);

            static DeserializeOptions CreateDeserializeOptions()
            {
                DeserializeXmlOptions deserialize = new();
                deserialize.Telemetries.Add<Reading>();
                return deserialize;
            }
        }

        // T057 - every example above is in the README word for word
        [Fact]
        public void Readme_ItShould_ShowEveryExampleAsItIsTested()
        {
            // Act
            IReadOnlyDictionary<string, string> examples = ReadmeExamples.Read("ReadmeTests.cs");

            // Assert
            Assert.Equal(5, examples.Count);
            Assert.All(examples, example => Assert.Contains(example.Value, ReadmeExamples.ReadText("README.md"), StringComparison.Ordinal));
        }
    }
}
