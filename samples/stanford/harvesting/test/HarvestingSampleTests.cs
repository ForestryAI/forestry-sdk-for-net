using System.Text.Json;
using Forestry.StanForD;
using Xunit;

namespace Forestry.Samples.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 3 (#155): the Harvesting sample reads the masked Harvesting documents and
    /// writes stems and logs as JSON Lines, up to a cap, a whole stem or nothing (tasks.md T028, US3-1 to US3-4,
    /// FR-019, FR-020, research R19, contracts/harvesting-sample.md)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C6). They compile once US3 adds
    /// <c>HarvestingSample.Run(string[] args, TextWriter output)</c>, the sample's entry, which
    /// <c>Program.cs</c> calls with the console, and <c>HarvestingSample.DefaultCap</c>. The samples are the
    /// committed ones in CI (plain XML) and, on the developer's machine, the compressed whole contracts too.
    /// Every output goes to a <see cref="TemporaryFolder"/>, deleted when the test ends.
    /// </remarks>
    public sealed class HarvestingSampleTests
    {
        /// <summary>
        /// Run the sample with <paramref name="args"/>, writing into <paramref name="output"/>: its exit code,
        /// what it printed, and the stem and log lines it wrote
        /// </summary>
        private static (int ExitCode, string Printed, List<JsonElement> Stems, List<JsonElement> Logs) Run(string output, params string[] args)
        {
            using StringWriter printed = new();
            int exitCode = HarvestingSample.Run([.. args, "--output", output], printed);
            return (exitCode, printed.ToString(), Lines(Path.Combine(output, "stems.jsonl")), Lines(Path.Combine(output, "logs.jsonl")));
        }

        private static List<JsonElement> Lines(string file) =>
            File.Exists(file)
                ? [.. File.ReadAllLines(file).Where(line => line.Length > 0).Select(line => JsonDocument.Parse(line).RootElement.Clone())]
                : [];

        /// <summary>
        /// A member of a written telemetry, whatever the JSON naming
        /// </summary>
        private static string Member(JsonElement telemetry, string name) =>
            telemetry.EnumerateObject().First(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value.ToString();

        // T028 - US3-1, FR-019: stems.jsonl and logs.jsonl, together at most the cap, and something written
        [Fact]
        public void Run_WithACap_ItShould_WriteStemsAndLogsUpToTheCap()
        {
            // Arrange
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            (int exitCode, _, List<JsonElement> stems, List<JsonElement> logs) = Run(output.Path, "--cap", "100");

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotEmpty(stems);
            Assert.NotEmpty(logs);
            Assert.InRange(stems.Count + logs.Count, 1, 100);
        }

        // T028 - US3-2, R19: a whole stem or nothing: every log's stem is written, and every written stem has all
        // its logs, as many as a run with a larger cap writes for it
        [Fact]
        public void Run_WithACap_ItShould_StopAtAStemBoundary()
        {
            // Arrange
            using TemporaryFolder small = TemporaryFolder.Create();   // deleted when the test ends
            using TemporaryFolder large = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            (_, _, List<JsonElement> stems, List<JsonElement> logs) = Run(small.Path, "--cap", "100");
            (_, _, _, List<JsonElement> allLogs) = Run(large.Path, "--cap", "1000");

            // Assert
            HashSet<string> stemIds = [.. stems.Select(stem => Member(stem, "Id"))];
            Assert.All(logs, log => Assert.Contains(Member(log, "Id")[..Member(log, "Id").LastIndexOf(Identification.Delimiter)], stemIds));

            foreach (string stemId in stemIds)
            {
                Assert.Equal(
                    allLogs.Count(log => Member(log, "Id").StartsWith(stemId + Identification.Delimiter, StringComparison.Ordinal)),
                    logs.Count(log => Member(log, "Id").StartsWith(stemId + Identification.Delimiter, StringComparison.Ordinal)));
            }
        }

        // T028 - US3-2: a cap too small for the first stem and its logs writes nothing, and says the cap stopped it
        [Fact]
        public void Run_WithACapBelowTheFirstStem_ItShould_WriteNothing()
        {
            // Arrange
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            (int exitCode, string printed, List<JsonElement> stems, List<JsonElement> logs) = Run(output.Path, "--cap", "1");

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Empty(stems);
            Assert.Empty(logs);
            Assert.Contains("cap", printed, StringComparison.OrdinalIgnoreCase);
        }

        // T028 - US3-3: --contract limits the run to one masked contract's documents
        [Fact]
        public void Run_ForOneContract_ItShould_WriteOnlyItsStems()
        {
            // Arrange
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends
            string contract = Path.GetFileName(Directory.GetDirectories(Documents()).Order(StringComparer.Ordinal)
                .First(folder => Directory.Exists(Path.Combine(folder, "harvesting"))));

            // Act
            (int exitCode, _, List<JsonElement> stems, _) = Run(output.Path, "--cap", "100", "--contract", contract);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotEmpty(stems);
            Assert.All(stems, stem => Assert.Equal(contract, Member(stem, "OperationalContractNumber")));
        }

        // T028 - US3-1, contract: it prints the documents read, the stems and logs written, and the files
        [Fact]
        public void Run_WithACap_ItShould_PrintItsCounts()
        {
            // Arrange
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            (_, string printed, List<JsonElement> stems, List<JsonElement> logs) = Run(output.Path, "--cap", "100");

            // Assert
            Assert.Contains($"{stems.Count} stems", printed, StringComparison.Ordinal);
            Assert.Contains($"{logs.Count} logs", printed, StringComparison.Ordinal);
            Assert.Contains("stems.jsonl", printed, StringComparison.Ordinal);
            Assert.Contains("logs.jsonl", printed, StringComparison.Ordinal);
        }

        // T028 - contract: exit code 1 when no masked Harvesting document is found, an unknown contract too
        [Fact]
        public void Run_WithoutDocuments_ItShould_ExitWith1()
        {
            // Arrange
            using TemporaryFolder documents = TemporaryFolder.Create();   // empty; deleted when the test ends
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            (int empty, _, _, _) = Run(output.Path, "--documents", documents.Path);
            (int unknown, _, _, _) = Run(output.Path, "--contract", "00000000");

            // Assert
            Assert.Equal(1, empty);
            Assert.Equal(1, unknown);
        }

        // T028 - US3-1, R19: the default cap is 10,000 telemetries
        [Fact]
        public void DefaultCap_ItShould_Be10000()
        {
            // Assert
            Assert.Equal(10_000, HarvestingSample.DefaultCap);
        }

        /// <summary>
        /// The repository's masked samples, <c>samples/stanford/documents</c>, found above the test assembly
        /// </summary>
        private static string Documents()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, "samples")) && Directory.Exists(Path.Combine(folder.FullName, "sdk")))
                {
                    return Path.Combine(folder.FullName, "samples", "stanford", "documents");
                }
            }

            throw new InvalidOperationException("The repository's root was not found above the test assembly.");
        }
    }

    /// <summary>
    /// A new, empty folder under the system's temporary folder for one test, deleted with everything in it when
    /// disposed: tests create it with <c>using</c>, so it is gone when the test ends, passed or failed
    /// </summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        /// <summary>
        /// A new, empty folder, deleted when the returned value is disposed
        /// </summary>
        public static TemporaryFolder Create() => new(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "forestry-harvesting-" + Guid.NewGuid().ToString("N")));

        private TemporaryFolder(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
