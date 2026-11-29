// The masking tool (StanForD spec 002, contracts/masking-tool.md): run on the developer's machine only
//
//   dotnet run --project samples/stanford/masking/src -- --staging <folder> --contracts <name> [<name> …] [--output <folder>]
using Forestry.Samples.StanForD.Masking;

string? staging = null;
string? output = null;
List<string> contracts = [];

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--staging" when i + 1 < args.Length:
            staging = args[++i];
            break;

        case "--output" when i + 1 < args.Length:
            output = args[++i];
            break;

        case "--contracts":
            while (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                contracts.Add(args[++i]);
            }

            break;

        default:
            return Usage($"Unknown option '{args[i]}'.");
    }
}

if (staging is null || contracts.Count == 0)
{
    return Usage("--staging and --contracts are required.");
}

if (output is null)
{
    string? repository = MaskingRun.RepositoryAbove(Environment.CurrentDirectory);

    if (repository is null)
    {
        return Usage("--output is required outside the repository.");
    }

    output = Path.Combine(repository, "samples", "stanford", "documents");
}

try
{
    MaskingSummary summary = MaskingRun.Run(staging, contracts, output);

    foreach (string report in summary.Reported)
    {
        Console.WriteLine(report);
    }

    Console.WriteLine($"Masked {summary.Masked} documents, refused {summary.Refused}, reported {summary.Reported.Count} files; output in {Path.GetFullPath(output)}.");
    return summary.Refused == 0 ? 0 : 1;
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static int Usage(string problem)
{
    Console.Error.WriteLine(problem);
    Console.Error.WriteLine("Usage: --staging <folder> --contracts <name> [<name> …] [--output <folder>]");
    return 2;
}
