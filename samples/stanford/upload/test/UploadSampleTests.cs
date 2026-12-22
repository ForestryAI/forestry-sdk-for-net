using System.Text.RegularExpressions;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.Samples.StanForD.Upload.Tests
{
    /// <summary>
    /// The upload sample, against Blob Storage in memory
    /// </summary>
    public sealed class UploadSampleTests
    {
        private readonly FakeBlobStorage _storage = new();

        private async Task<(int ExitCode, string Printed)> RunAsync(params string[] args)
        {
            using StringWriter printed = new();
            int exitCode = await UploadSample.RunAsync(args, printed, new FakeTokenProvider(), _storage.CreateOptions());
            return (exitCode, printed.ToString());
        }

        private Task<(int ExitCode, string Printed)> UploadAsync() =>
            RunAsync("--container", FakeBlobStorage.Container.ToString(), "--count", "1");

        [Fact]
        public async Task RunAsync_ItShould_UploadAndPrintEachBlob()
        {
            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotEmpty(_storage.Blobs);
            Assert.All(_storage.Blobs.Where(blob => !blob.Key.StartsWith("manifest/", StringComparison.Ordinal)), blob =>
                Assert.Contains($"Committed {blob.Key} ({blob.Value.ReadLines().Count})", printed, StringComparison.Ordinal));
            Assert.All(_storage.Blobs.Keys.Where(blob => blob.StartsWith("manifest/forestry-ai/", StringComparison.Ordinal)), manifest =>
                Assert.Contains($"Manifest {manifest}: ", printed, StringComparison.Ordinal));
        }

        /// <summary>
        /// Run again, every stem is a copy (ADX spec 003): nothing is committed, no blob is tried, and the copies are
        /// printed (T052)
        /// </summary>
        [Fact]
        public async Task RunAsync_WhenRunAgain_ItShould_CommitNothing()
        {
            // Arrange
            await UploadAsync();

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(0, exitCode);
            Assert.DoesNotContain("Committed", printed, StringComparison.Ordinal);
            Assert.Matches(@"Copies: (Log \d+, )?Stem \d+", printed);
            Assert.Contains(": 0 added, saved", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WithoutTheRole_ItShould_PrintTheRefusalAndExitWith1()
        {
            // Arrange
            // without the role every write is refused: the manifest's, then the blocks'
            _storage.Fail(BlobCall.PutBlob, 403, "AuthorizationPermissionMismatch");
            _storage.Fail(BlobCall.PutBlock, 403, "AuthorizationPermissionMismatch");

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("Storage Blob Data Contributor", printed, StringComparison.Ordinal);
            Assert.Empty(_storage.Blobs);
        }

        [Fact]
        public async Task RunAsync_WhenNothingAnswers_ItShould_ExitWith1()
        {
            // Arrange: e.g. a wrong account name
            _storage.Fail(BlobCall.PutBlock, 0, string.Empty);

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("Nothing committed", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WhenACommitIsRefused_ItShould_ExitWith1()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch");

            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("[403 AuthorizationPermissionMismatch]", printed, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_WithoutDocuments_ItShould_ExitWith1()
        {
            // Act
            (int exitCode, _) = await RunAsync("--container", FakeBlobStorage.Container.ToString(), "--contract", "00000000");

            // Assert
            Assert.Equal(1, exitCode);
        }

        /// <summary>
        /// ADX spec 004 (#228), T029, scenario 1 (R7): documents are sent in creation-time order, not by name. By name
        /// <c>...-1605-2</c> comes first, but it was created 40 seconds later
        /// </summary>
        [Fact]
        public async Task RunAsync_WhenNamesAndCreationTimesDisagree_ItShould_UploadInCreationTimeOrder()
        {
            // Arrange: two copies of a committed masked document, given other creation times
            string documents = Path.Combine(Path.GetTempPath(), $"forestry-upload-{Guid.NewGuid():N}");
            string folder = Path.Combine(documents, "03686400", "harvesting");
            Directory.CreateDirectory(folder);
            string source = File.ReadAllText(Path.Combine(HarvestingDocuments.DefaultFolder, "03686400", "harvesting", "2026-01-14-0725.hpr.xml"));
            File.WriteAllText(Path.Combine(folder, "2026-01-14-1605-2.hpr.xml"), Created(source, "2026-01-14T16:05:50+01:00"));
            File.WriteAllText(Path.Combine(folder, "2026-01-14-1605.hpr.xml"), Created(source, "2026-01-14T16:05:10+01:00"));

            try
            {
                // Act
                (int exitCode, string printed) = await RunAsync("--container", FakeBlobStorage.Container.ToString(), "--documents", documents);

                // Assert
                Assert.Equal(0, exitCode);
                Assert.Equal(["03686400/2026-01-14-1605.hpr.xml", "03686400/2026-01-14-1605-2.hpr.xml"], Documents(printed));
            }
            finally
            {
                Directory.Delete(documents, recursive: true);
            }

            static string Created(string document, string created) =>
                Regex.Replace(document, "<CreationDate>[^<]*</CreationDate>", $"<CreationDate>{created}</CreationDate>");
        }

        /// <summary>
        /// ADX spec 004 (#228), T029 (R4, R7): <c>--parallel 4</c> over the committed contracts uploads every document,
        /// with the same blobs, counts and per-document output as one at a time; each document's lines stay together
        /// </summary>
        [Fact]
        public async Task RunAsync_WithParallel_ItShould_UploadTheSameAsOneAtATime()
        {
            // Arrange: only the committed documents, one per contract; the whole contracts' .gz documents, on the
            // developer's machine only, would make this run take minutes
            string documents = Path.Combine(Path.GetTempPath(), $"forestry-upload-{Guid.NewGuid():N}");

            foreach (string committed in Directory.EnumerateFiles(HarvestingDocuments.DefaultFolder, "*.hpr.xml", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(documents, Path.GetRelativePath(HarvestingDocuments.DefaultFolder, committed));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(committed, copy);
            }

            UploadSampleTests sequential = new();
            int sequentialExit, exitCode;
            string sequentialPrinted, printed;

            try
            {
                (sequentialExit, sequentialPrinted) = await sequential.RunAsync(
                    "--container", FakeBlobStorage.Container.ToString(), "--count", "100", "--documents", documents);

                // Act
                (exitCode, printed) = await RunAsync(
                    "--container", FakeBlobStorage.Container.ToString(), "--count", "100", "--parallel", "4", "--documents", documents);
            }
            finally
            {
                Directory.Delete(documents, recursive: true);
            }

            // Assert
            Assert.Equal(0, sequentialExit);
            Assert.Equal(0, exitCode);
            Assert.True(Documents(printed).Count > 1, "more than one document was uploaded");
            Assert.Equal(sequential._storage.Blobs.Keys.Order(StringComparer.Ordinal), _storage.Blobs.Keys.Order(StringComparer.Ordinal));
            Assert.Equal(Blocks(sequentialPrinted, timings: false).Order(StringComparer.Ordinal), Blocks(printed, timings: false).Order(StringComparer.Ordinal));
            Assert.Equal(Totals(sequentialPrinted), Totals(printed));
        }

        /// <summary>
        /// ADX spec 004 (#229), T036, R5: each document's lines end with its timings, the total first, then every phase
        /// by name, in milliseconds
        /// </summary>
        [Fact]
        public async Task RunAsync_ItShould_PrintEachDocumentsTimings()
        {
            // Act
            (int exitCode, string printed) = await UploadAsync();

            // Assert
            Assert.Equal(0, exitCode);
            string timings = Assert.Single(Lines(printed), line => line.StartsWith("  Timings: ", StringComparison.Ordinal));
            Assert.Matches(@"^  Timings: \d+ ms in all; document wait \d+, identification contention \d+, identification load \d+, "
                + @"metric serialization \d+, metric uploads \d+, metric commit \d+, identification save \d+, identification release \d+$", timings);
            Assert.StartsWith("  Timings: ", Blocks(printed).Single().Split('\n')[^1], StringComparison.Ordinal);
        }

        /// <summary>
        /// ADX spec 004 (#228), T029: one document at a time unless <c>--parallel</c> says otherwise
        /// </summary>
        [Fact]
        public void DefaultParallel_ItShould_Be1()
        {
            Assert.Equal(1, UploadSample.DefaultParallel);
        }

        /// <summary>
        /// ADX spec 005, T017 (R8): <c>--message forwarding</c> uploads the Forwarding documents, and only those, oldest
        /// first by the creation time in each document
        /// </summary>
        [Fact]
        public async Task RunAsync_WithMessageForwarding_ItShould_UploadTheForwardingDocuments()
        {
            // Arrange
            using CommittedDocuments documents = new("*.hpr.xml", "*.fpr.xml");

            // Act
            (int exitCode, string printed) = await RunAsync(
                "--container", FakeBlobStorage.Container.ToString(), "--message", "forwarding", "--count", "100", "--documents", documents.Folder);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Equal(
                [
                    "03686400/2026-01-15-0740.fpr.xml", "03686401/2026-01-28-1001.fpr.xml", "03687424/2026-01-29-1755.fpr.xml",
                    "03700738/2026-02-19-0839-2.fpr.xml", "03700739/2026-02-20-1331.fpr.xml", "03690497/2026-04-13-0756.fpr.xml",
                ],
                Documents(printed));
            Assert.All(_storage.Blobs.Keys, blob => Assert.Matches("^(partial-load|object-end|manifest/forestry-ai-forwarding)/", blob));
            Assert.Equal(["ObjectEnd", "PartialLoad"], Totals(printed).Select(total => total.Split(':')[0]).Order(StringComparer.Ordinal));
        }

        /// <summary>
        /// ADX spec 005, T017 (R8): run again, every partial load and object end is a copy
        /// </summary>
        [Fact]
        public async Task RunAsync_WithMessageForwarding_WhenRunAgain_ItShould_CommitNothing()
        {
            // Arrange
            using CommittedDocuments documents = new("2026-01-28-1001.fpr.xml");
            string[] args = ["--container", FakeBlobStorage.Container.ToString(), "--message", "forwarding", "--documents", documents.Folder];
            await RunAsync(args);

            // Act
            (int exitCode, string printed) = await RunAsync(args);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.DoesNotContain("Committed", printed, StringComparison.Ordinal);
            Assert.Matches("Copies: (PartialLoad 1, ObjectEnd 1|ObjectEnd 1, PartialLoad 1)", printed);
        }

        /// <summary>
        /// ADX spec 005, T017 (R8): Harvesting unless <c>--message</c> says otherwise
        /// </summary>
        [Theory]
        [InlineData()]
        [InlineData("--message", "harvesting")]
        public async Task RunAsync_WithoutMessageForwarding_ItShould_UploadTheHarvestingDocuments(params string[] message)
        {
            // Arrange
            using CommittedDocuments documents = new("2026-01-14-0725.hpr.xml", "*.fpr.xml");

            // Act
            (int exitCode, string printed) = await RunAsync(
                ["--container", FakeBlobStorage.Container.ToString(), "--documents", documents.Folder, .. message]);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Equal(["03686400/2026-01-14-0725.hpr.xml"], Documents(printed));
        }

        /// <summary>
        /// ADX spec 005, T017 (R8): what is missing is named, so nobody looks for the wrong documents
        /// </summary>
        [Fact]
        public async Task RunAsync_WithMessageForwarding_WithoutDocuments_ItShould_SayWhichAreMissing()
        {
            // Arrange
            using CommittedDocuments documents = new("2026-01-14-0725.hpr.xml");

            // Act
            (int exitCode, string printed) = await RunAsync(
                "--container", FakeBlobStorage.Container.ToString(), "--message", "forwarding", "--documents", documents.Folder);

            // Assert
            Assert.Equal(1, exitCode);
            Assert.Contains("No masked Forwarding documents", printed, StringComparison.Ordinal);
        }

        /// <summary>
        /// A temporary folder with the committed masked documents of these names: the whole contracts' documents, on the
        /// developer's machine only, would change what the tests find
        /// </summary>
        private sealed class CommittedDocuments : IDisposable
        {
            public CommittedDocuments(params string[] names)
            {
                foreach (string committed in names.SelectMany(name => Directory.EnumerateFiles(HarvestingDocuments.DefaultFolder, name, SearchOption.AllDirectories)))
                {
                    string copy = Path.Combine(Folder, Path.GetRelativePath(HarvestingDocuments.DefaultFolder, committed));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    File.Copy(committed, copy);
                }
            }

            public string Folder { get; } = Path.Combine(Path.GetTempPath(), $"forestry-upload-{Guid.NewGuid():N}");

            public void Dispose() => Directory.Delete(Folder, recursive: true);
        }

        /// <summary>
        /// The documents in the order printed: the lines that are not indented and not totals
        /// </summary>
        private static List<string> Documents(string printed) =>
            [.. Lines(printed).Where(line => !line.StartsWith(' ') && line.Contains('/', StringComparison.Ordinal))];

        /// <summary>
        /// Each document's name with the indented lines under it, as one text; with <paramref name="timings"/> false,
        /// without the timings, which differ from run to run
        /// </summary>
        private static List<string> Blocks(string printed, bool timings = true)
        {
            List<string> blocks = [];

            foreach (string line in Lines(printed))
            {
                if (!timings && line.StartsWith("  Timings: ", StringComparison.Ordinal))
                {
                    continue;
                }

                if (line.StartsWith(' '))
                {
                    blocks[^1] += "\n" + line;
                }
                else if (line.Contains('/', StringComparison.Ordinal))
                {
                    blocks.Add(line);
                }
            }

            return blocks;
        }

        /// <summary>
        /// The totals printed at the end, e.g. <c>Stem: 6024 committed</c>
        /// </summary>
        private static List<string> Totals(string printed) => [.. Lines(printed).Where(line => line.EndsWith(" committed", StringComparison.Ordinal) && !line.StartsWith(' '))];

        private static string[] Lines(string printed) => printed.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        [Theory]
        [InlineData()]
        [InlineData("--container")]
        [InlineData("--container", "telemetries")]
        [InlineData("--container", "https://forestry.blob.test")]
        [InlineData("--container", "https://forestry.blob.test/telemetries?sig=secret")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--count", "0")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--parallel", "0")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--parallel", "many")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--message")]
        [InlineData("--container", "https://forestry.blob.test/telemetries", "--message", "quality")]
        [InlineData("--unknown", "1")]
        public async Task RunAsync_WithWrongOptions_ItShould_ExitWith2(params string[] args)
        {
            // Act
            (int exitCode, string printed) = await RunAsync(args);

            // Assert
            Assert.Equal(2, exitCode);
            Assert.Contains("Usage", printed, StringComparison.Ordinal);
            Assert.DoesNotContain("secret", printed, StringComparison.Ordinal);
        }
    }
}
