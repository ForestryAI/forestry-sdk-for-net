namespace Forestry.Samples.StanForD.Transfers
{
    /// <summary>
    /// A StanForD kind the samples hold, with its folder in <c>documents/&lt;contract&gt;/</c>
    /// </summary>
    public enum StanForDKind
    {
        /// <summary>Harvested production, <c>.hpr</c>, in <c>harvesting/</c></summary>
        Harvesting,

        /// <summary>Forwarded production, <c>.fpr</c>, in <c>forwarding/</c></summary>
        Forwarding,

        /// <summary>Harvesting quality control, <c>.hqc</c>, in <c>harvesting-quality/</c></summary>
        HarvestingQuality,
    }

    /// <summary>
    /// A document found for the measurement: its kind, its scope (contract and machine, as the upload client's) and
    /// when it was created
    /// </summary>
    public sealed record TransferDocument(StanForDKind Kind, string? Contract, string? Machine, DateTimeOffset? Created, string Path);

    /// <summary>
    /// The measurement of one message's documents (ADX spec 004, research R6)
    /// </summary>
    public sealed record TransferSummary
    {
        public required StanForDKind Kind { get; init; }

        public int Documents { get; init; }

        /// <summary>Distinct contract and machine pairs</summary>
        public int Scopes { get; init; }

        public int Contracts { get; init; }

        public int ContractsWithSeveralMachines { get; init; }

        /// <summary>Gaps between consecutive documents of one scope</summary>
        public int Gaps { get; init; }

        public TimeSpan Percentile25 { get; init; }

        public TimeSpan Median { get; init; }

        public TimeSpan Percentile75 { get; init; }

        public TimeSpan Percentile90 { get; init; }

        public int UnderOneMinute { get; init; }

        public int UnderFiveMinutes { get; init; }

        /// <summary>The smallest and largest of the scopes' own medians</summary>
        public (TimeSpan Minimum, TimeSpan Maximum) ScopeMedians { get; init; }

        /// <summary>Shares of the dated documents sent 08-12, 12-16 and 16-08, by the hour as written</summary>
        public double Morning { get; init; }

        public double Afternoon { get; init; }

        public double OffHours { get; init; }

        /// <summary>The first and last month a document was created in</summary>
        public (DateOnly First, DateOnly Last)? Months { get; init; }

        /// <summary>Documents without a creation date: counted, not measured</summary>
        public IReadOnlyList<string> Undated { get; init; } = [];
    }

    /// <summary>
    /// How often machines send documents, measured on the masked samples (ADX spec 004, research R6)
    /// </summary>
    public static class TransferMeasurement
    {
        private static readonly (StanForDKind Kind, string Folder)[] Folders =
        [
            (StanForDKind.Harvesting, "harvesting"),
            (StanForDKind.Forwarding, "forwarding"),
            (StanForDKind.HarvestingQuality, "harvesting-quality"),
        ];

        /// <summary>
        /// The folder a message's documents are in
        /// </summary>
        public static string FolderOf(StanForDKind kind) => Folders.Single(folder => folder.Kind == kind).Folder;

        /// <summary>
        /// Finds the documents laid out as <c>&lt;documents&gt;/&lt;contract&gt;/&lt;message&gt;/</c>, gzipped or not, an
        /// <c>.xml</c> with a <c>.gz</c> twin counted once, and reads each one's scope and creation time
        /// </summary>
        public static IReadOnlyList<TransferDocument> Find(string documents)
        {
            if (!Directory.Exists(documents))
            {
                return [];
            }

            return
            [
                .. Directory.EnumerateDirectories(documents)
                    .Order(StringComparer.Ordinal)
                    .SelectMany(contract => Folders.Select(folder => (folder.Kind, Path: Path.Combine(contract, folder.Folder))))
                    .Where(folder => Directory.Exists(folder.Path))
                    .SelectMany(folder => Directory.EnumerateFiles(folder.Path)
                        .Order(StringComparer.Ordinal)
                        .Where(IsStanForDDocument)
                        .Where(path => !HasGzipTwin(path))
                        .Select(path =>
                        {
                            DocumentScope scope = DocumentScope.Read(path);
                            return new TransferDocument(folder.Kind, scope.Contract, scope.Machine, scope.Created, path);
                        })),
            ];
        }

        /// <summary>
        /// Measures the documents given, all taken as <paramref name="kind"/>'s
        /// </summary>
        public static TransferSummary Measure(StanForDKind kind, IEnumerable<TransferDocument> documents)
        {
            TransferDocument[] all = [.. documents];
            TransferDocument[] dated = [.. all.Where(document => document.Created is not null)];
            var scopes = all.GroupBy(document => (document.Contract, document.Machine)).ToArray();

            List<TimeSpan> gaps = [];
            List<TimeSpan> scopeMedians = [];

            foreach (var scope in scopes)
            {
                DateTimeOffset[] times = [.. scope.Where(document => document.Created is not null).Select(document => document.Created!.Value).Order()];
                TimeSpan[] scopeGaps = [.. times.Zip(times.Skip(1), (first, next) => next - first)];

                if (scopeGaps.Length > 0)
                {
                    gaps.AddRange(scopeGaps);
                    scopeMedians.Add(NearestRank([.. scopeGaps.Order()], 0.5));
                }
            }

            TimeSpan[] sorted = [.. gaps.Order()];
            int Share(Func<int, bool> hour) => dated.Count(document => hour(document.Created!.Value.Hour));
            double Of(int count) => dated.Length == 0 ? 0 : (double)count / dated.Length;

            return new TransferSummary
            {
                Kind = kind,
                Documents = all.Length,
                Scopes = scopes.Length,
                Contracts = all.Select(document => document.Contract).Distinct().Count(),
                ContractsWithSeveralMachines = all
                    .GroupBy(document => document.Contract)
                    .Count(contract => contract.Select(document => document.Machine).Distinct().Count() > 1),
                Gaps = sorted.Length,
                Percentile25 = NearestRank(sorted, 0.25),
                Median = NearestRank(sorted, 0.5),
                Percentile75 = NearestRank(sorted, 0.75),
                Percentile90 = NearestRank(sorted, 0.9),
                UnderOneMinute = sorted.Count(gap => gap < TimeSpan.FromMinutes(1)),
                UnderFiveMinutes = sorted.Count(gap => gap < TimeSpan.FromMinutes(5)),
                ScopeMedians = scopeMedians.Count == 0 ? default : (scopeMedians.Min(), scopeMedians.Max()),
                Morning = Of(Share(hour => hour is >= 8 and < 12)),
                Afternoon = Of(Share(hour => hour is >= 12 and < 16)),
                OffHours = Of(Share(hour => hour is >= 16 or < 8)),
                Months = dated.Length == 0
                    ? null
                    : (Month(dated.Min(document => document.Created!.Value.DateTime)), Month(dated.Max(document => document.Created!.Value.DateTime))),
                Undated = [.. all.Where(document => document.Created is null).Select(document => document.Path)],
            };
        }

        /// <summary>
        /// The value at rank ⌈p × n⌉ of the sorted values, counted from 1; zero when there are none
        /// </summary>
        private static TimeSpan NearestRank(TimeSpan[] sorted, double percentile) =>
            sorted.Length == 0 ? TimeSpan.Zero : sorted[Math.Max(1, (int)Math.Ceiling(percentile * sorted.Length)) - 1];

        private static DateOnly Month(DateTime written) => new(written.Year, written.Month, 1);

        private static bool IsStanForDDocument(string path)
        {
            string name = Path.GetFileName(path);

            foreach (string extension in (string[])[".hpr", ".fpr", ".hqc"])
            {
                if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(extension + ".xml", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(extension + ".gz", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasGzipTwin(string path)
        {
            if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string stem = path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;
            return File.Exists(stem + ".gz");
        }
    }
}
