using System.ClientModel;
using System.Globalization;
using System.Text;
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
    /// ADX spec 003, User Story 5 (#212): one identification setting, <c>forestry-ai</c>, <c>papinet</c> or
    /// <c>stanford</c>, sets both a stem's <c>Id</c> and what an upload takes for a copy (T031, T032)
    /// </summary>
    /// <remarks>
    /// Shells written before the review gate (T034): they fail until T035-T036. The tests over the whole contract need
    /// its 20 local documents and are skipped elsewhere; the others use the committed samples.
    /// </remarks>
    public partial class IdentificationTests
    {
        public static TheoryData<string> Names => ["forestry-ai", "papinet", "stanford"];

        /// <summary>
        /// The committed sample with 108 stems and 255 logs
        /// </summary>
        private static string Small { get; } = MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal));

        #region T031: the masked samples, per identification

        /// <summary>
        /// T031, US5 scenario 1, US1 scenarios 1-2, SC-001: every identification stores the contract's 6,024 stems and
        /// 16,659 logs once, whatever order its 20 documents come in
        /// </summary>
        [ContractDocumentsTheory]
        [InlineData("forestry-ai", "oldest first")]
        [InlineData("forestry-ai", "newest first")]
        [InlineData("forestry-ai", "shuffled")]
        [InlineData("papinet", "oldest first")]
        [InlineData("papinet", "newest first")]
        [InlineData("papinet", "shuffled")]
        [InlineData("stanford", "oldest first")]
        [InlineData("stanford", "newest first")]
        [InlineData("stanford", "shuffled")]
        public async Task UploadHarvestingAsync_ItShould_StoreTheContractsStemsOnce(string name, string order)
        {
            // Arrange
            FakeBlobStorage storage = new(new FrozenTime());
            AzureDataExplorerClient client = CreateClient(storage, name);
            IEnumerable<string> documents = order switch
            {
                "oldest first" => MaskedSamples.ContractDocuments,
                "newest first" => MaskedSamples.ContractDocuments.Reverse(),
                _ => MaskedSamples.ContractDocuments.OrderBy(_ => Random.Shared.Next())
            };

            // Act
            foreach (string document in documents)
            {
                using Stream stream = MaskedSamples.Open(document);
                await client.UploadHarvestingAsync(stream);
            }

            // Assert
            Assert.Equal(MaskedSamples.ContractStems, CountLines(storage, "stem/"));
            Assert.Equal(MaskedSamples.ContractLogs, CountLines(storage, "log/"));
        }

        /// <summary>
        /// T031, US1 scenario 4: a document uploaded twice stores nothing the second time, with every identification
        /// </summary>
        [Theory]
        [MemberData(nameof(Names))]
        public async Task UploadHarvestingAsync_WhenADocumentComesTwice_ItShould_StoreNothingTheSecondTime(string name)
        {
            // Arrange
            FakeBlobStorage storage = new();
            await UploadAsync(storage, name, File.ReadAllBytes(MaskedSamples.ContractSample));

            // Act
            UploadResult result = await UploadAsync(storage, name, File.ReadAllBytes(MaskedSamples.ContractSample));

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Equal(704, result.Copies[typeof(Stem)]);
            Assert.Equal(2619, result.Copies[typeof(Log)]);
        }

        /// <summary>
        /// T031, US5 scenario 2: with <c>papinet</c> a stem key again in another object is another stem; the other two
        /// keep no object in their scope, so the same stems are copies
        /// </summary>
        [Theory]
        [InlineData("papinet", 704)]
        [InlineData("forestry-ai", 0)]
        [InlineData("stanford", 0)]
        public async Task UploadHarvestingAsync_WhenTheObjectDiffers_ItShould_StoreByTheIdentificationsScope(string name, int stored)
        {
            // Arrange
            FakeBlobStorage storage = new();
            string document = File.ReadAllText(MaskedSamples.ContractSample);
            await UploadAsync(storage, name, Encoding.UTF8.GetBytes(document));
            string otherObject = Later(ObjectKey().Replace(document, match => $"<ObjectKey>{int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1_000_000}</ObjectKey>"));

            // Act
            UploadResult result = await UploadAsync(storage, name, Encoding.UTF8.GetBytes(otherObject));

            // Assert
            Assert.Equal(stored, StoredStems(storage, result));
        }

        /// <summary>
        /// T031, US5 scenario 3: a machine key that is not a GUID is compared as written: with a leading zero it is
        /// another machine for <c>papinet</c> and <c>stanford</c>; <c>forestry-ai</c> keeps no machine key in its scope
        /// </summary>
        [Theory]
        [InlineData("papinet", 704)]
        [InlineData("stanford", 704)]
        [InlineData("forestry-ai", 0)]
        public async Task UploadHarvestingAsync_WhenTheMachineKeyIsWrittenOtherwise_ItShould_CompareItAsWritten(string name, int stored)
        {
            // Arrange
            FakeBlobStorage storage = new();
            string document = File.ReadAllText(MaskedSamples.ContractSample);
            await UploadAsync(storage, name, Encoding.UTF8.GetBytes(document));
            string leadingZero = Later(document.Replace("<MachineKey>683505030108400376</MachineKey>", "<MachineKey>0683505030108400376</MachineKey>", StringComparison.Ordinal));

            // Act
            UploadResult result = await UploadAsync(storage, name, Encoding.UTF8.GetBytes(leadingZero));

            // Assert
            Assert.Equal(stored, StoredStems(storage, result));
        }

        /// <summary>
        /// T031, US2 scenario 2, SC-002: the simulated wipe (R13). The second half of the machine's stems, by stem key,
        /// are given the first half's keys and stem numbers in every document, as a machine starting again after a
        /// wipe would; with <c>forestry-ai</c> at least 99.9% of those stems are still stored, told apart by their
        /// fingerprint
        /// </summary>
        [ContractDocumentsFact]
        public async Task UploadHarvestingAsync_AfterAWipe_ItShould_KeepNearlyEveryReusedKeysStem()
        {
            // Arrange
            FakeBlobStorage storage = new(new FrozenTime());
            AzureDataExplorerClient client = CreateClient(storage, "forestry-ai");
            Dictionary<string, (string Key, string Number)> wipe = SimulateWipe(MaskedSamples.ContractDocuments);

            // Act
            foreach (string document in MaskedSamples.ContractDocuments)
            {
                byte[] wiped = Encoding.UTF8.GetBytes(Wipe(MaskedSamples.ReadText(document), wipe));
                await client.UploadHarvestingAsync(new MemoryStream(wiped, writable: false));
            }

            // Assert
            int reusedStored = CountLines(storage, "stem/") - (MaskedSamples.ContractStems - wipe.Count);
            Assert.InRange((double)reusedStored / wipe.Count, 0.999, 1);
        }

        #endregion

        #region T032: UseIdentification sets both sides

        /// <summary>
        /// T032, US5 scenario 4, FR-018: <c>UseIdentification</c> sets the stems' and logs' <c>Id</c>s as R12's table and
        /// keeps the manifests under <c>manifest/{name}/</c>, one per R12's scope
        /// </summary>
        [Theory]
        [MemberData(nameof(Names))]
        public async Task UseIdentification_ItShould_SetTheIdsAndTheManifests(string name)
        {
            // Arrange
            FakeBlobStorage storage = new();

            // Act
            await UploadAsync(storage, name, File.ReadAllBytes(Small));

            // Assert
            List<JsonObject> stems = ReadLines(storage, "stem/");
            List<JsonObject> logs = ReadLines(storage, "log/");
            Assert.Equal(108, stems.Count);
            Assert.All(stems, stem => Assert.Equal(ExpectedId(name, stem), (string)stem["Id"]!));
            Assert.All(logs, log => Assert.Equal($"{ExpectedId(name, log)}_{log["LogKey"]}", (string)log["Id"]!));
            Assert.Equal(
                stems.Select(stem => ManifestNames.Create(name, ExpectedScope(name, stem))).Distinct().Order(StringComparer.Ordinal),
                storage.Blobs.Keys.Where(blob => blob.StartsWith("manifest/", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        }

        /// <summary>
        /// T032, FR-016: <c>AddHarvesting()</c>, and an upload without it, use <c>forestry-ai</c>
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task UploadHarvestingAsync_ByDefault_ItShould_UseForestryAI(bool addHarvesting)
        {
            // Arrange
            FakeBlobStorage storage = new();
            AzureDataExplorerClientOptions options = storage.CreateOptions();

            if (addHarvesting)
            {
                options.AddHarvesting();
            }

            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
            using Stream document = File.OpenRead(Small);

            // Act
            await client.UploadHarvestingAsync(document);

            // Assert
            Assert.All(ReadLines(storage, "stem/"), stem => Assert.Equal(ExpectedId("forestry-ai", stem), (string)stem["Id"]!));
            Assert.Contains(storage.Blobs.Keys, blob => blob.StartsWith("manifest/forestry-ai/", StringComparison.Ordinal));
            Assert.DoesNotContain(storage.Blobs.Keys, blob => blob.StartsWith("manifest/", StringComparison.Ordinal) && !blob.StartsWith("manifest/forestry-ai/", StringComparison.Ordinal));
        }

        /// <summary>
        /// T032, R2, R12: with <c>forestry-ai</c> the butt log, coming first, gives its stem's fingerprint: its
        /// <c>StemNumber:DBH:MachineLength</c> is the stem's <c>StemNumber:DBH:ButtLogLength</c>; the stem is identified,
        /// its logs follow it under the same scope and key
        /// </summary>
        [Fact]
        public async Task CreateIdentification_ForestryAI_ItShould_GiveTheButtLogItsStemsFingerprint()
        {
            // Arrange
            HarvestingIdentification forestryAI = HarvestingIdentification.ForestryAI;
            TelemetryIdentification identification = forestryAI.CreateIdentification();
            List<Telemetry> telemetries = await ReadAsync(Small, forestryAI.MetricIdentification);
            Stem[] stems = [.. telemetries.OfType<Stem>().Where(stem => stem.ButtLogLength > 0)];
            Dictionary<int, Log> buttLogs = telemetries.OfType<Log>().Where(log => log.LogKey == 1).ToDictionary(log => log.StemKey);

            // Act
            (TelemetryIdentity Stem, TelemetryIdentity ButtLog)[] identities =
                [.. stems.Select(stem => (identification.Identify(stem)!, identification.Identify(buttLogs[stem.StemKey])!))];

            // Assert
            Assert.NotEmpty(identities);
            Assert.All(stems.Zip(identities), pair =>
            {
                (Stem stem, (TelemetryIdentity identified, TelemetryIdentity follower)) = pair;
                Assert.Equal($"{stem.StemNumber}:{stem.DBH}:{stem.ButtLogLength}", identified.Fingerprint);
                Assert.Equal(identified.Fingerprint, follower.Fingerprint);
                Assert.Equal((false, true), (identified.IsFollower, follower.IsFollower));
                Assert.Equal(identified.Scope, follower.Scope);
                Assert.Equal(identified.Key, follower.Key);
            });
        }

        /// <summary>
        /// T032, R2: a stem without logs decides alone, its fingerprint ending in a butt log length of 0
        /// </summary>
        [Fact]
        public void CreateIdentification_ForestryAI_WhenAStemHasNoLogs_ItShould_UseZero()
        {
            // Arrange
            Stem stem = new() { Id = string.Empty, MachineUserID = "EX-H01", OperationalContractNumber = "03687424", StemKey = 619254, StemNumber = 7, DBH = 250 };

            // Act
            TelemetryIdentity identity = HarvestingIdentification.ForestryAI.CreateIdentification().Identify(stem)!;

            // Assert
            Assert.Equal("7:250:0", identity.Fingerprint);
            Assert.Equal(["03687424", "EX-H01"], identity.Scope);
            Assert.Equal("619254", identity.Key);
        }

        /// <summary>
        /// T032, R12: Forestry AI's <c>Id</c> keeps the contract as written and reads from the right, though the machine
        /// user id may hold <c>_</c> and the contract may be empty
        /// </summary>
        [Theory]
        [InlineData("H_9", "03687424", "H_9_03687424_619254")]
        [InlineData("H9", "", "H9__619254")]
        public void MetricIdentification_ForestryAI_ItShould_ReadFromTheRight(string machineUserId, string contract, string id)
        {
            // Arrange
            MetricIdentification identification = HarvestingIdentification.ForestryAI.MetricIdentification;
            Stem stem = new() { Id = string.Empty, MachineUserID = machineUserId, OperationalContractNumber = contract, StemKey = 619254 };
            Log log = new() { Id = string.Empty, MachineUserID = machineUserId, OperationalContractNumber = contract, StemKey = 619254, LogKey = 3 };

            // Act
            string stemId = identification.StemId(stem);
            string logId = identification.LogId(log);

            // Assert
            Assert.Equal(id, stemId);
            Assert.Equal($"{id}_3", logId);
            string[] parts = stemId.Split(Identification.Delimiter);
            Assert.Equal(("619254", contract), (parts[^1], parts[^2]));
        }

        /// <summary>
        /// T032, R8, R12: the scopes of <c>papinet</c> (machine and object) and <c>stanford</c> (machine and the stem
        /// key's block of 100,000)
        /// </summary>
        [Theory]
        [InlineData("papinet", 619254, new[] { "683505030108400376", "283" })]
        [InlineData("stanford", 619254, new[] { "683505030108400376", "6" })]
        [InlineData("stanford", 99999, new[] { "683505030108400376", "0" })]
        public void CreateIdentification_ItShould_ScopeAsR12Says(string name, int stemKey, string[] scope)
        {
            // Arrange
            Stem stem = new() { Id = string.Empty, MachineKey = "683505030108400376", ObjectKey = 283, StemKey = stemKey, StemNumber = 7, DBH = 250 };

            // Act
            TelemetryIdentity identity = Choose(name).CreateIdentification().Identify(stem)!;

            // Assert
            Assert.Equal(scope, identity.Scope);
            Assert.Equal(stemKey.ToString(CultureInfo.InvariantCulture), identity.Key);
            Assert.Null(identity.Fingerprint);
        }

        #endregion

        private static HarvestingIdentification Choose(string name) => name switch
        {
            "forestry-ai" => HarvestingIdentification.ForestryAI,
            "papinet" => HarvestingIdentification.PapiNet,
            _ => HarvestingIdentification.StanForD
        };

        /// <summary>
        /// A stem's <c>Id</c> as R12's table builds it, from its columns; a log's adds <c>_{LogKey}</c>
        /// </summary>
        private static string ExpectedId(string name, JsonObject telemetry) => name switch
        {
            "forestry-ai" => $"{telemetry["MachineUserID"]}_{telemetry["OperationalContractNumber"]}_{telemetry["StemKey"]}",
            "papinet" => $"{telemetry["MachineKey"]}_{telemetry["ObjectKey"]}_{telemetry["StemKey"]}",
            _ => $"{telemetry["MachineKey"]}_{telemetry["StemKey"]}"
        };

        /// <summary>
        /// A stem's scope as R12's table gives it
        /// </summary>
        private static string[] ExpectedScope(string name, JsonObject stem) => name switch
        {
            "forestry-ai" => [(string)stem["OperationalContractNumber"]!, (string)stem["MachineUserID"]!],
            "papinet" => [(string)stem["MachineKey"]!, ((int)stem["ObjectKey"]!).ToString(CultureInfo.InvariantCulture)],
            _ => [(string)stem["MachineKey"]!, ((int)stem["StemKey"]! / 100000).ToString(CultureInfo.InvariantCulture)]
        };

        private static AzureDataExplorerClient CreateClient(FakeBlobStorage storage, string name) =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions().AddHarvesting(harvesting => harvesting.UseIdentification(Choose(name))));

        private static async Task<UploadResult> UploadAsync(FakeBlobStorage storage, string name, byte[] document)
        {
            using Stream stream = new MemoryStream(document, writable: false);
            ClientResult<UploadResult> result = await CreateClient(storage, name).UploadHarvestingAsync(stream);
            return result.Value;
        }

        private static async Task<List<Telemetry>> ReadAsync(string path, MetricIdentification identification)
        {
            List<Telemetry> telemetries = [];
            using Stream document = File.OpenRead(path);

            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(
                document, new DeserializeXmlOptions().AddHarvesting(harvesting => harvesting.MetricIdentification = identification)))
            {
                telemetries.Add(telemetry);
            }

            return telemetries;
        }

        /// <summary>
        /// The stems an upload committed
        /// </summary>
        private static int StoredStems(FakeBlobStorage storage, UploadResult result) =>
            result.Blobs
                .Where(blob => blob.TelemetryType == typeof(Stem) && blob.ResponseType == UploadResponseType.Committed)
                .Sum(blob => storage.Blobs[blob.Name].ReadLines().Count);

        private static int CountLines(FakeBlobStorage storage, string folder) =>
            storage.Blobs.Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Sum(blob => blob.Value.ReadLines().Count);

        private static List<JsonObject> ReadLines(FakeBlobStorage storage, string folder) =>
        [
            .. storage.Blobs
                .Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal))
                .SelectMany(blob => blob.Value.ReadLines())
                .Select(line => JsonNode.Parse(line)!.AsObject())
        ];

        /// <summary>
        /// R13's wipe: per machine, its distinct stems by stem key; the second half takes the first half's keys and stem
        /// numbers, by position
        /// </summary>
        /// <returns>The new stem key and stem number, by machine key and old stem key</returns>
        private static Dictionary<string, (string Key, string Number)> SimulateWipe(IEnumerable<string> documents)
        {
            Dictionary<string, SortedDictionary<int, string>> machines = new(StringComparer.Ordinal);

            foreach (string document in documents)
            {
                string text = MaskedSamples.ReadText(document);
                string machine = MachineKey().Match(text).Groups[1].Value;

                if (!machines.TryGetValue(machine, out SortedDictionary<int, string>? stems))
                {
                    machines[machine] = stems = [];
                }

                foreach (Match stem in StemKeyAndNumber().Matches(text))
                {
                    stems[int.Parse(stem.Groups[1].Value, CultureInfo.InvariantCulture)] = stem.Groups[3].Value;
                }
            }

            Dictionary<string, (string Key, string Number)> wipe = new(StringComparer.Ordinal);

            foreach ((string machine, SortedDictionary<int, string> stems) in machines)
            {
                KeyValuePair<int, string>[] ordered = [.. stems];
                int half = ordered.Length / 2;

                for (int i = 0; i < half; i++)
                {
                    wipe[$"{machine}|{ordered[half + i].Key}"] = (ordered[i].Key.ToString(CultureInfo.InvariantCulture), ordered[i].Value);
                }
            }

            return wipe;
        }

        private static string Wipe(string document, Dictionary<string, (string Key, string Number)> wipe)
        {
            string machine = MachineKey().Match(document).Groups[1].Value;

            return StemKeyAndNumber().Replace(document, stem =>
                wipe.TryGetValue($"{machine}|{stem.Groups[1].Value}", out (string Key, string Number) to)
                    ? $"<Stem><StemKey>{to.Key}</StemKey>{stem.Groups[2].Value}<StemNumber>{to.Number}</StemNumber>"
                    : stem.Value);
        }

        /// <summary>
        /// The document as created a year later, so its blobs are named apart from the original's: otherwise its stems,
        /// though decided new, would find their blobs taken and be reported as already uploaded
        /// </summary>
        private static string Later(string document) =>
            document.Replace("<CreationDate>2026", "<CreationDate>2027", StringComparison.Ordinal);

        [GeneratedRegex(@"<ObjectKey>(\d+)</ObjectKey>")]
        private static partial Regex ObjectKey();

        [GeneratedRegex(@"<MachineKey>([^<]*)</MachineKey>")]
        private static partial Regex MachineKey();

        /// <summary>
        /// A stem's opening up to its stem number, which comes before its logs
        /// </summary>
        [GeneratedRegex(@"<Stem><StemKey>(\d+)</StemKey>((?:(?!</Stem>).)*?)<StemNumber>(\d+)</StemNumber>", RegexOptions.Singleline)]
        private static partial Regex StemKeyAndNumber();
    }
}
