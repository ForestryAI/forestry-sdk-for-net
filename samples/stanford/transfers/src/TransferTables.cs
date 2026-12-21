using System.Globalization;
using System.Text;

namespace Forestry.Samples.StanForD.Transfers
{
    /// <summary>
    /// The measurement as Markdown tables, kept in the READMEs between <c>&lt;!-- transfers:&lt;message&gt; --&gt;</c> and
    /// <c>&lt;!-- /transfers --&gt;</c> (ADX spec 004, research R6)
    /// </summary>
    public static class TransferTables
    {
        /// <summary>
        /// The command that measures again and rewrites the tables
        /// </summary>
        public const string Command = "dotnet run --project samples/stanford/transfers/src -- --update";

        private const string End = "<!-- /transfers -->";

        /// <summary>
        /// The READMEs, from the repository's root, and the tables each shows
        /// </summary>
        public static IReadOnlyList<(string Readme, StanForDKind[] Messages)> Readmes { get; } =
        [
            ("samples/stanford/README.md", [StanForDKind.Harvesting, StanForDKind.Forwarding, StanForDKind.HarvestingQuality]),
            ("sdk/stanford/Forestry.StanForD.Harvesting/README.md", [StanForDKind.Harvesting]),
            ("sdk/stanford/Forestry.StanForD.Forwarding/README.md", [StanForDKind.Forwarding]),
            ("sdk/stanford/Forestry.StanForD/README.md", [StanForDKind.HarvestingQuality]),
        ];

        /// <summary>
        /// The opening marker of a message's table
        /// </summary>
        public static string Start(StanForDKind kind) => $"<!-- transfers:{TransferMeasurement.FolderOf(kind)} -->";

        /// <summary>
        /// The table of <paramref name="kind"/>'s documents among <paramref name="documents"/>, with its basis
        /// </summary>
        public static string Write(StanForDKind kind, IEnumerable<TransferDocument> documents)
        {
            TransferSummary summary = TransferMeasurement.Measure(kind, documents.Where(document => document.Kind == kind));
            StringBuilder table = new();

            table.Append(CultureInfo.InvariantCulture, $"{Title(kind)}: {summary.Documents} documents of {summary.Contracts} contracts");

            if (summary.Months is { } months)
            {
                table.Append(", ").Append(Months(months.First, months.Last));
            }

            table.Append(". A sample of the masked documents in this repository, not an industry average. ")
                .Append(CultureInfo.InvariantCulture, $"To measure again: `{Command}`.\n\n");

            table.Append("| Measure | Value |\n|---|---|\n");
            Row("Documents", Count(summary.Documents));
            Row("Scopes (contract × machine)", Count(summary.Scopes));
            Row("Contracts with more than one machine", Count(summary.ContractsWithSeveralMachines));

            if (summary.Gaps == 0)
            {
                Row("Time between a scope's documents", "no two documents of one scope");
            }
            else
            {
                Row("Time between a scope's documents, median", Duration(summary.Median));
                Row("25th / 75th / 90th percentile", $"{Duration(summary.Percentile25)} / {Duration(summary.Percentile75)} / {Duration(summary.Percentile90)}");
                Row("Under 1 minute / under 5 minutes", $"{Count(summary.UnderOneMinute)} / {Count(summary.UnderFiveMinutes)} of {Count(summary.Gaps)}");
                Row("Each scope's median", summary.ScopeMedians.Minimum == summary.ScopeMedians.Maximum
                    ? Duration(summary.ScopeMedians.Minimum)
                    : $"{Duration(summary.ScopeMedians.Minimum)} to {Duration(summary.ScopeMedians.Maximum)}");
            }

            Row("Sent 06-12 / 12-18 / 18-06 (the machine's time)", $"{Percent(summary.Morning)} / {Percent(summary.Afternoon)} / {Percent(summary.OffHours)}");

            if (summary.Undated.Count > 0)
            {
                Row("Without a creation date, not measured", Count(summary.Undated.Count));
            }

            return table.ToString().TrimEnd('\n');

            void Row(string measure, string value) => table.Append(CultureInfo.InvariantCulture, $"| {measure} | {value} |\n");
        }

        /// <summary>
        /// A gap rounded to whole minutes: under 60 of them in minutes, from 60 in hours to one decimal
        /// </summary>
        public static string Duration(TimeSpan gap)
        {
            double minutes = Math.Round(gap.TotalMinutes, MidpointRounding.AwayFromZero);

            return minutes < 60
                ? string.Create(CultureInfo.InvariantCulture, $"{minutes:0} min")
                : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60:0.0} h");
        }

        /// <summary>
        /// Why <paramref name="readme"/>'s table of <paramref name="kind"/> is not <paramref name="expected"/>, or null
        /// when it is
        /// </summary>
        /// <param name="readme">The README's name, for the message</param>
        /// <param name="text">The README's text</param>
        public static string? Difference(string readme, string text, StanForDKind kind, string expected)
        {
            if (Extract(text, kind) is not { } table)
            {
                return $"{readme} has no table between {Start(kind)} and {End}; add the markers, then run `{Command}`.";
            }

            return Normalize(table) == Normalize(expected)
                ? null
                : $"{readme}: the table between {Start(kind)} and {End} differs from the measurement; run `{Command}`.\nExpected:\n{Normalize(expected)}\nFound:\n{Normalize(table)}";
        }

        /// <summary>
        /// The README's text with <paramref name="kind"/>'s table replaced, everything else kept
        /// </summary>
        /// <exception cref="InvalidOperationException">The README has no markers for the table</exception>
        public static string Replace(string text, StanForDKind kind, string table)
        {
            (int from, int to) = Find(text, kind)
                ?? throw new InvalidOperationException($"No table between {Start(kind)} and {End}.");
            string newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

            return string.Concat(text.AsSpan(0, from), table.ReplaceLineEndings(newLine), newLine, text.AsSpan(to));
        }

        private static string? Extract(string text, StanForDKind kind) =>
            Find(text, kind) is (int from, int to) ? text[from..to] : null;

        /// <summary>
        /// Where a table's content starts (after its opening marker's line) and ends (at the closing marker)
        /// </summary>
        private static (int From, int To)? Find(string text, StanForDKind kind)
        {
            string start = Start(kind);
            int marker = text.IndexOf(start, StringComparison.Ordinal);

            if (marker < 0)
            {
                return null;
            }

            int from = marker + start.Length;
            from += text.AsSpan(from).StartsWith("\r\n") ? 2 : text.AsSpan(from).StartsWith("\n") ? 1 : 0;
            int to = text.IndexOf(End, from, StringComparison.Ordinal);
            return to < 0 ? null : (from, to);
        }

        private static string Normalize(string table) => table.ReplaceLineEndings("\n").Trim();

        private static string Title(StanForDKind kind) => kind switch
        {
            StanForDKind.Harvesting => "Harvesting (`hpr`)",
            StanForDKind.Forwarding => "Forwarding (`fpr`)",
            _ => "Harvesting quality (`hqc`)",
        };

        private static string Months(DateOnly first, DateOnly last)
        {
            string Name(DateOnly month) => month.ToString("MMMM", CultureInfo.InvariantCulture);

            return first == last ? $"{Name(first)} {first.Year}"
                : first.Year == last.Year ? $"{Name(first)} to {Name(last)} {last.Year}"
                : $"{Name(first)} {first.Year} to {Name(last)} {last.Year}";
        }

        private static string Count(int count) => count.ToString("N0", CultureInfo.InvariantCulture);

        private static string Percent(double share) => share.ToString("0%", CultureInfo.InvariantCulture);
    }
}
