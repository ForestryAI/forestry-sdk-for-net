using System.IO.Compression;
using System.Text;

namespace Forestry.Samples.StanForD
{
    /// <summary>
    /// Finds and opens the masked Harvesting documents; shared by the samples reading them
    /// </summary>
    internal static class HarvestingDocuments
    {
        /// <summary>
        /// The repository's masked documents, <c>samples/stanford/documents</c>
        /// </summary>
        public static string DefaultFolder => Path.Combine(FindRepository() ?? string.Empty, "samples", "stanford", "documents");

        /// <summary>
        /// The masked Harvesting documents, <c>&lt;documents&gt;/&lt;contract&gt;/harvesting/*</c> (no deeper), oldest
        /// first by their names (creation times); a plain document with a <c>.gz</c> twin is read once, from the
        /// <c>.gz</c>
        /// </summary>
        public static List<(string Name, string Path)> Find(string documents, string? contract)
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
                    .Select(folder => (Contract: Path.GetFileName(folder), Folder: Path.Combine(folder, "harvesting")))
                    .Where(folder => Directory.Exists(folder.Folder))
                    .SelectMany(folder => Directory.EnumerateFiles(folder.Folder)
                        .Where(IsHarvesting)
                        .Where(path => !HasGzipTwin(path))
                        .Select(path => (Name: $"{folder.Contract}/{Path.GetFileName(path)}", Path: path)))
                    .OrderBy(file => Path.GetFileName(file.Path), StringComparer.Ordinal)
                    .ThenBy(file => file.Name, StringComparer.Ordinal),
            ];
        }

        private static bool IsHarvesting(string path) =>
            path.EndsWith(".hpr", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".hpr.xml", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".hpr.gz", StringComparison.OrdinalIgnoreCase);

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
