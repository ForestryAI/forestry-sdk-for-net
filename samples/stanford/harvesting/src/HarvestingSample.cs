using System.Globalization;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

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
    /// twice, with the same machine key and stem key: removing duplicates is the reader's (README, "Duplicates across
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

            string? repository = HarvestingDocuments.FindRepository();
            documents ??= HarvestingDocuments.DefaultFolder;
            outputFolder ??= repository is null ? "out" : Path.Combine(repository, "samples", "stanford", "harvesting", "out");

            List<(string Name, string Path)> files = HarvestingDocuments.Find(documents, contract);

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
                        foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(HarvestingDocuments.ReadText(path), new DeserializeXmlOptions().AddHarvesting()))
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
    }
}
