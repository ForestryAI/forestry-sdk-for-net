using System.Globalization;
using System.IO.Compression;
using System.Text;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Forwarding;
using Forestry.Xml;

namespace Forestry.Samples.StanForD.Forwarding
{
    /// <summary>
    /// The Forwarding sample (StanForD spec 004, User Story 4, contracts/forwarding-sample.md): what lies at each landing
    /// in the masked Forwarding documents, and what is missing, with the metrics written as JSON Lines
    /// </summary>
    /// <remarks>
    /// The files keep the copies, as a client would send them; only the printed text removes them. It does so in memory,
    /// which is fine for a sample and no way to do it for real data.
    /// </remarks>
    public static class ForwardingSample
    {
        private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;

        /// <summary>
        /// Run the sample with command-line <paramref name="args"/>, printing to <paramref name="output"/>
        /// </summary>
        /// <returns>0, 1 when no masked Forwarding document is found or one cannot be read, 2 for a wrong option</returns>
        public static int Run(string[] args, TextWriter output)
        {
            string? contract = null;
            string? outputFolder = null;
            string? documents = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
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
                        output.WriteLine("Usage: [--contract <masked number>] [--output <folder>] [--documents <folder>]");
                        return 2;
                }
            }

            string samples = Path.Combine(FindRepository() ?? string.Empty, "samples", "stanford");
            documents ??= Path.Combine(samples, "documents");
            outputFolder ??= Path.Combine(samples, "forwarding", "out");
            List<(string Name, string Path)> files = Find(documents, contract);

            if (files.Count == 0)
            {
                output.WriteLine($"No masked Forwarding documents{(contract is null ? "" : $" for contract {contract}")} in {Path.GetFullPath(documents)}.");
                return 1;
            }

            Directory.CreateDirectory(outputFolder);
            string partialLoadsFile = Path.Combine(outputFolder, "partial-loads.jsonl");
            string objectEndsFile = Path.Combine(outputFolder, "object-ends.jsonl");
            SerializeJsonLinesOptions writing = new SerializeJsonLinesOptions().AddForwarding();
            List<PartialLoad> partialLoads = [];
            List<ObjectEnd> ends = [];

            using (FileStream partialLoadStream = File.Create(partialLoadsFile))
            using (FileStream endStream = File.Create(objectEndsFile))
            {
                foreach ((string name, string path) in files)
                {
                    try
                    {
                        foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(ReadText(path), new DeserializeXmlOptions().AddForwarding()))
                        {
                            switch (telemetry)
                            {
                                case PartialLoad partialLoad:
                                    TelemetrySerialization.Serialize(partialLoad, partialLoadStream, writing);
                                    partialLoads.Add(partialLoad);
                                    break;

                                case ObjectEnd end:
                                    TelemetrySerialization.Serialize(end, endStream, writing);
                                    ends.Add(end);
                                    break;
                            }
                        }
                    }
                    catch (Exception exception) when (exception is InvalidDataException or XmlException)
                    {
                        output.WriteLine($"{name} cannot be read: {exception.Message}");
                        return 1;
                    }
                }
            }

            Print(output, files.Count, partialLoads, ends);
            output.WriteLine();
            output.WriteLine("Written, copies included:");
            output.WriteLine($"  {Path.GetFullPath(partialLoadsFile)}");
            output.WriteLine($"  {Path.GetFullPath(objectEndsFile)}");
            return 0;
        }

        private static void Print(TextWriter output, int documents, List<PartialLoad> read, List<ObjectEnd> ends)
        {
            // A document repeats the loads of the ones before it: count each partial load once, as last written
            List<PartialLoad> partialLoads = [.. read.GroupBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey)).Select(copies => copies.MaxBy(copy => copy.ForwardingCreationTime)!)];

            // Some machines use the same object key on every contract, so the contract is needed too
            Dictionary<(string Machine, int Object, string Contract), ObjectEnd> finished = ends
                .GroupBy(end => (end.MachineKey, end.ObjectKey, end.OperationalContractNumber))
                .ToDictionary(copies => copies.Key, copies => copies.MaxBy(copy => copy.ForwardingCreationTime)!);

            output.WriteLine("What forwarders put at each landing, as their documents say. Volumes are estimates, in m3 under bark. Times are UTC.");
            output.WriteLine("DeliveryInfo is free text in StanForD. In Sweden it usually holds the assortment code, the goods that are traded.");
            output.WriteLine();

            // Every copy describes the landing, and a later one can leave out what an earlier one said
            var landings = read
                .GroupBy(copy => (copy.OperationalContractNumber, copy.MachineKey, copy.ObjectKey, copy.LocationKey))
                .OrderBy(landing => landing.Key)
                .ToList();

            foreach (var landing in landings)
            {
                List<PartialLoad> newestFirst = [.. landing.OrderByDescending(copy => copy.ForwardingCreationTime)];
                string name = Latest(newestFirst, copy => copy.LocationName);
                string road = Latest(newestFirst, copy => copy.RoadCondition);
                PartialLoad? placed = newestFirst.Find(copy => copy.LocationLatitude is not null && copy.LocationLongitude is not null);
                ObjectEnd? end = finished.Values.FirstOrDefault(end =>
                    (end.OperationalContractNumber, end.MachineKey, end.ObjectKey) == (landing.Key.OperationalContractNumber, landing.Key.MachineKey, landing.Key.ObjectKey));
                List<PartialLoad> here = [.. partialLoads.Where(partialLoad =>
                    (partialLoad.OperationalContractNumber, partialLoad.MachineKey, partialLoad.ObjectKey, partialLoad.LocationKey) == landing.Key)];

                output.WriteLine($"Contract {landing.Key.OperationalContractNumber}, landing {(name.Length > 0 ? name : landing.Key.LocationKey.ToString(s_culture))}");
                output.WriteLine($"  coordinates:     {(placed is null ? "not filled in" : string.Create(s_culture, $"{placed.LocationLatitude}, {placed.LocationLongitude}"))}");
                output.WriteLine($"  road condition:  {(road.Length > 0 ? road : "not filled in")}");
                output.WriteLine($"  forwarding:      {(end is null ? "no end date" : $"finished {Time(end.EndDate)}")}");
                output.WriteLine($"  volumes from:    {string.Join("; ", here.Select(partialLoad => partialLoad.DeliveryEstimationMethod).Where(method => method.Length > 0).Distinct().DefaultIfEmpty("not filled in"))}");
                output.WriteLine();
                PrintDeliveries(output, here);

                List<string> missing = [];
                int withoutDestination = here.Where(partialLoad => partialLoad.DeliveryDestination.Length == 0).Select(partialLoad => partialLoad.DeliveryInfo).Distinct().Count();
                int withoutVolume = here.Count(partialLoad => partialLoad.VolumeUnderBark is null);
                AddIf(name.Length == 0, "landing name");
                AddIf(placed is null, "coordinates");
                AddIf(!road.Any(char.IsLetterOrDigit), "road condition");   // "----" says nothing either
                AddIf(withoutDestination > 0, $"destination of {withoutDestination} {(withoutDestination == 1 ? "delivery" : "deliveries")}");
                AddIf(withoutVolume > 0, $"volume of {withoutVolume} {(withoutVolume == 1 ? "partial load" : "partial loads")}, not in the sums");
                output.WriteLine();
                output.WriteLine($"  Missing: {(missing.Count == 0 ? "nothing" : string.Join(", ", missing))}");
                output.WriteLine();

                void AddIf(bool condition, string what)
                {
                    if (condition)
                    {
                        missing.Add(what);
                    }
                }
            }

            int trips = partialLoads.DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey)).Count();
            output.WriteLine("Total");
            output.WriteLine(string.Create(s_culture, $"  documents read                 {documents,6:N0}"));
            output.WriteLine(string.Create(s_culture, $"  partial loads read             {read.Count,6:N0}"));
            output.WriteLine(string.Create(s_culture, $"  partial loads without copies   {partialLoads.Count,6:N0}"));
            output.WriteLine(string.Create(s_culture, $"  trips                          {trips,6:N0}"));
            output.WriteLine(string.Create(s_culture, $"  landings                       {landings.Count,6:N0}"));
            output.WriteLine();
            output.WriteLine("Each document repeats earlier loads, so remove copies by MachineKey, LoadKey and PartialLoadKey before adding anything up.");
            output.WriteLine("This sample does it in memory, which is no way to do it for real data.");
        }

        private static void PrintDeliveries(TextWriter output, List<PartialLoad> partialLoads)
        {
            List<string[]> rows =
            [
                ["DeliveryInfo", "DeliveryDestination", "m3", "trips", "latest unloading"],
                .. partialLoads
                    .GroupBy(partialLoad => (partialLoad.DeliveryInfo, partialLoad.DeliveryDestination))
                    .Select(delivery => (delivery.Key, Volume: delivery.Sum(partialLoad => partialLoad.VolumeUnderBark), HasVolume: delivery.Any(partialLoad => partialLoad.VolumeUnderBark is not null), PartialLoads: delivery))
                    .OrderByDescending(delivery => delivery.Volume)
                    .ThenBy(delivery => delivery.Key.DeliveryInfo, StringComparer.Ordinal)
                    .ThenBy(delivery => delivery.Key.DeliveryDestination, StringComparer.Ordinal)
                    .Select(delivery => (string[])
                    [
                        Written(delivery.Key.DeliveryInfo),
                        Written(delivery.Key.DeliveryDestination),
                        delivery.HasVolume ? string.Create(s_culture, $"{delivery.Volume:0.0}") : "-",
                        delivery.PartialLoads.DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey)).Count().ToString(s_culture),
                        Time(delivery.PartialLoads.Max(partialLoad => partialLoad.UnloadingTime)),
                    ]),
            ];

            int[] widths = [.. Enumerable.Range(0, 5).Select(column => rows.Max(row => row[column].Length))];

            foreach (string[] row in rows)
            {
                output.WriteLine($"  {row[0].PadRight(widths[0])}   {row[1].PadRight(widths[1])}   {row[2].PadLeft(widths[2])}   {row[3].PadLeft(widths[3])}   {row[4]}");
            }
        }

        /// <summary>
        /// The latest text that is not empty
        /// </summary>
        private static string Latest(List<PartialLoad> newestFirst, Func<PartialLoad, string> text) =>
            newestFirst.Select(text).FirstOrDefault(value => value.Length > 0) ?? string.Empty;

        private static string Written(string text) => text.Length > 0 ? text : "-";

        private static string Time(DateTimeOffset time) => time.ToString("yyyy-MM-dd HH:mm", s_culture);

        /// <summary>
        /// The masked Forwarding documents, <c>&lt;documents&gt;/&lt;contract&gt;/forwarding/*.fpr.xml</c> and
        /// <c>*.fpr.gz</c>; one that is there both ways is read once
        /// </summary>
        private static List<(string Name, string Path)> Find(string documents, string? contract) =>
            !Directory.Exists(documents)
                ? []
                :
                [
                    .. Directory.EnumerateDirectories(documents, contract ?? "*")
                        .Select(folder => Path.Combine(folder, "forwarding"))
                        .Where(Directory.Exists)
                        .SelectMany(Directory.EnumerateFiles)
                        .Where(path => path.EndsWith(".fpr.gz", StringComparison.OrdinalIgnoreCase)
                            || (path.EndsWith(".fpr.xml", StringComparison.OrdinalIgnoreCase) && !File.Exists(path[..^4] + ".gz")))
                        .Order(StringComparer.Ordinal)
                        .Select(path => (Path.GetRelativePath(documents, path).Replace('\\', '/'), path)),
                ];

        private static string ReadText(string path)
        {
            using FileStream file = File.OpenRead(path);
            using Stream document = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
            using StreamReader reader = new(document, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// The repository's root, above the running assembly or the current folder, or null outside it
        /// </summary>
        private static string? FindRepository()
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
