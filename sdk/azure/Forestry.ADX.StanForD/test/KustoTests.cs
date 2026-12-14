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

        // T055 - US4-1, FR-025: the members StanForD spec 003 adds are columns, typed as uploaded
        [Theory]
        [InlineData("Stems", "MachineKey:string")]
        [InlineData("Stems", "MachineOwnerID:string")]
        [InlineData("Stems", "AttachmentCenterLatitude:real")]
        [InlineData("Stems", "AttachmentCenterLongitude:real")]
        [InlineData("Stems", "AttachmentCenterAltitude:real")]
        [InlineData("Logs", "MachineKey:string")]
        [InlineData("Logs", "MachineOwnerID:string")]
        public void ExternalTable_ItShould_DeclareStanForDSpec003sColumns(string table, string column)
        {
            // Act
            string columns = Regex.Match(Script, $@"external table {table} \((.*?)\)", RegexOptions.Singleline).Groups[1].Value;

            // Assert
            Assert.Contains(column, Column().Matches(columns).Select(match => match.Value));
        }

        /// <summary>
        /// ADX spec 003, T033, FR-015: the columns of the fingerprint: the stem's butt log length, and the stem's DBH on
        /// its logs
        /// </summary>
        [Theory]
        [InlineData("Stems", "ButtLogLength:int")]
        [InlineData("Logs", "DBH:int")]
        public void ExternalTable_ItShould_DeclareTheFingerprintsColumns(string table, string column)
        {
            // Act
            string columns = Regex.Match(Script, $@"external table {table} \((.*?)\)", RegexOptions.Singleline).Groups[1].Value;

            // Assert
            Assert.Contains(column, Column().Matches(columns).Select(match => match.Value));
        }

        // T055 - US4-1, FR-009, R32: the functions group by named columns, the Forestry AI interpretation, never by Id,
        // so what Id is made of does not change the counts. ADX spec 003, T033, FR-015: UniqueStems() groups by Forestry
        // AI's scope, key and fingerprint, ButtLogLength in place of SpeciesGroupKey
        [Theory]
        [InlineData("UniqueStems", "Contract, MachineUserID, StemKey, StemNumber, DBH, ButtLogLength")]
        [InlineData("UniqueLogs", "Contract, MachineUserID, StemKey, LogKey, StemNumber, MachineLength, MachineDiameterButtOverBark, MachineDiameterTopOverBark")]
        public void Function_ItShould_GroupByNamedColumns(string function, string columns)
        {
            // Act
            string by = By(function);

            // Assert
            Assert.Equal(columns, by);
            Assert.DoesNotContain("Id", by.Split(", "));
        }

        // T055 - US4-1, SC-004: over the committed samples, the functions count each stem and log once, as many as
        // StanForD's distinct Ids (the quickstart's counts for contract 03687424 need the cluster, T062)
        [Theory]
        [InlineData("UniqueStems", "stem/")]
        [InlineData("UniqueLogs", "log/")]
        public async Task Function_ItShould_CountAsManyAsTheDistinctIds(string function, string folder)
        {
            // Arrange
            List<JsonObject> telemetries = [];

            foreach (string document in MaskedSamples.Harvesting)
            {
                telemetries.AddRange(await UploadAsync(document, folder));
            }

            // Act
            int unique = telemetries.DistinctBy(telemetry => Key(function, telemetry)).Count();

            // Assert
            Assert.Equal(telemetries.Select(telemetry => (string)telemetry["Id"]!).Distinct(StringComparer.Ordinal).Count(), unique);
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
        [InlineData("UniqueStems", "stem/", "ButtLogLength")]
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
        /// stems takes the first half's (StanForD spec 003, T055: the keys and Ids rewritten as members, since the
        /// functions group by <c>StemKey</c>, not <c>Id</c>)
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
                Dictionary<int, (int Key, int Number)> reused = Enumerable.Range(0, half).ToDictionary(
                    i => (int)felled[half + i]["StemKey"]!,
                    i => ((int)felled[i]["StemKey"]!, (int)felled[i]["StemNumber"]!));

                foreach (JsonObject log in await UploadAsync(document, "log/"))
                {
                    if (reused.TryGetValue((int)log["StemKey"]!, out (int Key, int Number) to))
                    {
                        log["StemKey"] = to.Key;
                        log["StemNumber"] = to.Number;
                        log["Id"] = Identification.Create((string)log["MachineKey"]!, to.Key, (int)log["LogKey"]!);
                    }

                    logs.Add(log);
                }

                foreach (JsonObject stem in felled)
                {
                    if (reused.TryGetValue((int)stem["StemKey"]!, out (int Key, int Number) to))
                    {
                        stem["StemKey"] = to.Key;
                        stem["StemNumber"] = to.Number;
                        stem["Id"] = Identification.Create((string)stem["MachineKey"]!, to.Key);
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

        /// <summary>
        /// ADX spec 003, T033, FR-015: grouped by the fingerprint, <c>UniqueStems()</c> still counts the contract's 6,024
        /// stems over its 20 documents, every copy stored
        /// </summary>
        [ContractDocumentsFact]
        public async Task UniqueStems_ItShould_CountTheContractsStems()
        {
            // Arrange
            HashSet<string> unique = new(StringComparer.Ordinal);
            int stored = 0;

            // Act
            foreach (string document in MaskedSamples.ContractDocuments)
            {
                FakeBlobStorage storage = new();
                AzureDataExplorerClientOptions options = storage.CreateOptions().AddHarvesting(harvesting => harvesting.CreateIdentification = null);
                AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);

                using (Stream stream = MaskedSamples.Open(document))
                {
                    await client.UploadHarvestingAsync(stream);
                }

                foreach (string line in storage.Blobs.Where(blob => blob.Key.StartsWith("stem/", StringComparison.Ordinal)).SelectMany(blob => blob.Value.ReadLines()))
                {
                    unique.Add(Key("UniqueStems", JsonNode.Parse(line)!.AsObject()));
                    stored++;
                }
            }

            // Assert
            Assert.True(stored > MaskedSamples.ContractStems, $"only {stored} stems stored: the copies should be too");
            Assert.Equal(MaskedSamples.ContractStems, unique.Count);
        }

        private static string Script { get; } = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kusto", "Harvesting.kql"));

        /// <summary>
        /// The telemetry's values of the columns the function groups by
        /// </summary>
        private static string Key(string function, JsonObject telemetry)
        {
            string columns = By(function);

            // Contract is the partition's column, not in the blob
            return string.Join('|', columns.Split(", ").Select(column => telemetry[column is "Contract" ? "OperationalContractNumber" : column]!.ToJsonString()));
        }

        /// <summary>
        /// The columns a function groups by, as the script writes them
        /// </summary>
        private static string By(string function) =>
            Regex.Match(Script, $@"{function}\(\) \{{.*? by ([^\r\n]+)", RegexOptions.Singleline).Groups[1].Value.Trim();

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
