using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Forestry.ADX.Tests.Fixtures;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// The ADX script's external tables have the columns of what is uploaded, and its functions group by those telling
    /// stems and logs apart (#189). The script itself needs an ADX cluster
    /// </summary>
    public partial class KustoTests
    {
        [Theory]
        [InlineData("Stems", "stem/", typeof(Stem))]
        [InlineData("Logs", "log/", typeof(Log))]
        public async Task ExternalTable_ItShould_HaveTheUploadedColumns(string table, string folder, Type telemetry)
        {
            // Arrange
            FakeBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());
            using FileStream document = File.OpenRead(MaskedSamples.Harvesting.First());
            await client.UploadHarvestingAsync(document);
            string line = storage.Blobs.First(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Value.ReadLines()[0];
            using JsonDocument uploaded = JsonDocument.Parse(line);

            // Act
            string columns = Regex.Match(Script, $@"external table {table} \((.*?)\)", RegexOptions.Singleline).Groups[1].Value;

            // Assert
            Assert.Equal(
                uploaded.RootElement.EnumerateObject().Select(member => $"{member.Name}:{KustoType(telemetry.GetProperty(member.Name)!.PropertyType)}"),
                Column().Matches(columns).Select(column => column.Value));
        }

        [Theory]
        [InlineData("UniqueStems", "stem/", "BaseMachineLatitude")]
        [InlineData("UniqueLogs", "log/", "MachineVolumeOverBark")]
        public async Task Copy_ItShould_BeTheSame(string function, string folder, string changed)
        {
            // Arrange
            JsonObject first = (await UploadAsync(MaskedSamples.Harvesting[0], folder))[0];
            JsonObject copy = first.DeepClone().AsObject();
            copy["HarvestingCreationTime"] = "2099-01-01T00:00:00Z";
            copy[changed] = 1.5;

            // Act
            string[] keys = [Key(function, first), Key(function, copy)];

            // Assert
            Assert.Equal(keys[0], keys[1]);
        }

        [Theory]
        [InlineData("UniqueStems", "stem/", "StemNumber")]
        [InlineData("UniqueStems", "stem/", "DBH")]
        [InlineData("UniqueStems", "stem/", "SpeciesGroupKey")]
        [InlineData("UniqueLogs", "log/", "StemNumber")]
        [InlineData("UniqueLogs", "log/", "MachineLength")]
        [InlineData("UniqueLogs", "log/", "MachineDiameterButtOverBark")]
        [InlineData("UniqueLogs", "log/", "MachineDiameterTopOverBark")]
        public async Task ReusedKey_ItShould_BeAnother(string function, string folder, string changed)
        {
            // Arrange
            JsonObject first = (await UploadAsync(MaskedSamples.Harvesting[0], folder))[0];
            JsonObject other = first.DeepClone().AsObject();
            other[changed] = -1;

            // Act
            string[] keys = [Key(function, first), Key(function, other)];

            // Assert
            Assert.NotEqual(keys[0], keys[1]);
        }

        /// <summary>
        /// After a wipe a machine starts its stem keys and stem numbers again: here the second half of each document's
        /// stems takes the first half's
        /// </summary>
        [Fact]
        public async Task WipedComputer_ItShould_KeepNearlyAll()
        {
            // Arrange
            List<JsonObject> stems = [], logs = [];

            foreach (string document in MaskedSamples.Harvesting)
            {
                List<JsonObject> felled = await UploadAsync(document, "stem/");
                int half = felled.Count / 2;
                Dictionary<string, (string Id, int Number)> reused = Enumerable.Range(0, half).ToDictionary(
                    i => (string)felled[half + i]["Id"]!,
                    i => ((string)felled[i]["Id"]!, (int)felled[i]["StemNumber"]!));

                foreach (JsonObject log in await UploadAsync(document, "log/"))
                {
                    string stem = ((string)log["Id"]!)[..^$"-{log["LogKey"]}".Length];

                    if (reused.TryGetValue(stem, out (string Id, int Number) to))
                    {
                        log["Id"] = $"{to.Id}-{log["LogKey"]}";
                        log["StemNumber"] = to.Number;
                    }

                    logs.Add(log);
                }

                foreach (JsonObject stem in felled)
                {
                    if (reused.TryGetValue((string)stem["Id"]!, out (string Id, int Number) to))
                    {
                        stem["Id"] = to.Id;
                        stem["StemNumber"] = to.Number;
                    }

                    stems.Add(stem);
                }
            }

            // Act
            int keptStems = stems.DistinctBy(stem => Key("UniqueStems", stem)).Count();
            int keptLogs = logs.DistinctBy(log => Key("UniqueLogs", log)).Count();

            // Assert
            Assert.InRange((double)keptStems / stems.Count, 0.99, 1);
            Assert.InRange((double)keptLogs / logs.Count, 0.99, 1);
        }

        private static string Script { get; } = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kusto", "Harvesting.kql"));

        /// <summary>
        /// The telemetry's values of the columns the function groups by
        /// </summary>
        private static string Key(string function, JsonObject telemetry)
        {
            string columns = Regex.Match(Script, $@"{function}\(\) \{{.*? by ([^\r\n]+)", RegexOptions.Singleline).Groups[1].Value;

            // Contract is the partition's column, not in the blob
            return string.Join('|', columns.Split(", ").Select(column => telemetry[column is "Contract" ? "OperationalContractNumber" : column]!.ToJsonString()));
        }

        private static async Task<List<JsonObject>> UploadAsync(string path, string folder)
        {
            FakeBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());
            using FileStream document = File.OpenRead(path);
            await client.UploadHarvestingAsync(document);

            return [.. storage.Blobs
                .Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal))
                .SelectMany(blob => blob.Value.ReadLines())
                .Select(line => JsonNode.Parse(line)!.AsObject())];
        }

        private static string KustoType(Type type) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            Type t when t == typeof(int) => "int",
            Type t when t == typeof(decimal) => "real",
            Type t when t == typeof(bool) => "bool",
            Type t when t == typeof(DateTimeOffset) => "datetime",
            _ => "string"
        };

        [GeneratedRegex(@"\w+:\w+")]
        private static partial Regex Column();
    }
}
