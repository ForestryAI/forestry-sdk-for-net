using System.Text;
using System.Text.RegularExpressions;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Forestry.StanForD.Forwarding;
using Forestry.StanForD.Harvesting;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// ADX spec 005, User Story 2: a forwarder's documents repeat earlier loads, and each partial load and object end is
    /// stored once (tasks.md T007, FR-005, FR-007, R3 to R5). User Story 4: StanForD's identification as a choice (T014, FR-006)
    /// </summary>
    public class ForwardingIdentificationTests
    {
        private const string Contract = "03686401";

        private readonly FakeBlobStorage _storage = new();

        /// <summary>
        /// One partial load (load key 253) and the end of its object
        /// </summary>
        private static string Ended { get; } = File.ReadAllText(
            MaskedSamples.Forwarding.Single(path => path.EndsWith("2026-01-28-1001.fpr.xml", StringComparison.Ordinal)));

        // US2-1, SC-001: the samples hold 5,755 partial loads, of which 371 are different
        [AllForwardingTheory]
        [InlineData("in order")]
        [InlineData("reversed")]
        [InlineData("shuffled")]
        public async Task UploadForwardingAsync_WhenLoadsAreRepeated_ItShould_StoreEachOnce(string order)
        {
            // Arrange
            string[] documents = Order(order);

            // Act
            foreach (string document in documents)
            {
                await UploadAsync(MaskedSamples.ReadText(document));
            }

            // Assert
            Assert.Equal(MaskedSamples.PartialLoads, Count("partial-load/"));
            Assert.Equal(MaskedSamples.ObjectEnds, Count("object-end/"));
        }

        // US2-1: the same loads in a later document are copies, counted in the result
        [Fact]
        public async Task UploadForwardingAsync_WhenALaterDocumentRepeatsTheLoads_ItShould_StoreNothing()
        {
            // Arrange
            await UploadAsync(Ended);

            // Act
            UploadResult result = await UploadAsync(Later(Ended));

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Equal((1, 1), (result.Copies[typeof(PartialLoad)], result.Copies[typeof(ObjectEnd)]));
        }

        // US2-2: a machine whose computer was wiped starts its keys again. The load is stored if any part of its
        // fingerprint differs: object, location and delivery keys, and the unloading time
        [Theory]
        [InlineData("<ObjectKey>605952<", "<ObjectKey>605953<")]
        [InlineData("<LocationKey>1<", "<LocationKey>2<")]
        [InlineData("<DeliveryKey>1<", "<DeliveryKey>2<")]
        [InlineData("<UnloadingTime>2026-01-28T10:01:30+01:00<", "<UnloadingTime>2026-01-28T10:01:31+01:00<")]
        public async Task UploadForwardingAsync_WhenAKeyIsUsedForAnotherLoad_ItShould_StoreIt(string text, string replacement)
        {
            // Arrange
            await UploadAsync(Ended);

            // Act
            UploadResult result = await UploadAsync(Later(Replace(Ended, text, replacement)));

            // Assert
            Assert.Single(result.Blobs, blob => blob.TelemetryType == typeof(PartialLoad));
            Assert.Equal(2, Count("partial-load/"));
        }

        // US2-2: it is taken for a likely wipe, so a client that asks for it fails, with nothing more stored
        [Fact]
        public async Task UploadForwardingAsync_WhenAKeyIsUsedForAnotherLoad_ItShould_TakeItForAWipe()
        {
            // Arrange
            await UploadAsync(Ended);
            string another = Later(Replace(Ended, "<UnloadingTime>2026-01-28T10:01:30+01:00<", "<UnloadingTime>2026-01-28T10:01:31+01:00<"));

            // Act
            await Assert.ThrowsAsync<InvalidDataException>(() => UploadAsync(another, forwarding => forwarding.FingerprintMismatch = IdentityReaction.Fail));

            // Assert
            Assert.Equal(1, Count("partial-load/"));
        }

        // R5: the same moments, written in UTC by the later document
        [Fact]
        public async Task UploadForwardingAsync_WhenTheTimesHaveAnotherOffset_ItShould_StillSeeTheCopies()
        {
            // Arrange
            await UploadAsync(Ended);
            string utc = Replace(Ended, "<UnloadingTime>2026-01-28T10:01:30+01:00<", "<UnloadingTime>2026-01-28T09:01:30Z<");
            utc = Replace(utc, "<EndDate>2026-01-28T10:01:30+01:00<", "<EndDate>2026-01-28T09:01:30Z<");

            // Act
            UploadResult result = await UploadAsync(Later(utc));

            // Assert
            Assert.Empty(result.Blobs);
        }

        // US2-3, R4: the object was ended again. Both ends are stored, and it is not taken for a wipe, which would fail here
        [Fact]
        public async Task UploadForwardingAsync_WhenAnObjectHasANewEndDate_ItShould_StoreBothEnds()
        {
            // Arrange
            await UploadAsync(Ended);
            string endedAgain = Later(Replace(Ended, "<EndDate>2026-01-28T10:01:30+01:00<", "<EndDate>2026-01-30T11:00:00+01:00<"));

            // Act
            UploadResult result = await UploadAsync(endedAgain, forwarding => forwarding.FingerprintMismatch = IdentityReaction.Fail);

            // Assert
            Assert.Equal(typeof(ObjectEnd), Assert.Single(result.Blobs).TelemetryType);
            Assert.Equal(2, Count("object-end/"));
        }

        // US2-4, R3: a harvester and a forwarder with the same user id on the same contract
        [Fact]
        public async Task Client_WhenAHarvesterHasTheSameUserId_ItShould_KeepTheirManifestsApart()
        {
            // Arrange
            string stems = File.ReadAllText(MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal)));
            stems = Replace(stems, "<MachineUserID>14136<", "<MachineUserID>77523<");
            stems = Replace(stems, "<ContractNumber>03700739<", $"<ContractNumber>{Contract}<");
            using MemoryStream harvesting = new(Encoding.UTF8.GetBytes(stems));
            await CreateClient().UploadHarvestingAsync(harvesting);

            // Act
            UploadResult result = await UploadAsync(Ended);

            // Assert
            Assert.Equal(
                [$"manifest/forestry-ai-forwarding/{Contract}-77523.json", $"manifest/forestry-ai/{Contract}-77523.json"],
                _storage.Blobs.Keys.Where(name => name.StartsWith("manifest/", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
            Assert.Equal(2, result.Blobs.Count);
        }

        // FR-006, data-model.md: the contract and machine user id say which manifest; the keys and fingerprint are the
        // agreed ones, with times in UTC
        [Fact]
        public void ForestryAI_ItShould_IdentifyByTheAgreedValues()
        {
            // Arrange
            TelemetryIdentification identification = ForwardingIdentification.ForestryAI.CreateIdentification();

            // Act
            TelemetryIdentity load = identification.Identify(CreatePartialLoad())!;
            TelemetryIdentity end = identification.Identify(CreateObjectEnd())!;

            // Assert
            Assert.Equal(["10000001", "F7"], load.Scope);
            Assert.Equal(load.Scope, end.Scope);
            Assert.Equal(("12_2", "3:4:5:2026-12-02T09:15:00.0000000Z"), (load.Key, load.Fingerprint));
            Assert.Equal(("end_3_2026-12-02T10:15:00.0000000Z", (string?)null), (end.Key, end.Fingerprint));
            Assert.False(load.IsFollower || end.IsFollower);
        }

        // FR-006: the same choice sets the Id, which names the object for an object end, whatever its end date
        [Fact]
        public void ForestryAI_ItShould_BuildTheIdsFromTheSameValues()
        {
            // Arrange
            Forestry.StanForD.Forwarding.MetricIdentification identification = ForwardingIdentification.ForestryAI.MetricIdentification;

            // Act
            string load = identification.PartialLoadId(CreatePartialLoad());
            string end = identification.ObjectEndId(CreateObjectEnd());

            // Assert
            Assert.Equal(("F7_10000001_12_2", "F7_10000001_3"), (load, end));
        }

        // FR-007: a load key is a number, so no partial load can have a key an object end has
        [Fact]
        public void ForestryAI_ItShould_MarkAnObjectEndsKey()
        {
            // Arrange
            TelemetryIdentification identification = ForwardingIdentification.ForestryAI.CreateIdentification();

            // Act
            string load = identification.Identify(CreatePartialLoad())!.Key;
            string end = identification.Identify(CreateObjectEnd())!.Key;

            // Assert
            Assert.Matches("^[0-9]+_[0-9]+$", load);
            Assert.StartsWith("end_", end, StringComparison.Ordinal);
        }

        // A value the manifest is named by is missing: no identity, and UploadOptions.InvalidIdentity decides
        [Theory]
        [InlineData("", "F7")]
        [InlineData("10000001", "")]
        public void ForestryAI_WhenItsScopeIsIncomplete_ItShould_GiveNoIdentity(string contract, string machineUserId)
        {
            // Arrange
            TelemetryIdentification identification = ForwardingIdentification.ForestryAI.CreateIdentification();
            PartialLoad load = CreatePartialLoad();
            ObjectEnd end = CreateObjectEnd();
            (load.OperationalContractNumber, load.MachineUserID) = (contract, machineUserId);
            (end.OperationalContractNumber, end.MachineUserID) = (contract, machineUserId);

            // Act
            TelemetryIdentity?[] identities = [identification.Identify(load), identification.Identify(end)];

            // Assert
            Assert.All(identities, Assert.Null);
        }

        // FR-005: without a choice, with AddForwarding or without it
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task UploadForwardingAsync_ByDefault_ItShould_UseForestryAI(bool addForwarding)
        {
            // Arrange
            AzureDataExplorerClientOptions options = _storage.CreateOptions();

            if (addForwarding)
            {
                options.AddForwarding();
            }

            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
            using MemoryStream document = new(Encoding.UTF8.GetBytes(Ended));

            // Act
            await client.UploadForwardingAsync(document);

            // Assert
            string line = _storage.Blobs.Single(blob => blob.Key.StartsWith("partial-load/", StringComparison.Ordinal)).Value.ReadLines()[0];
            Assert.Contains($"\"Id\":\"77523_{Contract}_253_1\"", line, StringComparison.Ordinal);
            Assert.Contains($"manifest/forestry-ai-forwarding/{Contract}-77523.json", _storage.Blobs.Keys);
        }

        #region User Story 4: StanForD's identification, with only the keys its documentation names (T014)

        // US4-1, SC-001: no load key is used again on any of the samples' machines, so the counts are the same
        [AllForwardingTheory]
        [InlineData("in order")]
        [InlineData("reversed")]
        [InlineData("shuffled")]
        public async Task UploadForwardingAsync_WithStanForD_ItShould_StoreEachOnce(string order)
        {
            // Arrange
            string[] documents = Order(order);

            // Act
            foreach (string document in documents)
            {
                await UploadAsync(MaskedSamples.ReadText(document), UseStanForD);
            }

            // Assert
            Assert.Equal(MaskedSamples.PartialLoads, Count("partial-load/"));
            Assert.Equal(MaskedSamples.ObjectEnds, Count("object-end/"));
        }

        // US4-1, FR-006, data-model.md: machine, load and partial load; machine and object. Nothing else, and no fingerprint
        [Fact]
        public void StanForD_ItShould_IdentifyByTheDocumentationsKeysOnly()
        {
            // Arrange
            TelemetryIdentification identification = ForwardingIdentification.StanForD.CreateIdentification();

            // Act
            TelemetryIdentity load = identification.Identify(CreatePartialLoad())!;
            TelemetryIdentity end = identification.Identify(CreateObjectEnd())!;

            // Assert
            Assert.Equal(["M"], load.Scope);
            Assert.Equal(load.Scope, end.Scope);
            Assert.Equal(("12_2", "end_3"), (load.Key, end.Key));
            Assert.Null(load.Fingerprint);
            Assert.Null(end.Fingerprint);
        }

        // US4-1, FR-006: one choice sets the Id and the manifest
        [Fact]
        public async Task UseIdentification_StanForD_ItShould_SetTheIdsAndTheManifest()
        {
            // Arrange
            const string MachineKey = "4919617V-166N7VDT-X4693H15-W376S758-336";

            // Act
            await UploadAsync(Ended, UseStanForD);

            // Assert
            Assert.Contains($"\"Id\":\"{MachineKey}_253_1\"", Line("partial-load/"), StringComparison.Ordinal);
            Assert.Contains($"\"Id\":\"{MachineKey}_605952\"", Line("object-end/"), StringComparison.Ordinal);
            Assert.Equal(
                ManifestNames.Create("stanford-forwarding", [MachineKey]),
                Assert.Single(_storage.Blobs.Keys, name => name.StartsWith("manifest/", StringComparison.Ordinal)));
        }

        // R6: this machine's load keys are dates and times of 18 digits, and still share one manifest
        [Fact]
        public async Task UploadForwardingAsync_WithStanForD_WhenLoadKeysAreDates_ItShould_KeepOneManifest()
        {
            // Arrange
            string longKeys = File.ReadAllText(MaskedSamples.Forwarding.Single(path => path.EndsWith("2026-02-20-1331.fpr.xml", StringComparison.Ordinal)));

            // Act
            UploadResult result = await UploadAsync(longKeys, UseStanForD);

            // Assert
            Assert.Equal(4, Assert.Single(result.Manifests).Added);
        }

        // The known limit (spec, User Story 4): some machines give every object the key 1. The end of the next object, on
        // another contract, is taken for a copy, while its load, under a new key, is stored
        [Fact]
        public async Task UploadForwardingAsync_WithStanForD_WhenTheNextObjectHasTheSameKey_ItShould_LoseItsEnd()
        {
            // Arrange
            await UploadAsync(Ended, UseStanForD);
            string next = Later(Replace(Replace(Ended, $"<ContractNumber>{Contract}<", "<ContractNumber>10000001<"), "<LoadKey>253<", "<LoadKey>254<"));

            // Act
            UploadResult result = await UploadAsync(next, UseStanForD);

            // Assert
            Assert.Equal(typeof(PartialLoad), Assert.Single(result.Blobs).TelemetryType);
            Assert.Equal(1, result.Copies[typeof(ObjectEnd)]);
        }

        // The same two documents with the default: nothing is lost
        [Fact]
        public async Task UploadForwardingAsync_WhenTheNextObjectHasTheSameKey_ItShould_StoreItsEnd()
        {
            // Arrange
            await UploadAsync(Ended);
            string next = Later(Replace(Replace(Ended, $"<ContractNumber>{Contract}<", "<ContractNumber>10000001<"), "<LoadKey>253<", "<LoadKey>254<"));

            // Act
            UploadResult result = await UploadAsync(next);

            // Assert
            Assert.Equal([typeof(ObjectEnd), typeof(PartialLoad)], result.Blobs.Select(blob => blob.TelemetryType).OrderBy(type => type.Name));
        }

        // The machine key is missing: no identity, and UploadOptions.InvalidIdentity decides
        [Fact]
        public void StanForD_WhenTheMachineKeyIsMissing_ItShould_GiveNoIdentity()
        {
            // Arrange
            TelemetryIdentification identification = ForwardingIdentification.StanForD.CreateIdentification();
            PartialLoad load = CreatePartialLoad();
            ObjectEnd end = CreateObjectEnd();
            load.MachineKey = end.MachineKey = string.Empty;

            // Act
            TelemetryIdentity?[] identities = [identification.Identify(load), identification.Identify(end)];

            // Assert
            Assert.All(identities, Assert.Null);
        }

        private static void UseStanForD(UploadOptions forwarding) => forwarding.UseIdentification(ForwardingIdentification.StanForD);

        #endregion

        /// <summary>
        /// The 217 local documents, in one of the orders tested
        /// </summary>
        private static string[] Order(string order)
        {
            string[] documents = [.. MaskedSamples.AllForwarding];

            if (order is "reversed")
            {
                Array.Reverse(documents);
            }
            else if (order is "shuffled")
            {
                new Random(5).Shuffle(documents);
            }

            return documents;
        }

        private string Line(string folder) =>
            Assert.Single(_storage.Blobs, blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Value.ReadLines().Single();

        private static PartialLoad CreatePartialLoad() => new()
        {
            Id = string.Empty, MachineKey = "M", MachineUserID = "F7", OperationalContractNumber = "10000001",
            LoadKey = 12, PartialLoadKey = 2, ObjectKey = 3, LocationKey = 4, DeliveryKey = 5,
            UnloadingTime = new DateTimeOffset(2026, 12, 2, 10, 15, 0, TimeSpan.FromHours(1))
        };

        private static ObjectEnd CreateObjectEnd() => new()
        {
            Id = string.Empty, MachineKey = "M", MachineUserID = "F7", OperationalContractNumber = "10000001",
            ObjectKey = 3, EndDate = new DateTimeOffset(2026, 12, 2, 11, 15, 0, TimeSpan.FromHours(1))
        };

        /// <summary>
        /// The document as sent a day later, so its blobs would have other names
        /// </summary>
        private static string Later(string xml) =>
            Regex.Replace(xml, "<CreationDate>[^<]*<", "<CreationDate>2026-01-29T10:01:30+01:00<");

        /// <summary>
        /// Replaces text that must be there, so a changed sample fails the test rather than passing it
        /// </summary>
        private static string Replace(string xml, string text, string replacement)
        {
            Assert.Contains(text, xml, StringComparison.Ordinal);
            return xml.Replace(text, replacement, StringComparison.Ordinal);
        }

        private AzureDataExplorerClient CreateClient(Action<UploadOptions>? configure = null) =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions().AddForwarding(configure));

        private async Task<UploadResult> UploadAsync(string xml, Action<UploadOptions>? configure = null)
        {
            using MemoryStream document = new(Encoding.UTF8.GetBytes(xml));
            return (await CreateClient(configure).UploadForwardingAsync(document)).Value;
        }

        private int Count(string folder) =>
            _storage.Blobs.Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Sum(blob => blob.Value.ReadLines().Count());
    }
}
