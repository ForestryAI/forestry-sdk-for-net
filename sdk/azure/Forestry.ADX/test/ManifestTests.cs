using System.ClientModel;
using System.Text;
using System.Text.Json;
using Forestry.ADX.Tests.Fixtures;
using Forestry.Serialization;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003: manifests' names and schema (T014, T015), User Story 1 (#210), a copy is not stored again
    /// (T016-T018), and User Story 2 (#211), a reused key keeps its stem (T025)
    /// </summary>
    /// <remarks>
    /// The User Story 1 tests are shells written before the review gate (T019, C6): they fail until T020-T023. They use
    /// <see cref="TestIdentification"/>: a reading is identified by its source, contract and sequence, its parts follow
    /// it, and the manifest of contract A is <see cref="ManifestA"/>.
    /// </remarks>
    public class ManifestTests
    {
        /// <summary>
        /// The manifest of <see cref="TestDocuments"/>' readings of contract A
        /// </summary>
        private const string ManifestA = "manifest/test/M7-A.json";

        private static readonly DateTimeOffset Later = TestDocuments.Created.AddHours(1);

        private static readonly DateTimeOffset Latest = TestDocuments.Created.AddHours(2);

        private readonly FakeBlobStorage _storage = new();
        /// <summary>
        /// R4's example
        /// </summary>
        private const string Example = """
            {"version":1,"identification":"forestry-ai","scope":["03687424","14136"],"keys":{"139323":["15:322:430"],"139324":["16:288:550"]}}
            """;

        /// <summary>
        /// T014, R5: R5's example, every character outside a-z A-Z 0-9 . escaped as its UTF-8 bytes
        /// </summary>
        [Fact]
        public void Create_ItShould_EscapeEveryOtherCharacter()
        {
            // Act
            string name = ManifestNames.Create("forestry-ai", ["03687424", "Skördare 7/B"]);

            // Assert
            Assert.Equal("manifest/forestry-ai/03687424-Sk=C3=B6rdare=207=2FB.json", name);
        }

        /// <summary>
        /// T014, R5: the joiner and the escape character are escaped themselves, so two scopes never share a name
        /// </summary>
        [Theory]
        [InlineData("-", "=2D")]
        [InlineData("=", "=3D")]
        [InlineData("a.B9", "a.B9")]
        [InlineData("🌲", "=F0=9F=8C=B2")]
        public void EscapePart_ItShould_KeepOnlyLettersDigitsAndDots(string part, string escaped)
        {
            // Act
            string actual = ManifestNames.EscapePart(part);

            // Assert
            Assert.Equal(escaped, actual);
        }

        /// <summary>
        /// T014, R5: scopes spec 001's mapping would merge get names of their own
        /// </summary>
        [Fact]
        public void Create_ForScopesThatLookAlike_ItShould_GiveEachItsOwnName()
        {
            // Act
            string[] names =
            [
                ManifestNames.Create("forestry-ai", ["Skördare 7/B"]),
                ManifestNames.Create("forestry-ai", ["Skordare-7-B"]),
                ManifestNames.Create("forestry-ai", ["Skordare", "7", "B"]),
                ManifestNames.Create("forestry-ai", ["Skordare-7", "B"]),
            ];

            // Assert
            Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
        }

        /// <summary>
        /// T014: an identification's name is a folder of a-z, 0-9 and - only
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("Forestry")]
        [InlineData("forestry/ai")]
        [InlineData("forestry_ai")]
        public void Create_WithAnIdentificationNameNotAllowed_ItShould_Throw(string identification)
        {
            // Act
            void Create() => ManifestNames.Create(identification, ["A"]);

            // Assert
            Assert.Throws<InvalidOperationException>(Create);
        }

        /// <summary>
        /// T015, R4: R4's example reads and writes back as it was
        /// </summary>
        [Fact]
        public void ReadAndWrite_ItShould_RoundTripR4sExample()
        {
            // Act
            Manifest manifest = Manifest.Read(Encoding.UTF8.GetBytes(Example), "example");
            string written = Encoding.UTF8.GetString(manifest.Write());

            // Assert
            Assert.Equal("forestry-ai", manifest.Identification);
            Assert.Equal(["03687424", "14136"], manifest.Scope);
            Assert.Equal(["15:322:430"], manifest.Find("139323"));
            Assert.Null(manifest.Find("139325"));
            Assert.Equal(Example, written);
        }

        /// <summary>
        /// T015, R4: a key gains a fingerprint after a wipe, a listed one is not added twice, and a key without
        /// fingerprints is written as []
        /// </summary>
        [Fact]
        public void Add_ItShould_ListKeysAndFingerprints()
        {
            // Arrange
            Manifest manifest = Manifest.Read(Encoding.UTF8.GetBytes(Example), "example");

            // Act
            bool reused = manifest.Add("139323", "3:251:370");
            bool again = manifest.Add("139323", "15:322:430");
            bool added = manifest.Add("139325", null);
            using JsonDocument written = JsonDocument.Parse(manifest.Write());

            // Assert
            Assert.Equal((false, false, true), (reused, again, added));
            Assert.Equal(["15:322:430", "3:251:370"], manifest.Find("139323"));
            Assert.Equal(JsonValueKind.Array, written.RootElement.GetProperty("keys").GetProperty("139325").ValueKind);
            Assert.Equal(0, written.RootElement.GetProperty("keys").GetProperty("139325").GetArrayLength());
            Assert.Equal(3, manifest.Count);
        }

        /// <summary>
        /// T015, R4: a new manifest writes the scope as written, and keys compare as written
        /// </summary>
        [Fact]
        public void NewManifest_ItShould_KeepScopeAndKeysAsWritten()
        {
            // Arrange
            Manifest manifest = new("stanford", ["M-7", "1"]);

            // Act
            manifest.Add("0139323", null);
            Manifest read = Manifest.Read(manifest.Write(), "new");

            // Assert
            Assert.Equal(["M-7", "1"], read.Scope);
            Assert.NotNull(read.Find("0139323"));
            Assert.Null(read.Find("139323"));
        }

        /// <summary>
        /// T015, R4 edge case: a manifest of a newer version fails, naming the version and the manifest
        /// </summary>
        [Fact]
        public void Read_ANewerVersion_ItShould_ThrowNamingIt()
        {
            // Arrange
            byte[] json = Encoding.UTF8.GetBytes(Example.Replace("\"version\":1", "\"version\":2", StringComparison.Ordinal));

            // Act
            void Read() => Manifest.Read(json, "manifest/forestry-ai/A.json");

            // Assert
            InvalidDataException error = Assert.Throws<InvalidDataException>(Read);
            Assert.Contains("version 2", error.Message, StringComparison.Ordinal);
            Assert.Contains("manifest/forestry-ai/A.json", error.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T015: anything else than a manifest fails as unreadable, naming it
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("{\"version\":1}")]
        [InlineData("{\"version\":1,\"identification\":\"x\",\"scope\":[],\"keys\":[]}")]
        public void Read_SomethingElse_ItShould_ThrowInvalidData(string content)
        {
            // Act
            void Read() => Manifest.Read(Encoding.UTF8.GetBytes(content), "manifest/x/A.json");

            // Assert
            InvalidDataException error = Assert.Throws<InvalidDataException>(Read);
            Assert.Contains("manifest/x/A.json", error.Message, StringComparison.Ordinal);
        }

        #region User Story 1, T016: copies are left out and counted

        /// <summary>
        /// T016, scenario 1: a later document repeating readings stores only its new readings and their parts; the
        /// repeated ones are counted in <see cref="UploadResult.Copies"/> by type
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenALaterDocumentRepeatsReadings_ItShould_LeaveOutAndCountTheCopies()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(10, parts: 2));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(11, parts: 2, firstSequence: 5, created: Later));

            // Assert
            Assert.Equal([11, 12, 13, 14, 15], Sequences("reading/", result));
            Assert.Equal([11, 11, 12, 12, 13, 13, 14, 14, 15, 15], Sequences("part/", result));
            Assert.Equal(6, result.Copies[typeof(TestReading)]);
            Assert.Equal(12, result.Copies[typeof(TestPart)]);
        }

        /// <summary>
        /// T016, scenario 2: the same documents in any order store each reading and part once
        /// </summary>
        [Theory]
        [InlineData(0, 1, 2)]
        [InlineData(2, 1, 0)]
        [InlineData(1, 2, 0)]
        public async Task UploadAsync_InAnyOrder_ItShould_StoreEachReadingOnce(int first, int second, int third)
        {
            // Arrange
            byte[][] documents =
            [
                TestDocuments.Create(10, parts: 1),
                TestDocuments.Create(10, parts: 1, firstSequence: 6, created: Later),
                TestDocuments.Create(10, parts: 1, firstSequence: 11, created: Latest),
            ];

            // Act
            foreach (int index in (int[])[first, second, third])
            {
                await UploadAsync(documents[index]);
            }

            // Assert
            Assert.Equal(Enumerable.Range(1, 20).Select(sequence => (long)sequence), StoredSequences("reading/").Order());
            Assert.Equal(Enumerable.Range(1, 20).Select(sequence => (long)sequence), StoredSequences("part/").Order());
        }

        /// <summary>
        /// T016, scenario 3: a document of copies only commits no blob, and counts every reading and part
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentHoldsOnlyCopies_ItShould_CommitNoBlob()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(10, parts: 2));
            int commits = _storage.Count(BlobCall.PutBlockList);

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(10, parts: 2, created: Later));

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Equal(commits, _storage.Count(BlobCall.PutBlockList));
            Assert.Equal(10, result.Copies[typeof(TestReading)]);
            Assert.Equal(20, result.Copies[typeof(TestPart)]);
        }

        /// <summary>
        /// T016, scenario 4: a document uploaded twice stores nothing the second time and leaves the manifest's content
        /// as it was
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentIsUploadedTwice_ItShould_StoreNothingAndKeepTheManifest()
        {
            // Arrange
            byte[] document = TestDocuments.Create(10, parts: 2);
            await UploadAsync(document);
            byte[] manifest = _storage.Blobs[ManifestA].Content;
            int commits = _storage.Count(BlobCall.PutBlockList);

            // Act
            UploadResult result = await UploadAsync(document);

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Equal(commits, _storage.Count(BlobCall.PutBlockList));
            Assert.Equal(manifest, _storage.Blobs[ManifestA].Content);
            Assert.Equal(0, Assert.Single(result.Manifests).Added);
        }

        /// <summary>
        /// T016, data model: a reading repeated inside one document is stored once, with its parts once
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentRepeatsAReading_ItShould_StoreItOnce()
        {
            // Arrange
            byte[] document = Concatenate(TestDocuments.Create(3, parts: 1), TestDocuments.Create(3, parts: 1));

            // Act
            UploadResult result = await UploadAsync(document);

            // Assert
            Assert.Equal([1, 2, 3], Sequences("reading/", result));
            Assert.Equal([1, 2, 3], Sequences("part/", result));
            Assert.Equal(3, result.Copies[typeof(TestReading)]);
            Assert.Equal(3, result.Copies[typeof(TestPart)]);
        }

        /// <summary>
        /// T016, R2: a reading without parts is the first of its key and decides alone
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenReadingsHaveNoParts_ItShould_DecideOnTheReading()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(10));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(12, created: Later));

            // Assert
            Assert.Equal([11, 12], Sequences("reading/", result));
            Assert.Equal(10, result.Copies[typeof(TestReading)]);
        }

        /// <summary>
        /// T016, R1: without an identification an upload is spec 001's: every telemetry stored, no manifest touched
        /// </summary>
        [Fact]
        public async Task UploadAsync_WithoutAnIdentification_ItShould_TouchNoManifest()
        {
            // Arrange
            await UploadWithoutIdentificationAsync(TestDocuments.Create(10, parts: 1));

            // Act
            UploadResult result = await UploadWithoutIdentificationAsync(TestDocuments.Create(10, parts: 1, created: Later));

            // Assert
            Assert.Equal(10, Sequences("reading/", result).Count);
            Assert.DoesNotContain(_storage.Calls, call => call.Blob.StartsWith(ManifestNames.Folder, StringComparison.Ordinal));
            Assert.Empty(result.Copies);
            Assert.Empty(result.Manifests);
        }

        #endregion

        #region User Story 1, T017: the first telemetry of a key decides; nothing is held

        /// <summary>
        /// T017, R2: parts pass on as they come: a part's block is put before its reading completes
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_PassPartsOnBeforeTheirReadingCompletes()
        {
            // Arrange
            int partBlocksAtFirstReading = -1;
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(telemetry =>
            {
                if (telemetry is TestReading && partBlocksAtFirstReading < 0)
                {
                    partBlocksAtFirstReading = _storage.Calls.Count(call => call.Call == BlobCall.PutBlock && call.Blob.StartsWith("part/", StringComparison.Ordinal));
                }
            }));
            UploadOptions options = CreateUploadOptions(new TestIdentification(), () => deserialize);
            options.BlockSize = 1;

            // Act
            await CreateClient().UploadAsync(TestDocuments.AsStream(TestDocuments.Create(3, parts: 2)), options);

            // Assert
            Assert.True(partBlocksAtFirstReading > 0, "no part was put before its reading completed: parts were held");
        }

        /// <summary>
        /// T017, R2, edge case: a key is recorded only when its reading completes; parts of a reading that never comes
        /// are stored with <see cref="IdentityReaction.Set"/> and <see cref="IdentityReaction.Ignore"/> (they passed on
        /// already), and their key is not recorded
        /// </summary>
        [Theory]
        [InlineData(IdentityReaction.Set)]
        [InlineData(IdentityReaction.Ignore)]
        public async Task UploadAsync_WhenAReadingNeverComes_ItShould_KeepItsPartsAndNotRecordItsKey(IdentityReaction invalidIdentity)
        {
            // Arrange
            byte[] document = TestDocuments.Create(2, parts: 1, orphanParts: 2);

            // Act
            UploadResult result = await UploadAsync(document, configure: options => options.InvalidIdentity = invalidIdentity);

            // Assert
            Assert.Equal([1, 2, 3, 3], Sequences("part/", result));
            using JsonDocument manifest = _storage.ReadJson(ManifestA)!;
            Assert.Equal(["1", "2"], manifest.RootElement.GetProperty("keys").EnumerateObject().Select(key => key.Name));
        }

        /// <summary>
        /// T017, R10: an open key at the end fails the upload by default, nothing committed and the manifest not saved
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAReadingNeverComes_ItShould_FailByDefault()
        {
            // Arrange
            byte[] document = TestDocuments.Create(2, parts: 1, orphanParts: 2);

            // Act
            Task Upload() => UploadAsync(document);

            // Assert
            await Assert.ThrowsAsync<InvalidDataException>(Upload);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
            Assert.False(_storage.IsLeased(ManifestA));
            Assert.Equal(0, _storage.ReadJson(ManifestA)?.RootElement.GetProperty("keys").EnumerateObject().Count() ?? 0);
        }

        /// <summary>
        /// T017, FR-010: a telemetry the identification cannot place fails the upload by default
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenATelemetryCannotBePlaced_ItShould_FailByDefault()
        {
            // Act
            Task Upload() => UploadAsync(TestDocuments.Create(5, parts: 1), identification: new UnplaceableIdentification(3));

            // Assert
            await Assert.ThrowsAsync<InvalidDataException>(Upload);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// T017, FR-010: with <see cref="IdentityReaction.Ignore"/> an unplaceable telemetry is left out and counted in
        /// <see cref="UploadResult.Ignored"/>; with <see cref="IdentityReaction.Set"/> it is stored
        /// </summary>
        [Theory]
        [InlineData(IdentityReaction.Ignore, new long[] { 1, 2, 4, 5 })]
        [InlineData(IdentityReaction.Set, new long[] { 1, 2, 3, 4, 5 })]
        public async Task UploadAsync_WhenATelemetryCannotBePlaced_ItShould_ReactAsInvalidIdentitySays(IdentityReaction invalidIdentity, long[] stored)
        {
            // Act
            UploadResult result = await UploadAsync(
                TestDocuments.Create(5, parts: 1),
                identification: new UnplaceableIdentification(3),
                configure: options => options.InvalidIdentity = invalidIdentity);

            // Assert
            Assert.Equal(stored, Sequences("reading/", result));
            Assert.Equal(stored, Sequences("part/", result));
            long expected = invalidIdentity == IdentityReaction.Ignore ? 1 : 0;
            Assert.Equal(expected, result.Ignored.GetValueOrDefault(typeof(TestReading)));
            Assert.Equal(expected, result.Ignored.GetValueOrDefault(typeof(TestPart)));
        }

        /// <summary>
        /// T017, R1: a telemetry the blob definition ignores never reaches the identification
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheBlobDefinitionIgnoresATelemetry_ItShould_NotIdentifyIt()
        {
            // Arrange
            TestIdentification identification = new();
            UploadOptions options = CreateUploadOptions(identification, () =>
            {
                DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.Telemetries.Add<TestNote>();
                return deserialize;
            });

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(4, parts: 1, notes: 3), options);

            // Assert
            Assert.Equal(8, identification.Calls);
            Assert.Equal(3, result.Ignored[typeof(TestNote)]);
        }

        #endregion

        #region User Story 1, T018: the manifest's calls, its lease and the result

        /// <summary>
        /// T018: a missing manifest is created empty with <c>If-None-Match: *</c> before it is leased
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheManifestIsMissing_ItShould_CreateItEmptyFirst()
        {
            // Act
            await UploadAsync(TestDocuments.Create(3));

            // Assert
            RecordedCall[] calls = [.. _storage.Calls.Where(call => call.Blob == ManifestA)];
            Assert.Equal(BlobCall.PutBlob, calls[0].Call);
            Assert.Equal("*", calls[0].Headers["If-None-Match"]);
            Assert.Contains(calls, call => call.Call == BlobCall.Lease && call.Headers["x-ms-lease-action"] == "acquire");
        }

        /// <summary>
        /// T018: a manifest another upload created is used as it is: the refused create (409 <c>BlobAlreadyExists</c>)
        /// is fine
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheManifestExists_ItShould_AddToIt()
        {
            // Arrange
            Manifest earlier = new("test", ["M7", "A"]);
            earlier.Add("1", "0.5:0");
            _storage.Seed(ManifestA, earlier.Write());

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3));

            // Assert
            Assert.Equal([2, 3], Sequences("reading/", result));
            using JsonDocument manifest = _storage.ReadJson(ManifestA)!;
            Assert.Equal(["1", "2", "3"], manifest.RootElement.GetProperty("keys").EnumerateObject().Select(key => key.Name));
        }

        /// <summary>
        /// T018, R6: one lease per scope, taken by the scope's first telemetry and held while the document is read
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_LeaseTheManifestOnceAtItsScopesFirstTelemetry()
        {
            // Arrange
            List<bool> leased = [];
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(_ => leased.Add(_storage.IsLeased(ManifestA))));
            UploadOptions options = CreateUploadOptions(new TestIdentification(), () => deserialize);

            // Act
            await CreateClient().UploadAsync(TestDocuments.AsStream(TestDocuments.Create(5, parts: 1)), options);

            // Assert
            Assert.All(leased.Skip(1), Assert.True);
            Assert.Single(_storage.Calls, call => call.Blob == ManifestA && call.Call == BlobCall.Lease && call.Headers["x-ms-lease-action"] == "acquire");
        }

        /// <summary>
        /// T018, R7: the manifest is saved with its lease id after every commit, then released
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_SaveTheManifestAfterEveryCommitThenReleaseIt()
        {
            // Act
            await UploadAsync(TestDocuments.Create(5, parts: 1));

            // Assert
            List<RecordedCall> calls = [.. _storage.Calls];
            int lastCommit = calls.FindLastIndex(call => call.Call == BlobCall.PutBlockList);
            int save = calls.FindLastIndex(call => call.Blob == ManifestA && call.Call == BlobCall.PutBlob);
            int release = calls.FindLastIndex(call => call.Blob == ManifestA && call.Call == BlobCall.Lease && call.Headers["x-ms-lease-action"] == "release");
            Assert.True(lastCommit < save && save < release, $"commit {lastCommit}, save {save}, release {release}");
            Assert.True(calls[save].Headers.ContainsKey("x-ms-lease-id"));
            Assert.False(_storage.IsLeased(ManifestA));
            using JsonDocument manifest = _storage.ReadJson(ManifestA)!;
            Assert.Equal(5, manifest.RootElement.GetProperty("keys").EnumerateObject().Count());
        }

        /// <summary>
        /// T018, R9: the result names each manifest with the keys added and whether it was saved
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_ListTheManifestsInTheResult()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(4));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(6, created: Later));

            // Assert
            UploadedManifest manifest = Assert.Single(result.Manifests);
            Assert.Equal((ManifestA, 2L, true), (manifest.Name, manifest.Added, manifest.Saved));
        }

        /// <summary>
        /// T047, User Story 6 scenario 1: copies and ignored telemetries are counted apart, by type, side by side
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_CountCopiesBesideIgnored()
        {
            // Arrange
            UploadOptions options = CreateUploadOptions(new TestIdentification(), () =>
            {
                DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
                deserialize.Telemetries.Add<TestNote>();
                return deserialize;
            });
            await UploadAsync(TestDocuments.Create(4, parts: 1, notes: 3), options);

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(6, parts: 1, notes: 3, created: Later), options);

            // Assert
            Assert.Equal(
                new Dictionary<Type, long> { [typeof(TestReading)] = 4, [typeof(TestPart)] = 4 },
                result.Copies.ToDictionary());
            Assert.Equal(new Dictionary<Type, long> { [typeof(TestNote)] = 3 }, result.Ignored.ToDictionary());
            UploadedManifest manifest = Assert.Single(result.Manifests);
            Assert.Equal((ManifestA, 2L, true), (manifest.Name, manifest.Added, manifest.Saved));
        }

        /// <summary>
        /// T018: a document of two scopes holds both manifests to its end and saves both
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentHasTwoScopes_ItShould_HoldBothManifestsToTheEnd()
        {
            // Arrange
            const string ManifestB = "manifest/test/M7-B.json";
            (bool A, bool B) atLastTelemetry = default;
            DeserializeOptions deserialize = TestDocuments.CreateDeserializeOptions();
            deserialize.AsyncObservers.Add(() => new CallbackObserver(_ => atLastTelemetry = (_storage.IsLeased(ManifestA), _storage.IsLeased(ManifestB))));
            UploadOptions options = CreateUploadOptions(new TestIdentification(), () => deserialize);

            // Act
            UploadResult result = (await CreateClient().UploadAsync(TestDocuments.AsStream(TestDocuments.Create(6, contracts: ["A", "B"])), options)).Value;

            // Assert
            Assert.Equal((true, true), atLastTelemetry);
            Assert.Equal([ManifestA, ManifestB], result.Manifests.Select(manifest => manifest.Name));
            Assert.All(result.Manifests, manifest => Assert.True(manifest.Saved));
        }

        /// <summary>
        /// T018, FR-009: scopes are compared as written: contracts <c>a</c> and <c>A</c> have manifests of their own
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_CompareScopesAsWritten()
        {
            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(4, contracts: ["A", "a"]));

            // Assert
            Assert.Equal([ManifestA, "manifest/test/M7-a.json"], result.Manifests.Select(manifest => manifest.Name));
            Assert.Equal(4, Sequences("reading/", result).Count);
        }

        /// <summary>
        /// T018, R8: a manifest over <see cref="UploadOptions.MaxManifestSize"/> fails the upload, naming it, nothing
        /// committed
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAManifestIsTooLarge_ItShould_FailNamingIt()
        {
            // Arrange
            Manifest large = new("test", ["M7", "A"]);

            for (int key = 1000; key < 1100; key++)
            {
                large.Add(key.ToString(System.Globalization.CultureInfo.InvariantCulture), "0.5:0");
            }

            _storage.Seed(ManifestA, large.Write());

            // Act
            Task Upload() => UploadAsync(TestDocuments.Create(3), configure: options => options.MaxManifestSize = 1024);

            // Assert
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(Upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
            Assert.False(_storage.IsLeased(ManifestA));
        }

        #endregion

        #region User Story 2, T025: a reused key keeps its stem

        /// <summary>
        /// T025, scenario 1: a listed key with another fingerprint, a likely wipe, is stored with its parts by default
        /// (<see cref="IdentityReaction.Set"/>), and the manifest lists both fingerprints for the key
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAListedKeyComesWithAnotherFingerprint_ItShould_StoreItAndListBothFingerprints()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(3, parts: 2));

            // Act
            UploadResult result = await UploadAsync(TestDocuments.Create(3, parts: 2, value: 0.7m, created: Later));

            // Assert
            Assert.Equal([1, 2, 3], Sequences("reading/", result));
            Assert.Equal([1, 1, 2, 2, 3, 3], Sequences("part/", result));
            Assert.Empty(result.Copies);
            Assert.Equal(0, Assert.Single(result.Manifests).Added);
            Assert.Equal(["0.5:1", "0.7:1"], ListedFingerprints("1"));
        }

        /// <summary>
        /// T025, data model: a key recorded earlier in the same upload counts as listed: its reuse with another fingerprint
        /// is a likely wipe too, and stored
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenADocumentReusesItsOwnKey_ItShould_StoreBoth()
        {
            // Arrange
            byte[] document = Concatenate(TestDocuments.Create(2, parts: 1), TestDocuments.Create(2, parts: 1, value: 0.7m));

            // Act
            UploadResult result = await UploadAsync(document);

            // Assert
            Assert.Equal([1, 1, 2, 2], Sequences("reading/", result));
            Assert.Equal([1, 1, 2, 2], Sequences("part/", result));
            Assert.Equal(["0.5:1", "0.7:1"], ListedFingerprints("1"));
        }

        /// <summary>
        /// T025, scenario 3: without a fingerprint a listed key is a copy, whatever its values
        /// </summary>
        [Fact]
        public async Task UploadAsync_WithoutFingerprints_ItShould_TakeAListedKeyForACopy()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(3, parts: 1), new TestIdentification { WithFingerprint = false });

            // Act
            UploadResult result = await UploadAsync(
                TestDocuments.Create(3, parts: 1, value: 0.7m, created: Later), new TestIdentification { WithFingerprint = false });

            // Assert
            Assert.Empty(result.Blobs);
            Assert.Equal(3, result.Copies[typeof(TestReading)]);
            Assert.Equal(3, result.Copies[typeof(TestPart)]);
            Assert.Empty(ListedFingerprints("1"));
        }

        /// <summary>
        /// T025, scenario 4: with <see cref="IdentityReaction.Ignore"/> a likely wipe's reading and parts are left out
        /// and counted in <see cref="UploadResult.Ignored"/>, not in <see cref="UploadResult.Copies"/>; the manifest keeps
        /// its fingerprints, and new keys are still stored
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAFingerprintMismatchIsIgnored_ItShould_LeaveItOut()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(3, parts: 2));

            // Act
            UploadResult result = await UploadAsync(
                TestDocuments.Create(4, parts: 2, value: 0.7m, created: Later),
                configure: options => options.FingerprintMismatch = IdentityReaction.Ignore);

            // Assert
            Assert.Equal([4], Sequences("reading/", result));
            Assert.Equal([4, 4], Sequences("part/", result));
            Assert.Equal(3, result.Ignored[typeof(TestReading)]);
            Assert.Equal(6, result.Ignored[typeof(TestPart)]);
            Assert.Empty(result.Copies);
            Assert.Equal(["0.5:1"], ListedFingerprints("1"));
            Assert.Equal(["0.7:1"], ListedFingerprints("4"));
        }

        /// <summary>
        /// T025, scenario 4: with <see cref="IdentityReaction.Fail"/> a likely wipe fails the upload, naming the manifest
        /// and the key; nothing committed, the manifest as it was and released
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenAFingerprintMismatchFails_ItShould_CommitNothing()
        {
            // Arrange
            await UploadAsync(TestDocuments.Create(3, parts: 2));
            byte[] manifest = _storage.Blobs[ManifestA].Content;
            int commits = _storage.Count(BlobCall.PutBlockList);

            // Act
            Task Upload() => UploadAsync(
                TestDocuments.Create(3, parts: 2, firstSequence: 2, value: 0.7m, created: Later),
                configure: options => options.FingerprintMismatch = IdentityReaction.Fail);

            // Assert
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(Upload);
            Assert.Contains(ManifestA, error.Message, StringComparison.Ordinal);
            Assert.Contains("'2'", error.Message, StringComparison.Ordinal);
            Assert.Equal(commits, _storage.Count(BlobCall.PutBlockList));
            Assert.Equal(manifest, _storage.Blobs[ManifestA].Content);
            Assert.False(_storage.IsLeased(ManifestA));
        }

        #endregion

        /// <summary>
        /// The fingerprints <see cref="ManifestA"/> lists for a key, as stored
        /// </summary>
        private List<string> ListedFingerprints(string key)
        {
            using JsonDocument manifest = _storage.ReadJson(ManifestA)!;
            return [.. manifest.RootElement.GetProperty("keys").GetProperty(key).EnumerateArray().Select(fingerprint => fingerprint.GetString()!)];
        }

        private AzureDataExplorerClient CreateClient() =>
            new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

        private static UploadOptions CreateUploadOptions(TelemetryIdentification? identification, Func<DeserializeOptions>? createDeserializeOptions = null)
        {
            UploadOptions options = TestDocuments.CreateUploadOptions(createDeserializeOptions);
            options.CreateIdentification = identification is null ? null : () => identification;
            return options;
        }

        /// <summary>
        /// Uploads a document with <see cref="TestIdentification"/>, unless another or none is given
        /// </summary>
        private Task<UploadResult> UploadAsync(byte[] document, TelemetryIdentification? identification = null, Action<UploadOptions>? configure = null)
        {
            UploadOptions options = CreateUploadOptions(identification ?? new TestIdentification());
            configure?.Invoke(options);
            return UploadAsync(document, options);
        }

        /// <summary>
        /// Uploads a document without an identification: spec 001's upload
        /// </summary>
        private Task<UploadResult> UploadWithoutIdentificationAsync(byte[] document) =>
            UploadAsync(document, CreateUploadOptions(identification: null));

        private async Task<UploadResult> UploadAsync(byte[] document, UploadOptions options)
        {
            using Stream stream = TestDocuments.AsStream(document);
            ClientResult<UploadResult> result = await CreateClient().UploadAsync(stream, options);
            return result.Value;
        }

        /// <summary>
        /// The sequences of the telemetries an upload committed under a folder, in the order stored
        /// </summary>
        private List<long> Sequences(string folder, UploadResult result) =>
        [
            .. result.Blobs
                .Where(blob => blob.Name.StartsWith(folder, StringComparison.Ordinal) && blob.ResponseType == UploadResponseType.Committed)
                .SelectMany(blob => _storage.Blobs[blob.Name].ReadLines())
                .Select(ReadSequence)
                .Order()
        ];

        /// <summary>
        /// The sequences of every telemetry stored under a folder, by any upload
        /// </summary>
        private IEnumerable<long> StoredSequences(string folder) =>
            _storage.Blobs
                .Where(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal))
                .SelectMany(blob => blob.Value.ReadLines())
                .Select(ReadSequence);

        private static long ReadSequence(string line)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            return json.RootElement.GetProperty(nameof(TestReading.Sequence)).GetInt64();
        }

        /// <summary>
        /// One document of the readings of several, in order
        /// </summary>
        private static byte[] Concatenate(params byte[][] documents)
        {
            StringBuilder xml = new("<Readings>");

            foreach (byte[] document in documents)
            {
                string text = Encoding.UTF8.GetString(document);
                xml.Append(text["<Readings>".Length..^"</Readings>".Length]);
            }

            return Encoding.UTF8.GetBytes(xml.Append("</Readings>").ToString());
        }

        /// <summary>
        /// <see cref="TestIdentification"/>, except that the reading of one sequence and its parts cannot be placed
        /// </summary>
        private sealed class UnplaceableIdentification(long sequence) : TelemetryIdentification
        {
            private readonly TestIdentification _identification = new();

            public override string Name => _identification.Name;

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                TestReading reading when reading.Sequence == sequence => null,
                TestPart part when part.Sequence == sequence => null,
                _ => _identification.Identify(telemetry)
            };
        }
    }
}
