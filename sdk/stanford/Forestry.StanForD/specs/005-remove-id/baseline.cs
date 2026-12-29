#:project ../../../../azure/Forestry.ADX.StanForD/src/Forestry.ADX.StanForD.csproj
#:property TargetFramework=net10.0
#:property PublishAot=false
// Spec 005 baseline (research R56): what every masked sample gives, member by member except Id, and what every
// interpretation takes each metric for. The same output before and after Id is removed means nothing else changed
// (SC-001, SC-002). It never names Id's builders, so it compiles on both sides.
// Run from this folder: dotnet run -c Release baseline.cs -- <samples/stanford/documents>
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Forestry.ADX;
using Forestry.ADX.StanForD;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Forwarding;
using Forestry.StanForD.Harvesting;

string root = args[0];

Measure("harvesting", "hpr", () => new DeserializeXmlOptions().AddHarvesting(),
    ("forestry-ai", HarvestingIdentification.ForestryAI.CreateIdentification()),
    ("papinet", HarvestingIdentification.PapiNet.CreateIdentification()),
    ("stanford", HarvestingIdentification.StanForD.CreateIdentification()));
Measure("forwarding", "fpr", () => new DeserializeXmlOptions().AddForwarding(),
    ("forestry-ai", ForwardingIdentification.ForestryAI.CreateIdentification()),
    ("stanford", ForwardingIdentification.StanForD.CreateIdentification()));

void Measure(string folder, string extension, Func<DeserializeXmlOptions> options, params (string Name, TelemetryIdentification Identification)[] interpretations)
{
    // The .gz files are whole contracts and only local; a committed .xml counts where it has no .gz twin
    string[] documents = [.. Directory.GetDirectories(root)
        .Select(contract => Path.Combine(contract, folder)).Where(Directory.Exists).SelectMany(Directory.GetFiles)
        .Where(file => file.EndsWith($".{extension}.gz") || (file.EndsWith($".{extension}.xml") && !File.Exists(file[..^4] + ".gz")))
        .Order(StringComparer.Ordinal)];
    string[] texts = [.. documents.Select(Text)];
    List<Telemetry> metrics = [.. texts.SelectMany(text => TelemetrySerialization.Deserialize(text, options()))];

    Console.WriteLine($"{folder}: {documents.Length} documents, " + string.Join(", ", metrics.GroupBy(metric => metric.GetType().Name).Select(type => $"{type.Count()} {type.Key}")));
    Console.WriteLine($"  members except Id: {Hash(metrics.Select(Members))}");

    foreach ((string name, TelemetryIdentification identification) in interpretations)
    {
        string[] identities = [.. metrics.Select(metric => identification.Identify(metric) is { } identity
            ? $"{metric.GetType().Name}|{string.Join('|', identity.Scope)}|{identity.Key}|{identity.Fingerprint}|{identity.IsFollower}" : "none")];
        Console.WriteLine($"  {name}: {identities.Distinct().Count()} distinct, {Hash(identities)}");
    }

    List<double> times = [];
    for (int run = 0; run < 7; run++)
    {
        Stopwatch watch = Stopwatch.StartNew();
        foreach (string text in texts) foreach (Telemetry _ in TelemetrySerialization.Deserialize(text, options())) { }
        if (run >= 2) times.Add(watch.Elapsed.TotalMicroseconds / metrics.Count);
    }
    times.Sort();
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  time per metric, median of 5: {times[2]:F2} microseconds"));
}

static string Text(string file)
{
    using Stream stream = file.EndsWith(".gz") ? new GZipStream(File.OpenRead(file), CompressionMode.Decompress) : File.OpenRead(file);
    using StreamReader reader = new(stream);
    return reader.ReadToEnd();
}

static string Members(Telemetry metric) => metric.GetType().Name + string.Concat(metric.GetType()
    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
    .Where(member => member.Name != "Id")
    .OrderBy(member => member.Name, StringComparer.Ordinal)
    .Select(member => $"|{member.Name}={Convert.ToString(member.GetValue(metric), CultureInfo.InvariantCulture)}"));

static string Hash(IEnumerable<string> lines)
{
    using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach (string line in lines) hash.AppendData(Encoding.UTF8.GetBytes(line + "\n"));
    return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
}
