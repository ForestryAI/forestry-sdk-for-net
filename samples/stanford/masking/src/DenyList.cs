using System.IO.Compression;

namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// A real value found where masked documents are (StanForD spec 002, research R16): the file and the
    /// value's kind, never the value
    /// </summary>
    public sealed record DenyListHit(string File, string Kind);

    /// <summary>
    /// The real values of a mapping, checked against a folder of masked documents (FR-016, S1)
    /// </summary>
    /// <remarks>
    /// Values shorter than 6 characters are left out (R16), so a short first name or a key does not match by
    /// chance. Files are read as text, <c>.gz</c> unzipped; file and folder names are checked too. Matching
    /// ignores case.
    /// </remarks>
    public sealed class DenyList
    {
        private const int Shortest = 6;

        private readonly IReadOnlyList<(string Kind, string Value)> _values;

        private DenyList(IReadOnlyList<(string Kind, string Value)> values) => _values = values;

        /// <summary>
        /// The deny list of <paramref name="map"/>'s real values
        /// </summary>
        public static DenyList FromMap(MaskingMap map) =>
            new([.. map.RealValues.Where(real => real.Value.Trim().Length >= Shortest).Distinct()]);

        /// <summary>
        /// Every file under <paramref name="folder"/> holding a real value in its text or its name, by
        /// relative path and kind
        /// </summary>
        public IReadOnlyList<DenyListHit> Check(string folder)
        {
            List<DenyListHit> hits = [];

            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                string text = Read(file);

                foreach (string kind in _values
                    .Where(real => relative.Contains(real.Value, StringComparison.OrdinalIgnoreCase) || text.Contains(real.Value, StringComparison.OrdinalIgnoreCase))
                    .Select(real => real.Kind)
                    .Distinct())
                {
                    hits.Add(new DenyListHit(relative, kind));
                }
            }

            return hits;
        }

        private static string Read(string file)
        {
            if (file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                using GZipStream gzip = new(File.OpenRead(file), CompressionMode.Decompress);
                using StreamReader reader = new(gzip);
                return reader.ReadToEnd();
            }

            return File.ReadAllText(file);
        }
    }
}
