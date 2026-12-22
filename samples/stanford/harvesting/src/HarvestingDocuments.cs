using System.IO.Compression;
using System.Text;

namespace Forestry.Samples.StanForD
{
    /// <summary>
    /// Finds and opens the masked Harvesting documents, and the Forwarding ones for the upload sample; shared by the samples reading them
    /// </summary>
    internal static class HarvestingDocuments
    {
        /// <summary>
        /// The repository's masked documents, <c>samples/stanford/documents</c>
        /// </summary>
        public static string DefaultFolder => Path.Combine(FindRepository() ?? string.Empty, "samples", "stanford", "documents");

        /// <summary>
        /// The masked Harvesting documents, <c>&lt;documents&gt;/&lt;contract&gt;/harvesting/*</c> (no deeper), oldest
        /// first by the creation time each document holds, then by name; documents without one come last (ADX spec 004,
        /// R7: names and creation times can disagree, as <c>...-1605-2</c> and <c>...-1605</c>). A plain document with a
        /// <c>.gz</c> twin is read once, from the <c>.gz</c>
        /// </summary>
        public static List<(string Name, string Path)> Find(string documents, string? contract) =>
            Find(documents, contract, "harvesting", ".hpr");

        /// <summary>
        /// The masked Forwarding documents, <c>&lt;documents&gt;/&lt;contract&gt;/forwarding/*</c>, found and ordered as
        /// <see cref="Find(string, string?)"/> does (ADX spec 005, R8)
        /// </summary>
        public static List<(string Name, string Path)> FindForwarding(string documents, string? contract) =>
            Find(documents, contract, "forwarding", ".fpr");

        private static List<(string Name, string Path)> Find(string documents, string? contract, string message, string extension)
        {
            if (!Directory.Exists(documents))
            {
                return [];
            }

            IEnumerable<string> contracts = contract is null
                ? Directory.EnumerateDirectories(documents)
                : Directory.Exists(Path.Combine(documents, contract)) ? [Path.Combine(documents, contract)] : [];

            return
            [
                .. contracts
                    .Select(folder => (Contract: Path.GetFileName(folder), Folder: Path.Combine(folder, message)))
                    .Where(folder => Directory.Exists(folder.Folder))
                    .SelectMany(folder => Directory.EnumerateFiles(folder.Folder)
                        .Where(path => HasExtension(path, extension))
                        .Where(path => !HasGzipTwin(path))
                        .Select(path => (Name: $"{folder.Contract}/{Path.GetFileName(path)}", Path: path)))
                    .Select(file => (file.Name, file.Path, DocumentScope.Read(file.Path).Created))
                    .OrderBy(file => file.Created is null)
                    .ThenBy(file => file.Created?.UtcDateTime)
                    .ThenBy(file => Path.GetFileName(file.Path), StringComparer.Ordinal)
                    .ThenBy(file => file.Name, StringComparer.Ordinal)
                    .Select(file => (file.Name, file.Path)),
            ];
        }

        private static bool HasExtension(string path, string extension) =>
            path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(extension + ".xml", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(extension + ".gz", StringComparison.OrdinalIgnoreCase);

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
        /// Opens a document, decompressed when it is a <c>.gz</c>
        /// </summary>
        public static Stream Open(string path)
        {
            FileStream file = File.OpenRead(path);
            return path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
        }

        /// <summary>
        /// A document's text, decompressed when it is a <c>.gz</c>
        /// </summary>
        public static string ReadText(string path)
        {
            using StreamReader reader = new(Open(path), Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// The repository's root, above the running assembly or the current folder, or null outside it
        /// </summary>
        public static string? FindRepository()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            {
                for (DirectoryInfo? folder = new(start); folder is not null; folder = folder.Parent)
                {
                    if (Directory.Exists(Path.Combine(folder.FullName, "samples")) && Directory.Exists(Path.Combine(folder.FullName, "sdk")))
                    {
                        return folder.FullName;
                    }
                }
            }

            return null;
        }
    }
}
