using System.IO.Compression;
using Xunit;

namespace Forestry.ADX.StanForD.Tests.Fixtures
{
    /// <summary>
    /// The repository's masked StanForD samples: the committed smallest document of each contract, and the local whole
    /// contracts kept outside git
    /// </summary>
    public static class MaskedSamples
    {
        /// <summary>
        /// The masked contract measured on a real cluster: 20 documents, 6,024 stems, 16,659 logs (spec 001, T062)
        /// </summary>
        public const string Contract = "03687424";

        public const int ContractStems = 6024;

        public const int ContractLogs = 16659;

        private static readonly string Documents = Find();

        /// <summary>
        /// The committed Harvesting documents, one per contract, by path
        /// </summary>
        public static IReadOnlyList<string> Harvesting { get; } =
            [.. Directory.EnumerateFiles(Documents, "*.hpr.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        /// <summary>
        /// The committed document of <see cref="Contract"/>: 704 stems and 2,619 logs
        /// </summary>
        public static string ContractSample { get; } = Harvesting.Single(path => path.Contains(Contract, StringComparison.Ordinal));

        /// <summary>
        /// <see cref="Contract"/>'s local documents, compressed, oldest first; empty where they are not
        /// </summary>
        public static IReadOnlyList<string> ContractDocuments { get; } =
            [.. Directory.EnumerateFiles(Path.Combine(Documents, Contract, "harvesting"), "*.hpr.gz").Order(StringComparer.Ordinal)];

        /// <summary>
        /// The committed Forwarding documents, one per contract, by path (ADX spec 005)
        /// </summary>
        public static IReadOnlyList<string> Forwarding { get; } =
            [.. Directory.EnumerateFiles(Documents, "*.fpr.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        /// <summary>
        /// Every contract's local Forwarding documents, compressed, by path; empty where they are not
        /// </summary>
        public static IReadOnlyList<string> AllForwarding { get; } =
            [.. Directory.EnumerateFiles(Documents, "*.fpr.gz", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        /// <summary>
        /// What <see cref="AllForwarding"/> holds: 217 documents, 371 different partial loads and 5 object ends
        /// </summary>
        public const int ForwardingDocuments = 217;

        public const int PartialLoads = 371;

        public const int ObjectEnds = 5;

        /// <summary>
        /// Opens a document, decompressing a <c>.gz</c>
        /// </summary>
        public static Stream Open(string path) =>
            path.EndsWith(".gz", StringComparison.Ordinal)
                ? new GZipStream(File.OpenRead(path), CompressionMode.Decompress)
                : File.OpenRead(path);

        /// <summary>
        /// A document's text
        /// </summary>
        public static string ReadText(string path)
        {
            using StreamReader reader = new(Open(path));
            return reader.ReadToEnd();
        }

        private static string Find()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                string documents = Path.Combine(folder.FullName, "samples", "stanford", "documents");

                if (Directory.Exists(documents))
                {
                    return documents;
                }
            }

            throw new DirectoryNotFoundException("samples/stanford/documents is not above the test assembly");
        }
    }

    /// <summary>
    /// A test over <see cref="MaskedSamples.Contract"/>'s 20 local documents: skipped unless the developer's machine has them
    /// </summary>
    public sealed class ContractDocumentsFactAttribute : FactAttribute
    {
        public ContractDocumentsFactAttribute()
        {
            if (MaskedSamples.ContractDocuments.Count < 20)
            {
                Skip = $"samples/stanford/documents/{MaskedSamples.Contract}/harvesting holds {MaskedSamples.ContractDocuments.Count} compressed documents, not the 20 local ones.";
            }
        }
    }

    /// <inheritdoc cref="ContractDocumentsFactAttribute"/>
    public sealed class ContractDocumentsTheoryAttribute : TheoryAttribute
    {
        public ContractDocumentsTheoryAttribute()
        {
            if (MaskedSamples.ContractDocuments.Count < 20)
            {
                Skip = $"samples/stanford/documents/{MaskedSamples.Contract}/harvesting holds {MaskedSamples.ContractDocuments.Count} compressed documents, not the 20 local ones.";
            }
        }
    }

    /// <summary>
    /// A test over <see cref="MaskedSamples.AllForwarding"/>: skipped unless the developer's machine has them
    /// </summary>
    public sealed class AllForwardingTheoryAttribute : TheoryAttribute
    {
        public AllForwardingTheoryAttribute()
        {
            if (MaskedSamples.AllForwarding.Count < MaskedSamples.ForwardingDocuments)
            {
                Skip = $"samples/stanford/documents holds {MaskedSamples.AllForwarding.Count} compressed Forwarding documents, not the {MaskedSamples.ForwardingDocuments} local ones.";
            }
        }
    }

    /// <summary>
    /// A clock that never moves: an upload of a large document outlasting a 15 s lease would otherwise lose it, before
    /// User Story 3 renews leases
    /// </summary>
    public sealed class FrozenTime : TimeProvider
    {
        private readonly DateTimeOffset _now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
