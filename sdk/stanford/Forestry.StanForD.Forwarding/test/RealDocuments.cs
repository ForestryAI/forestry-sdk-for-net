using System.IO.Compression;
using System.Text;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// Real-shaped Forwarding documents for end-to-end tests (A4; spec 004, T040): a local
    /// folder of real documents when one is named, otherwise the repository's masked samples
    /// </summary>
    /// <remarks>
    /// <para>
    /// Real documents hold personal data and are never committed. When the environment variable
    /// <c>STANFORD_FPR_FOLDER</c> names a folder, its <c>*.fpr</c>, <c>*.fpr.xml</c> and <c>*.fpr.gz</c> files
    /// are read; nothing deeper.
    /// </para>
    /// <para>
    /// Otherwise the masked samples are read, <c>samples/stanford/documents/&lt;contract&gt;/forwarding/</c>,
    /// found by walking up from the test assembly, so the tests also run in CI. Only the plain XML
    /// samples are committed; on the developer's machine the compressed whole contracts are there too, and a
    /// plain XML with a <c>.gz</c> twin of the same name is read once, from the <c>.gz</c>.
    /// </para>
    /// </remarks>
    public static class RealDocuments
    {
        /// <summary>
        /// The environment variable naming the folder of real documents
        /// </summary>
        public const string FolderVariable = "STANFORD_FPR_FOLDER";

        /// <summary>
        /// The folder of real documents, or null when not set or missing
        /// </summary>
        public static string? Folder =>
            Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } folder && Directory.Exists(folder) ? folder : null;

        /// <summary>
        /// The repository's masked samples, <c>samples/stanford/documents</c>, or null when not found
        /// </summary>
        public static string? SamplesFolder { get; } = FindSamples();

        /// <summary>
        /// Every Forwarding document of <see cref="Folder"/>, or of <see cref="SamplesFolder"/> without it
        /// </summary>
        public static IEnumerable<(string Name, string Xml)> Read() => Read(Folder, SamplesFolder);

        /// <summary>
        /// Every Forwarding document of <paramref name="folder"/> when given, by file name; otherwise of
        /// <paramref name="samples"/>' contracts, by <c>&lt;contract&gt;/&lt;file&gt;</c>; as text
        /// </summary>
        public static IEnumerable<(string Name, string Xml)> Read(string? folder, string? samples)
        {
            foreach ((string name, string path) in Files(folder, samples))
            {
                if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
                {
                    using GZipStream gzip = new(File.OpenRead(path), CompressionMode.Decompress);
                    using StreamReader reader = new(gzip, Encoding.UTF8);
                    yield return (name, reader.ReadToEnd());
                }
                else
                {
                    yield return (name, File.ReadAllText(path, Encoding.UTF8));
                }
            }
        }

        /// <summary>
        /// Whether there is any document to read: the folder's or the samples'
        /// </summary>
        public static bool Any() => Files(Folder, SamplesFolder).Any();

        private static IEnumerable<(string Name, string Path)> Files(string? folder, string? samples)
        {
            if (folder is not null)
            {
                return Forwarding(folder).Select(path => (Path.GetFileName(path), path));
            }

            if (samples is null || !Directory.Exists(samples))
            {
                return [];
            }

            return Directory.EnumerateDirectories(samples)
                .Order(StringComparer.Ordinal)
                .Select(contract => (Contract: Path.GetFileName(contract), Folder: Path.Combine(contract, "forwarding")))
                .Where(contract => Directory.Exists(contract.Folder))
                .SelectMany(contract => Forwarding(contract.Folder)
                    .Where(path => !HasGzipTwin(path))
                    .Select(path => ($"{contract.Contract}/{Path.GetFileName(path)}", path)));
        }

        /// <summary>
        /// The Forwarding documents directly in <paramref name="folder"/>, by name
        /// </summary>
        private static IEnumerable<string> Forwarding(string folder) =>
            Directory.EnumerateFiles(folder)
                .Where(path => path.EndsWith(".fpr", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".fpr.xml", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".fpr.gz", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal);

        /// <summary>
        /// Whether a plain document has a compressed twin: <c>x.fpr.xml</c> or <c>x.fpr</c> beside <c>x.fpr.gz</c>
        /// </summary>
        private static bool HasGzipTwin(string path)
        {
            if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string stem = path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;
            return File.Exists(stem + ".gz");
        }

        /// <summary>
        /// The nearest folder above the test assembly holding <c>samples/</c> and <c>sdk/</c>, and in it
        /// <c>samples/stanford/documents</c>
        /// </summary>
        private static string? FindSamples()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, "samples")) && Directory.Exists(Path.Combine(folder.FullName, "sdk")))
                {
                    string documents = Path.Combine(folder.FullName, "samples", "stanford", "documents");
                    return Directory.Exists(documents) ? documents : null;
                }
            }

            return null;
        }
    }
}
