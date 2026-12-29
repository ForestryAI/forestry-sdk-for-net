using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Forestry.StanForD.Forwarding;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// ADX spec 005, User Story 3: <c>kusto/Forwarding.kql</c> declares what is uploaded, and its functions give each partial
    /// load and object end once (tasks.md T011, FR-009, R7). The script itself needs an ADX cluster (T025)
    /// </summary>
    public partial class ForwardingKustoTests
    {
        /// <summary>
        /// One partial load and the end of its object
        /// </summary>
        private static string Ended { get; } = File.ReadAllText(
            MaskedSamples.Forwarding.Single(path => path.EndsWith("2026-01-28-1001.fpr.xml", StringComparison.Ordinal)));

        private static string Script => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kusto", "Forwarding.kql"));

        // US3-1, FR-009: every member uploaded is a column, in the same order and of its type
        [Theory]
        [InlineData("PartialLoads", "partial-load/", typeof(PartialLoad))]
        [InlineData("ObjectEnds", "object-end/", typeof(ObjectEnd))]
        public async Task ExternalTable_ItShould_HaveTheUploadedColumns(string table, string folder, Type telemetry)
        {
            // Arrange
            JsonObject uploaded = await UploadAsync(Ended, folder);

            // Act
            IEnumerable<string> columns = Columns(table);

            // Assert
            Assert.Equal(uploaded.Where(member => member.Key != "Id").Select(member => $"{member.Key}:{KustoType(telemetry.GetProperty(member.Key)!.PropertyType)}"), columns);
        }

        // US3-1: an int column would lose an 18-digit key, and a real one its last digits
        [Theory]
        [InlineData("LoadKey:long")]
        [InlineData("LoadNumber:long")]
        public void PartialLoads_ItShould_HoldLongKeys(string column)
        {
            // Act
            IEnumerable<string> columns = Columns("PartialLoads");

            // Assert
            Assert.Contains(column, columns);
        }

        // FR-002, C2: the path the table is declared over is the one uploaded to
        [Theory]
        [InlineData("PartialLoads", "partial-load/")]
        [InlineData("ObjectEnds", "object-end/")]
        public async Task ExternalTable_ItShould_BeDeclaredOverTheUploadedFolder(string table, string folder)
        {
            // Arrange
            FakeBlobStorage storage = await UploadAsync(Ended);
            string blob = storage.Blobs.Keys.Single(name => name.StartsWith(folder, StringComparison.Ordinal));

            // Act
            string declaration = Regex.Match(Script, $@"external table {table} \(.*?fileExtension=""\.jsonl\.gz""", RegexOptions.Singleline).Value;

            // Assert
            Assert.Contains("partition by (Day:datetime, Contract:string)", declaration, StringComparison.Ordinal);
            Assert.Contains(
                $"pathformat=(\"{folder}\" datetime_pattern(\"'year='yyyy'/month='MM'/day='dd\", Day) \"/contract=\" Contract)",
                declaration, StringComparison.Ordinal);
            Assert.Matches($"^{folder}year=[0-9]{{4}}/month=[0-9]{{2}}/day=[0-9]{{2}}/contract=[0-9]+/", blob);
        }

        // R7: named columns, so the counts do not depend on the interpretation the upload used
        [Theory]
        [InlineData("UniquePartialLoads", "Contract, MachineUserID, LoadKey, PartialLoadKey, ObjectKey, LocationKey, DeliveryKey, UnloadingTime")]
        [InlineData("UniqueObjectEnds", "Contract, MachineUserID, ObjectKey")]
        public void Function_ItShould_GroupByNamedColumns(string function, string columns)
        {
            // Act
            string by = By(function);

            // Assert
            Assert.Equal(columns, by);
        }

        // US3-2, US3-3, R7: of the rows in one group, the one from the latest document is kept
        [Theory]
        [InlineData("UniquePartialLoads", "PartialLoads")]
        [InlineData("UniqueObjectEnds", "ObjectEnds")]
        public void Function_ItShould_KeepTheLatestDocuments(string function, string table)
        {
            // Act
            string body = Regex.Match(Script, $@"{function}\(\) \{{(.*?)\}}", RegexOptions.Singleline).Groups[1].Value;

            // Assert
            Assert.Contains($"external_table(\"{table}\")", body, StringComparison.Ordinal);
            Assert.Contains("summarize arg_max(ForwardingCreationTime, *) by", body, StringComparison.Ordinal);
        }

        // US3-2: a copy stored after a failure is in its load's group, whatever else a later document says of it
        [Fact]
        public async Task CopyOfAPartialLoad_ItShould_BeInTheSameGroup()
        {
            // Arrange
            JsonObject load = await UploadAsync(Ended, "partial-load/");
            JsonObject copy = load.DeepClone().AsObject();
            copy["ForwardingCreationTime"] = "2099-01-01T00:00:00Z";
            copy["LocationName"] = "Named later";

            // Act
            string[] groups = [Group("UniquePartialLoads", load), Group("UniquePartialLoads", copy)];

            // Assert
            Assert.Equal(groups[0], groups[1]);
        }

        // US3-2: each part of the fingerprint tells a reused key from a copy, as the upload does
        [Theory]
        [InlineData("ObjectKey", "9")]
        [InlineData("LocationKey", "9")]
        [InlineData("DeliveryKey", "9")]
        [InlineData("UnloadingTime", "\"2099-01-01T00:00:00Z\"")]
        public async Task KeyUsedForAnotherLoad_ItShould_BeInAGroupOfItsOwn(string member, string value)
        {
            // Arrange
            JsonObject load = await UploadAsync(Ended, "partial-load/");
            JsonObject another = load.DeepClone().AsObject();
            another[member] = JsonNode.Parse(value);

            // Act
            string[] groups = [Group("UniquePartialLoads", load), Group("UniquePartialLoads", another)];

            // Assert
            Assert.NotEqual(groups[0], groups[1]);
        }

        // US3-3: both ends are stored, and are one object's
        [Fact]
        public async Task ObjectEndedAgain_ItShould_BeInTheSameGroup()
        {
            // Arrange
            JsonObject end = await UploadAsync(Ended, "object-end/");
            JsonObject again = end.DeepClone().AsObject();
            again["EndDate"] = "2099-01-01T00:00:00Z";

            // Act
            string[] groups = [Group("UniqueObjectEnds", end), Group("UniqueObjectEnds", again)];

            // Assert
            Assert.Equal(groups[0], groups[1]);
        }

        private static IEnumerable<string> Columns(string table) =>
            Column().Matches(Regex.Match(Script, $@"external table {table} \((.*?)\)", RegexOptions.Singleline).Groups[1].Value).Select(column => column.Value);

        /// <summary>
        /// The columns a function groups by, as the script writes them
        /// </summary>
        private static string By(string function) =>
            Regex.Match(Script, $@"{function}\(\) \{{.*? by ([^\r\n]+)", RegexOptions.Singleline).Groups[1].Value.Trim();

        /// <summary>
        /// The telemetry's values of the columns the function groups by. Contract is the partition's column, not in the blob
        /// </summary>
        private static string Group(string function, JsonObject telemetry) =>
            string.Join('|', By(function).Split(", ").Select(column => telemetry[column is "Contract" ? "OperationalContractNumber" : column]!.ToJsonString()));

        private static async Task<FakeBlobStorage> UploadAsync(string xml)
        {
            FakeBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());
            using MemoryStream document = new(Encoding.UTF8.GetBytes(xml));
            await client.UploadForwardingAsync(document);
            return storage;
        }

        /// <summary>
        /// The one telemetry the document gives in the folder
        /// </summary>
        private static async Task<JsonObject> UploadAsync(string xml, string folder)
        {
            FakeBlobStorage storage = await UploadAsync(xml);
            string line = storage.Blobs.Single(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Value.ReadLines().Single();
            return JsonNode.Parse(line)!.AsObject();
        }

        private static string KustoType(Type type) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            Type t when t == typeof(int) => "int",
            Type t when t == typeof(long) => "long",
            Type t when t == typeof(decimal) => "real",
            Type t when t == typeof(DateTimeOffset) => "datetime",
            _ => "string"
        };

        [GeneratedRegex(@"\w+:\w+")]
        private static partial Regex Column();
    }
}
