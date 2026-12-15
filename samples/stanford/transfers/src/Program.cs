// How often machines send documents, measured on the masked samples (ADX spec 004, User Story 3, research R6):
// prints a table per kind; with --update, rewrites the tables in the READMEs between their markers
using Forestry.Samples.StanForD.Transfers;

string? root = FindRepository();
string? documents = root is null ? null : Path.Combine(root, "samples", "stanford", "documents");
bool update = false;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--documents" when i + 1 < args.Length:
            documents = args[++i];
            break;
        case "--update":
            update = true;
            break;
        default:
            Console.Error.WriteLine("Usage: dotnet run --project samples/stanford/transfers/src -- [--documents <folder>] [--update]");
            return 1;
    }
}

if (documents is null || !Directory.Exists(documents))
{
    Console.Error.WriteLine($"No documents at '{documents}'. Give --documents <folder>, laid out as <contract>/<message>/.");
    return 1;
}

IReadOnlyList<TransferDocument> found = TransferMeasurement.Find(documents);

foreach (StanForDKind kind in Enum.GetValues<StanForDKind>())
{
    Console.WriteLine(TransferTables.Write(kind, found));
    Console.WriteLine();
}

if (update)
{
    if (root is null)
    {
        Console.Error.WriteLine("--update needs the repository, to find the READMEs.");
        return 1;
    }

    foreach ((string readme, StanForDKind[] kinds) in TransferTables.Readmes)
    {
        string path = Path.Combine(root, readme);
        string text = File.ReadAllText(path);
        string updated = kinds.Aggregate(text, (current, kind) => TransferTables.Replace(current, kind, TransferTables.Write(kind, found)));

        if (updated != text)
        {
            File.WriteAllText(path, updated);
            Console.WriteLine($"Updated {readme}");
        }
    }
}

return 0;

static string? FindRepository()
{
    for (DirectoryInfo? folder = new(Directory.GetCurrentDirectory()); folder is not null; folder = folder.Parent)
    {
        if (Directory.Exists(Path.Combine(folder.FullName, ".git")))
        {
            return folder.FullName;
        }
    }

    return null;
}
