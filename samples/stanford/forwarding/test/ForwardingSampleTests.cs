using System.Text.Json;
using Xunit;

namespace Forestry.Samples.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 4: the Forwarding sample prints what lies at each landing in the masked documents and
    /// what is missing, copies removed, and writes the metrics as JSON Lines, copies included (tasks.md T054, US4-1,
    /// contracts/forwarding-sample.md)
    /// </summary>
    /// <remarks>
    /// Most tests read the committed documents only, copied to a temporary folder: a developer's machine can hold more.
    /// Every folder is deleted when its test ends.
    /// </remarks>
    public sealed class ForwardingSampleTests
    {
        private const int LocalDocuments = 217;

        private const string Finished = "03686401/forwarding/2026-01-28-1001.fpr.xml";

        private const string Named = "03690497/forwarding/2026-04-13-0756.fpr.xml";

        private static (int ExitCode, string Printed) Run(params string[] args)
        {
            using StringWriter printed = new() { NewLine = "\n" };
            int exitCode = ForwardingSample.Run(args, printed);
            return (exitCode, printed.ToString());
        }

        private static (int ExitCode, string Printed) Run(Checkout checkout) =>
            Run("--documents", checkout.Documents, "--output", checkout.Output);

        private static List<JsonElement> Lines(string folder, string file) =>
            [.. File.ReadAllLines(Path.Combine(folder, file)).Where(line => line.Length > 0).Select(line => JsonDocument.Parse(line).RootElement.Clone())];

        /// <summary>
        /// The printed text without the lines naming the files, which differ per machine
        /// </summary>
        private static string WithoutFiles(string printed) => printed[..printed.IndexOf("\nWritten, copies included:", StringComparison.Ordinal)];

        // T054 - US4-1, SC-008: all that a newcomer sees on a clean checkout: Expected/checkout.txt is the text to review
        [Fact]
        public void CommittedDocuments_ItShould_PrintEachLandingAndWhatIsMissing()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();

            // Act
            (int exitCode, string printed) = Run(checkout);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Equal(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Expected", "checkout.txt")).ReplaceLineEndings("\n"), WithoutFiles(printed));
        }

        // T054 - contract: the whole contracts, on the developer's machine: 5,755 partial loads are 371, in 242 trips
        [LocalSamplesFact(LocalDocuments)]
        public void LocalDocuments_ItShould_PrintTheTotals()
        {
            // Arrange
            using Checkout output = Checkout.Create();

            // Act
            (int exitCode, string printed) = Run("--output", output.Output);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Equal(
                ["documents read 217", "partial loads read 5,755", "partial loads without copies 371", "trips 242", "landings 6"],
                printed[printed.IndexOf("\nTotal\n", StringComparison.Ordinal)..].Split('\n').Skip(2).Take(5).Select(line => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries))));
            Assert.Equal(5755, Lines(output.Output, "partial-loads.jsonl").Count);
        }

        // T054 - US4-1: the files keep the copies, as a client would send them; the printed text does not
        [Fact]
        public void RepeatedDocument_ItShould_BeWrittenTwiceAndCountedOnce()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();
            string once = Run(checkout).Printed;
            checkout.Copy(Named, "03690497/forwarding/2026-04-13-0800.fpr.xml", text => text);

            // Act
            string twice = Run(checkout).Printed;

            // Assert
            Assert.Equal(9, Lines(checkout.Output, "partial-loads.jsonl").Count);
            Assert.Contains("partial loads without copies        8", twice, StringComparison.Ordinal);
            Assert.Equal(once[..once.IndexOf("\nTotal\n", StringComparison.Ordinal)], twice[..twice.IndexOf("\nTotal\n", StringComparison.Ordinal)]);
        }

        // T054 - contract, edge case: a later document leaves out the landing's name: the latest one that is not empty
        [Fact]
        public void LandingWithoutItsNameInTheLastDocument_ItShould_KeepTheLatestName()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();
            checkout.Copy(Named, "03690497/forwarding/2026-04-13-0900.fpr.xml", text => Replace(Replace(text,
                "<CreationDate>2026-04-13T07:56:26", "<CreationDate>2026-04-13T09:00:00"),
                "<LocationName>Location 2</LocationName>", "<LocationName>New name</LocationName>"));
            checkout.Copy(Named, "03690497/forwarding/2026-04-13-1000.fpr.xml", text => Replace(Replace(text,
                "<CreationDate>2026-04-13T07:56:26", "<CreationDate>2026-04-13T10:00:00"),
                "<LocationName>Location 2</LocationName>", "<LocationName></LocationName>"));

            // Act
            string printed = Run(checkout).Printed;

            // Assert
            Assert.Contains("Contract 03690497, landing New name\n", printed, StringComparison.Ordinal);
            Assert.DoesNotContain("Location 2", printed, StringComparison.Ordinal);
        }

        // T054 - R52: the same machine and object key on two contracts give two ends with one Id: both are kept
        [Fact]
        public void SameObjectKeyOnTwoContracts_ItShould_KeepBothEnds()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();
            checkout.Copy(Finished, "00000001/forwarding/2026-01-30-1200.fpr.xml", text => Replace(Replace(text,
                "<ContractNumber>03686401</ContractNumber>", "<ContractNumber>00000001</ContractNumber>"),
                "<EndDate>2026-01-28T10:01:30+01:00</EndDate>", "<EndDate>2026-01-30T12:00:00+01:00</EndDate>"));

            // Act
            string printed = Run(checkout).Printed;

            // Assert
            List<JsonElement> ends = Lines(checkout.Output, "object-ends.jsonl");
            Assert.Equal(2, ends.Count);
            Assert.Single(ends.Select(end => end.EnumerateObject().First(member => member.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)).Value.GetString()).Distinct());
            Assert.Contains("forwarding:      finished 2026-01-28 09:01\n", printed, StringComparison.Ordinal);
            Assert.Contains("forwarding:      finished 2026-01-30 11:00\n", printed, StringComparison.Ordinal);
        }

        // T054 - S0: a partial load without a volume is not 0: the sum says that it lacks one
        [Fact]
        public void PartialLoadWithoutVolume_ItShould_BeSaidUnderTheSum()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();
            checkout.Change(Named, text => System.Text.RegularExpressions.Regex.Replace(text, @"<LoadVolume\b[^>]*>[^<]*</LoadVolume>", string.Empty));

            // Act
            string printed = Run(checkout).Printed;

            // Assert
            Assert.Contains("volume of 1 partial load, not in the sums", printed, StringComparison.Ordinal);
            Assert.Matches(@"020-XQD +Destination 14 +- +1 ", printed);
        }

        // T054 - contract: --contract limits the run to one masked contract's documents
        [Fact]
        public void OneContract_ItShould_PrintOnlyItsLandings()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();

            // Act
            (int exitCode, string printed) = Run("--documents", checkout.Documents, "--output", checkout.Output, "--contract", "03700739");

            // Assert
            Assert.Equal(0, exitCode);
            Assert.Equal(["Contract 03700739, landing 1"], printed.Split('\n').Where(line => line.StartsWith("Contract ", StringComparison.Ordinal)));
        }

        // T054 - contract: exit code 1, naming the document that cannot be read, and no landing printed from half the data
        [Theory]
        [InlineData("<MachineKey>74B0DEFF-FDD0-4F22-8320-9617EF75E745</MachineKey>", "")]
        [InlineData("</ForwardedProduction>", "")]
        public void DocumentThatCannotBeRead_ItShould_ExitWith1NamingIt(string written, string replacement)
        {
            // Arrange
            using Checkout checkout = Checkout.Create();
            checkout.Change(Named, text => Replace(text, written, replacement));

            // Act
            (int exitCode, string printed) = Run(checkout);

            // Assert
            Assert.Equal(1, exitCode);
            Assert.StartsWith($"{Named} cannot be read: ", printed, StringComparison.Ordinal);
            Assert.DoesNotContain("landing", printed, StringComparison.Ordinal);
        }

        // T054 - contract: exit code 1 when no document is found, 2 for an option it does not know
        [Fact]
        public void NothingToRead_ItShould_SaySo()
        {
            // Arrange
            using Checkout checkout = Checkout.Create();

            // Act
            (int unknownContract, string noDocuments) = Run("--documents", checkout.Documents, "--output", checkout.Output, "--contract", "99999999");
            (int unknownOption, string usage) = Run("--landing", "1");

            // Assert
            Assert.Equal((1, 2), (unknownContract, unknownOption));
            Assert.Contains("99999999", noDocuments, StringComparison.Ordinal);
            Assert.Contains("--landing", usage, StringComparison.Ordinal);
        }

        /// <summary>
        /// Replaces <paramref name="written"/>, which must be there, so that a test cannot pass on an unchanged document
        /// </summary>
        private static string Replace(string text, string written, string replacement)
        {
            Assert.Contains(written, text, StringComparison.Ordinal);
            return text.Replace(written, replacement, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The committed Forwarding documents, as a clean checkout has them, in a temporary folder deleted when disposed
    /// </summary>
    internal sealed class Checkout : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "forestry-forwarding-" + Guid.NewGuid().ToString("N"));

        private Checkout()
        {
            Directory.CreateDirectory(Output);

            foreach (string document in Directory.EnumerateFiles(Samples, "*.fpr.xml", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(Documents, Path.GetRelativePath(Samples, document));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(document, copy);
            }
        }

        public static Checkout Create() => new();

        /// <summary>
        /// The repository's masked samples, <c>samples/stanford/documents</c>, found above the test assembly
        /// </summary>
        public static string Samples
        {
            get
            {
                for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
                {
                    string samples = Path.Combine(folder.FullName, "samples", "stanford", "documents");

                    if (Directory.Exists(samples))
                    {
                        return samples;
                    }
                }

                throw new InvalidOperationException("The masked samples were not found above the test assembly.");
            }
        }

        public string Documents => Path.Combine(_folder, "documents");

        public string Output => Path.Combine(_folder, "out");

        public void Change(string document, Func<string, string> change) => Copy(document, document, change);

        public void Copy(string document, string to, Func<string, string> change)
        {
            string text = File.ReadAllText(Path.Combine(Documents, document));
            string target = Path.Combine(Documents, to);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, change(text));
        }

        public void Dispose() => Directory.Delete(_folder, recursive: true);
    }

    /// <summary>
    /// Skipped where the compressed whole contracts are not there, as in CI
    /// </summary>
    internal sealed class LocalSamplesFactAttribute : FactAttribute
    {
        public LocalSamplesFactAttribute(int documents)
        {
            int compressed = Directory.EnumerateFiles(Checkout.Samples, "*.fpr.gz", SearchOption.AllDirectories).Count();

            if (compressed < documents)
            {
                Skip = $"samples/stanford/documents holds {compressed} compressed Forwarding documents, not the {documents} local ones.";
            }
        }
    }
}
