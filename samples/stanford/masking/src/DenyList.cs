using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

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
    /// chance; a value of digits matches only as a whole number. Files are read as text, <c>.gz</c> unzipped;
    /// file and folder names are checked too. Matching ignores case. In an XML document the elements the
    /// rules call not identifying (software, makes, models, codes) are not read: a masked value that equals
    /// one of theirs, such as a machine's model in a serial number's place, is not a leak.
    /// </remarks>
    public sealed class DenyList
    {
        private const int Shortest = 6;

        private readonly IReadOnlyList<(string Kind, string Value)> _values;

        private readonly IReadOnlySet<string> _notIdentifying;

        private DenyList(IReadOnlyList<(string Kind, string Value)> values, IReadOnlySet<string> notIdentifying)
        {
            _values = values;
            _notIdentifying = notIdentifying;
        }

        /// <summary>
        /// The deny list of <paramref name="map"/>'s real values, with the tool's own rules
        /// </summary>
        public static DenyList FromMap(MaskingMap map) => FromMap(map, MaskingRules.FromTool());

        /// <summary>
        /// The deny list of <paramref name="map"/>'s real values; <paramref name="rules"/> name the elements not read
        /// </summary>
        public static DenyList FromMap(MaskingMap map, MaskingRules rules) =>
            new([.. map.RealValues.Select(real => (real.Kind, real.Value.Trim())).Where(real => real.Item2.Length >= Shortest).Distinct()], rules.NotIdentifying);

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
                string text = relative + "\n" + Read(file);

                foreach (string kind in _values.Where(real => Holds(text, real.Value)).Select(real => real.Kind).Distinct())
                {
                    hits.Add(new DenyListHit(relative, kind));
                }
            }

            return hits;
        }

        /// <summary>
        /// Whether <paramref name="text"/> holds <paramref name="value"/>; digits only as a whole number
        /// </summary>
        private static bool Holds(string text, string value)
        {
            if (!value.All(char.IsAsciiDigit))
            {
                return text.Contains(value, StringComparison.OrdinalIgnoreCase);
            }

            for (int at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + 1, StringComparison.Ordinal))
            {
                int end = at + value.Length;

                if ((at == 0 || !char.IsAsciiDigit(text[at - 1])) && (end == text.Length || !char.IsAsciiDigit(text[end])))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The file's text: an XML document's text and attribute values but the not identifying elements', or
        /// the whole text when it does not load as XML
        /// </summary>
        private string Read(string file)
        {
            string text;

            if (file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                using GZipStream gzip = new(File.OpenRead(file), CompressionMode.Decompress);
                using StreamReader reader = new(gzip);
                text = reader.ReadToEnd();
            }
            else
            {
                text = File.ReadAllText(file);
            }

            XDocument document;

            try
            {
                document = XDocument.Parse(text);
            }
            catch (XmlException)
            {
                return text;
            }

            StringBuilder read = new();

            foreach (XNode node in document.DescendantNodes())
            {
                switch (node)
                {
                    case XElement element:
                        foreach (XAttribute attribute in element.Attributes())
                        {
                            read.Append(attribute.Value).Append('\n');
                        }

                        break;

                    case XText leaf when node.Parent is not XElement parent || !_notIdentifying.Contains(parent.Name.LocalName):
                        read.Append(leaf.Value).Append('\n');
                        break;

                    case XComment comment:
                        read.Append(comment.Value).Append('\n');
                        break;
                }
            }

            return read.ToString();
        }
    }
}
