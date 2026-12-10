#:project ../../../Forestry.StanForD.Harvesting/src/Forestry.StanForD.Harvesting.csproj
#:property TargetFramework=net10.0
// Spec 003 baselines (T003, T066; research R36): stem and log counts per committed masked sample, local totals, and
// deserialization time per stem. Run from this folder: dotnet run baseline.cs -c Release -- <samples/stanford/documents>
// Since the move (US1), #:project points at Forestry.StanForD.Harvesting (T066).
using System.Diagnostics;
using System.IO.Compression;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

string root = args[0];
var files = Directory.GetDirectories(root).SelectMany(c => Directory.GetFiles(Path.Combine(c, "harvesting"))).OrderBy(f => f).ToList();
// Prefer .gz (whole contracts locally); .xml only without a .gz twin
var docs = files.Where(f => f.EndsWith(".hpr.gz") || (f.EndsWith(".hpr.xml") && !File.Exists(f[..^4] + ".gz"))).ToList();
var texts = docs.Select(f => (f, f.EndsWith(".gz") ? new StreamReader(new GZipStream(File.OpenRead(f), CompressionMode.Decompress)).ReadToEnd() : File.ReadAllText(f))).ToList();
var committed = files.Where(f => f.EndsWith(".hpr.xml")).ToList();
foreach (var f in committed)
{
    var t = TelemetrySerialization.Deserialize(File.ReadAllText(f), new DeserializeXmlOptions().AddHarvesting()).ToList();
    string name = Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/');
    int stemCount = t.OfType<Stem>().Count(), logCount = t.OfType<Log>().Count();
    Console.WriteLine($"committed {name} stems={stemCount} logs={logCount}");
}
long stems = 0, logs = 0; var ids = new HashSet<string>();
foreach (var (f, x) in texts)
    foreach (var t in TelemetrySerialization.Deserialize(x, new DeserializeXmlOptions().AddHarvesting()))
    { if (t is Stem s) { stems++; ids.Add(s.Id); } else if (t is Log) logs++; }
Console.WriteLine($"local documents={texts.Count} stems={stems} logs={logs} distinctStemIds={ids.Count}");
for (int run = 0; run < 2; run++) foreach (var (f, x) in texts) foreach (var _ in TelemetrySerialization.Deserialize(x, new DeserializeXmlOptions().AddHarvesting())) { }
var times = new List<double>();
for (int run = 0; run < 5; run++)
{
    var sw = Stopwatch.StartNew();
    foreach (var (f, x) in texts) foreach (var _ in TelemetrySerialization.Deserialize(x, new DeserializeXmlOptions().AddHarvesting())) { }
    sw.Stop(); times.Add(sw.Elapsed.TotalMicroseconds / stems);
}
times.Sort();
Console.WriteLine($"per-stem microseconds (5 runs, sorted): {string.Join(", ", times.Select(t => t.ToString("F2")))}; median {times[2]:F2}");
