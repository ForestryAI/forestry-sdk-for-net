using System.Globalization;
using System.IO.Compression;
using System.Text;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD;

namespace Forestry.Samples.StanForD.Harvesting
{
    /// <summary>
    /// The Harvesting sample (StanForD spec 002, User Story 3, contracts/harvesting-sample.md, research R19):
    /// reads the masked Harvesting documents, oldest first, and writes their stems and logs as JSON Lines, one
    /// file per telemetry type, up to a cap on telemetries, a whole stem or nothing
    /// </summary>
    /// <remarks>
    /// A log completes before its stem, so the logs read since the last stem are held until their stem comes,
    /// and the stem and its logs are written together only when they all fit under the cap; the first stem that
    /// does not fit stops the run. A document repeats the previous document's last stem, so that stem is written
    /// twice, with the same <c>Id</c>: removing duplicates is the reader's (README, "Duplicates across
    /// documents").
    /// </remarks>
    public static class HarvestingSample
    {
        /// <summary>
        /// The most telemetries (stems plus logs) written by default
        /// </summary>
        public const int DefaultCap = 10_000;

        /// <summary>
        /// Run the sample with command-line <paramref name="args"/>, printing to <paramref name="output"/>
        /// </summary>
        /// <returns>0, 1 when no masked Harvesting document is found or one cannot be read, 2 for a wrong
        /// option</returns>
        public static int Run(string[] args, TextWriter output)
        {
            int cap = DefaultCap;
            string? contract = null;
            string? outputFolder = null;
            string? documents = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--cap" when i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int value):
                        cap = value;
                        i++;
                        break;

                    case "--contract" when i + 1 < args.Length:
                        contract = args[++i];
                        break;

                    case "--output" when i + 1 < args.Length:
                        outputFolder = args[++i];
                        break;

                    case "--documents" when i + 1 < args.Length:
                        documents = args[++i];
                        break;

                    default:
                        output.WriteLine($"Unknown or incomplete option '{args[i]}'.");
                        output.WriteLine("Usage: [--cap <n>] [--contract <masked number>] [--output <folder>] [--documents <folder>]");
                        return 2;
                }
            }

            string? repository = Repository();
            documents ??= repository is null ? Path.Combine("samples", "stanford", "documents") : Path.Combine(repository, "samples", "stanford", "documents");
            outputFolder ??= repository is null ? "out" : Path.Combine(repository, "samples", "stanford", "harvesting", "out");

            List<(string Name, string Path)> files = Documents(documents, contract);

            if (files.Count == 0)
            {
                output.WriteLine(contract is null
                    ? $"No masked Harvesting documents in {Path.GetFullPath(documents)}."
                    : $"No masked Harvesting documents for contract {contract} in {Path.GetFullPath(documents)}.");
                return 1;
            }

            Directory.CreateDirectory(outputFolder);
            string stemsFile = Path.Combine(outputFolder, "stems.jsonl");
            string logsFile = Path.Combine(outputFolder, "logs.jsonl");
            SerializeJsonLinesOptions writing = new SerializeJsonLinesOptions().AddHarvesting();
            int read = 0;
            int stems = 0;
            int logs = 0;
            bool capped = false;

            using (FileStream stemStream = File.Create(stemsFile))
            using (FileStream logStream = File.Create(logsFile))
            {
                foreach ((string name, string path) in files)
                {
                    List<Log> held = [];
                    read++;

                    try
                    {
                        foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(Text(path), new DeserializeXmlOptions().AddHarvesting()))
                        {
                            if (telemetry is Log log)
                            {
                                held.Add(log);
                                continue;
                            }

                            if (telemetry is not Stem stem)
                            {
                                continue;
                            }

                            List<Log> stemLogs = [.. held.Where(log => log.StemKey == stem.StemKey)];
                            held.Clear();

                            if (stems + logs + 1 + stemLogs.Count > cap)
                            {
                                capped = true;
                                break;
                            }

                            TelemetrySerialization.Serialize(stem, stemStream, writing);
                            stems++;

                            foreach (Log stemLog in stemLogs)
                            {
                                TelemetrySerialization.Serialize(stemLog, logStream, writing);
                                logs++;
                            }
                        }
                    }
                    catch (InvalidDataException exception)
                    {
                        output.WriteLine($"{name} cannot be read: {exception.Message}");
                        return 1;
                    }

                    if (capped)
                    {
                        break;
                    }
                }
            }

            output.WriteLine($"Read {read} of {files.Count} masked Harvesting documents.");
            output.WriteLine($"Wrote {stems} stems to {Path.GetFullPath(stemsFile)}");
            output.WriteLine($"Wrote {logs} logs to {Path.GetFullPath(logsFile)}");
            output.WriteLine(capped
                ? $"Stopped at the cap of {cap} telemetries: the next stem and its logs did not fit."
                : $"Every document read, under the cap of {cap} telemetries.");
            return 0;
        }

        /// <summary>
        /// The masked Harvesting documents, <c>&lt;documents&gt;/&lt;contract&gt;/harvesting/*</c> (no deeper), oldest
        /// first by their names (creation times); a plain document with a <c>.gz</c> twin is read once, from the
        /// <c>.gz</c>
        /// </summary>
        private static List<(string Name, string Path)> Documents(string documents, string? contract)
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

        private static string Text(string path)
        {
            if (!path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                return File.ReadAllText(path, Encoding.UTF8);
            }

            using GZipStream gzip = new(File.OpenRead(path), CompressionMode.Decompress);
            using StreamReader reader = new(gzip, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// The repository's root, above the running assembly or the current folder, or null outside it
        /// </summary>
        private static string? Repository()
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
