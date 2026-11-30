using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// What a masking run did: documents masked, refused, and every file reported (skipped or refused), by
    /// its path in the staging folder and the reason, never a value
    /// </summary>
    public sealed record MaskingSummary(int Masked, IReadOnlyList<string> Reported)
    {
        /// <summary>
        /// Documents refused: an element or attribute without a rule, no creation date, or not loading
        /// </summary>
        public int Refused { get; init; }
    }

    /// <summary>
    /// Which masked document of a message folder is also written as plain XML, readable without unzipping
    /// (research R15)
    /// </summary>
    public enum PlainCopy
    {
        /// <summary>
        /// The smallest document, so the readable copy stays small
        /// </summary>
        Smallest,

        /// <summary>
        /// None: only the <c>.gz</c> documents
        /// </summary>
        None,
    }

    /// <summary>
    /// A masking run over the staging folder (StanForD spec 002, contracts/masking-tool.md, research R11,
    /// R11a, R15): the named contracts' documents masked into the output folder, the mapping kept at the top
    /// of the staging folder
    /// </summary>
    public static class MaskingRun
    {
        /// <summary>
        /// The message folders of a contract and the documents each holds (R11a)
        /// </summary>
        private static readonly (string Folder, string Extension)[] s_messages =
        [
            ("harvesting", "hpr"),
            ("forwarding", "fpr"),
            ("harvesting-quality", "hqc"),
        ];

        /// <summary>
        /// Mask <paramref name="contracts"/>, folders directly under <paramref name="staging"/>, into
        /// <paramref name="output"/>; <paramref name="plain"/> chooses the plain XML copy of each message folder
        /// </summary>
        /// <exception cref="InvalidOperationException">The output is inside the staging folder, or the staging
        /// folder is inside a git repository (S1)</exception>
        public static MaskingSummary Run(string staging, IEnumerable<string> contracts, string output, PlainCopy plain = PlainCopy.Smallest)
        {
            staging = Path.GetFullPath(staging);
            output = Path.GetFullPath(output);

            if (IsInside(output, staging))
            {
                throw new InvalidOperationException("The output folder is inside the staging folder: masked documents must be written apart from the real ones.");
            }

            if (RepositoryAbove(staging) is not null)
            {
                throw new InvalidOperationException("The staging folder is inside a git repository: real documents and their mapping must stay outside every repository.");
            }

            string mapping = Path.Combine(staging, "mapping.json");
            MaskingMap map = MaskingMap.Load(mapping);
            DocumentMasker masker = new(MaskingRules.FromTool(), map);
            List<string> reported = [];
            int masked = 0;
            int refused = 0;
            contracts = [.. contracts];

            // First pass: every document masked and dropped, so the mapping knows every name before product
            // names are written (rule names); the second pass masks the same way, all from the mapping
            foreach (string contract in contracts)
            {
                foreach ((string message, string extension) in s_messages)
                {
                    string messageFolder = Path.Combine(staging, contract, message);

                    if (!Directory.Exists(messageFolder))
                    {
                        continue;
                    }

                    foreach (string file in Directory.GetFiles(messageFolder).Order(StringComparer.Ordinal).Where(file => ExtensionOf(Path.GetFileName(file)) == extension))
                    {
                        try
                        {
                            masker.Mask(Load(file));
                        }
                        catch (Exception exception) when (exception is MaskingRefusedException or XmlException or InvalidDataException or FormatException)
                        {
                            // reported by the second pass
                        }
                    }
                }
            }

            foreach (string contract in contracts)
            {
                string contractFolder = Path.Combine(staging, contract);

                if (!Directory.Exists(contractFolder))
                {
                    reported.Add($"{contract}: no such contract folder in the staging folder");
                    continue;
                }

                string maskedContract = Path.Combine(output, masker.MaskContract(contract));

                if (Directory.Exists(maskedContract))
                {
                    Directory.Delete(maskedContract, recursive: true);
                }

                foreach ((string message, string extension) in s_messages)
                {
                    string messageFolder = Path.Combine(contractFolder, message);

                    if (!Directory.Exists(messageFolder))
                    {
                        continue;
                    }

                    List<(string File, DateTimeOffset Created, XDocument Document)> documents = [];

                    foreach (string file in Directory.GetFiles(messageFolder).Order(StringComparer.Ordinal))
                    {
                        string name = Path.GetFileName(file);
                        string at = $"{contract}/{message}/{name}";

                        if (ExtensionOf(name) != extension)
                        {
                            reported.Add($"{at}: not a .{extension} document, skipped");
                            continue;
                        }

                        try
                        {
                            XDocument document = Load(file);
                            DateTimeOffset created = CreationDate(document)
                                ?? throw new MaskingRefusedException("CreationDate", "", "The document has no CreationDate to name it by.");
                            masker.Mask(document);
                            documents.Add((name, created, document));
                        }
                        catch (MaskingRefusedException exception)
                        {
                            reported.Add($"{at}: refused: {exception.Message}");
                            refused++;
                        }
                        catch (Exception exception) when (exception is XmlException or InvalidDataException or FormatException)
                        {
                            reported.Add($"{at}: refused: the document does not load ({exception.GetType().Name})");
                            refused++;
                        }
                    }

                    masked += Write(documents, Path.Combine(maskedContract, message), extension, map, plain);
                }
            }

            map.Save(mapping);
            return new MaskingSummary(masked, reported) { Refused = refused };
        }

        /// <summary>
        /// Write the masked documents of one message folder, named by creation time (R15), the smallest also
        /// as plain XML unless <paramref name="plain"/> is <see cref="PlainCopy.None"/>
        /// </summary>
        private static int Write(List<(string File, DateTimeOffset Created, XDocument Document)> documents, string folder, string extension, MaskingMap map, PlainCopy plain)
        {
            if (documents.Count == 0)
            {
                return 0;
            }

            Directory.CreateDirectory(folder);
            HashSet<string> names = new(StringComparer.Ordinal);
            (string Name, byte[] Bytes)? smallest = null;

            foreach ((string file, DateTimeOffset created, XDocument document) in documents.OrderBy(document => document.Created).ThenBy(document => document.File, StringComparer.Ordinal))
            {
                string stem = created.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture);
                string name = stem;

                for (int clash = 2; !names.Add(name); clash++)
                {
                    name = $"{stem}-{clash}";
                }

                map.Record("FileName", file, $"{name}.{extension}.gz");
                byte[] bytes = Encoding.UTF8.GetBytes(Text(document));

                using (GZipStream gzip = new(File.Create(Path.Combine(folder, $"{name}.{extension}.gz")), CompressionLevel.SmallestSize))
                {
                    gzip.Write(bytes);
                }

                if (smallest is null || bytes.Length < smallest.Value.Bytes.Length)
                {
                    smallest = (name, bytes);   // the first of equal sizes, by creation time
                }
            }

            if (plain is PlainCopy.Smallest && smallest is (string plainName, byte[] plainBytes))
            {
                File.WriteAllBytes(Path.Combine(folder, $"{plainName}.{extension}.xml"), plainBytes);
            }

            return documents.Count;
        }

        /// <summary>
        /// The document as UTF-8 text: the declaration, then its nodes as loaded (whitespace kept)
        /// </summary>
        private static string Text(XDocument document) =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
            + string.Join("\n", document.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting)))
            + "\n";

        private static XDocument Load(string file)
        {
            using Stream stream = File.OpenRead(file);
            using Stream text = file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(stream, CompressionMode.Decompress) : stream;
            return XDocument.Load(text, LoadOptions.PreserveWhitespace);   // honours the declared encoding
        }

        private static DateTimeOffset? CreationDate(XDocument document)
        {
            string? text = document.Root?.Elements().FirstOrDefault()?.Elements().FirstOrDefault(element => element.Name.LocalName == "CreationDate")?.Value
                ?? document.Descendants().FirstOrDefault(element => element.Name.LocalName == "CreationDate")?.Value;
            return text is not null && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset created) ? created : null;
        }

        /// <summary>
        /// A document's message by its name: <c>x.hpr</c>, <c>x.hpr.xml</c>, <c>x.hpr.gz</c> are all <c>hpr</c>
        /// </summary>
        private static string ExtensionOf(string name)
        {
            string rest = name.ToLowerInvariant();

            if (rest.EndsWith(".gz", StringComparison.Ordinal))
            {
                rest = rest[..^3];
            }

            if (rest.EndsWith(".xml", StringComparison.Ordinal))
            {
                rest = rest[..^4];
            }

            return Path.GetExtension(rest).TrimStart('.');
        }

        private static bool IsInside(string path, string folder)
        {
            string relative = Path.GetRelativePath(folder, path);
            return relative == "." || !(relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative));
        }

        /// <summary>
        /// The nearest folder at or above <paramref name="folder"/> holding <c>.git</c>, or null
        /// </summary>
        internal static string? RepositoryAbove(string folder)
        {
            for (DirectoryInfo? current = new(folder); current is not null; current = current.Parent)
            {
                string git = Path.Combine(current.FullName, ".git");

                if (Directory.Exists(git) || File.Exists(git))
                {
                    return current.FullName;
                }
            }

            return null;
        }
    }
}
