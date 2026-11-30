using System.Globalization;
using System.Xml.Linq;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// The handwritten fragments (tasks.md T007) and helpers the masking tests share
    /// </summary>
    internal static class Fragment
    {
        public static readonly XNamespace StanForD = "urn:skogforsk:stanford2010";

        /// <summary>
        /// A fragment's text, as written
        /// </summary>
        public static string Text(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fragments", name));

        /// <summary>
        /// A fragment loaded as masking loads documents, whitespace kept (research R15)
        /// </summary>
        public static XDocument Load(string name) => XDocument.Parse(Text(name), LoadOptions.PreserveWhitespace);

        /// <summary>
        /// The text of every element named <paramref name="name"/>, in document order
        /// </summary>
        public static IReadOnlyList<string> Values(XDocument document, string name) =>
            [.. document.Descendants(StanForD + name).Select(element => element.Value)];

        /// <summary>
        /// The first element named <paramref name="name"/>'s text
        /// </summary>
        public static string Value(XDocument document, string name) => Values(document, name)[0];

        /// <summary>
        /// Stem coordinates as signed (latitude, longitude, altitude), in document order: StanForD writes
        /// positive numbers with a category, so South and West are negative here
        /// </summary>
        public static IReadOnlyList<(double Latitude, double Longitude, double Altitude)> StemCoordinates(XDocument document) =>
        [
            .. document.Descendants(StanForD + "StemCoordinates").Select(coordinates => (
                Signed(coordinates.Element(StanForD + "Latitude")!, "latitudeCategory", "South"),
                Signed(coordinates.Element(StanForD + "Longitude")!, "longitudeCategory", "West"),
                double.Parse(coordinates.Element(StanForD + "Altitude")!.Value, CultureInfo.InvariantCulture)))
        ];

        private static double Signed(XElement element, string category, string negative)
        {
            double value = double.Parse(element.Value, CultureInfo.InvariantCulture);
            return element.Attribute(category)?.Value == negative ? -value : value;
        }

        /// <summary>
        /// The great-circle distance in metres (haversine, mean earth radius)
        /// </summary>
        public static double Distance((double Latitude, double Longitude, double Altitude) a, (double Latitude, double Longitude, double Altitude) b)
        {
            const double Radius = 6_371_008.8;
            double latitude = double.DegreesToRadians(b.Latitude - a.Latitude);
            double longitude = double.DegreesToRadians(b.Longitude - a.Longitude);
            double h = Math.Pow(Math.Sin(latitude / 2), 2)
                + Math.Cos(double.DegreesToRadians(a.Latitude)) * Math.Cos(double.DegreesToRadians(b.Latitude)) * Math.Pow(Math.Sin(longitude / 2), 2);
            return 2 * Radius * Math.Asin(Math.Sqrt(h));
        }

        /// <summary>
        /// The initial bearing from <paramref name="a"/> to <paramref name="b"/>, in degrees from north
        /// </summary>
        public static double Bearing((double Latitude, double Longitude, double Altitude) a, (double Latitude, double Longitude, double Altitude) b)
        {
            double latitudeA = double.DegreesToRadians(a.Latitude);
            double latitudeB = double.DegreesToRadians(b.Latitude);
            double longitude = double.DegreesToRadians(b.Longitude - a.Longitude);
            double y = Math.Sin(longitude) * Math.Cos(latitudeB);
            double x = Math.Cos(latitudeA) * Math.Sin(latitudeB) - Math.Sin(latitudeA) * Math.Cos(latitudeB) * Math.Cos(longitude);
            return (double.RadiansToDegrees(Math.Atan2(y, x)) + 360) % 360;
        }

        /// <summary>
        /// The repository's root: the nearest folder above the test assembly holding <c>samples/</c> and <c>sdk/</c>
        /// </summary>
        public static string RepositoryRoot()
        {
            DirectoryInfo? folder = new(AppContext.BaseDirectory);

            while (folder is not null && !(Directory.Exists(System.IO.Path.Combine(folder.FullName, "samples")) && Directory.Exists(System.IO.Path.Combine(folder.FullName, "sdk"))))
            {
                folder = folder.Parent;
            }

            return folder?.FullName ?? throw new InvalidOperationException("The repository's root was not found above the test assembly.");
        }

        /// <summary>
        /// Mask the fragment <paramref name="name"/> in memory, with the tool's own rules (<c>rules.json</c>), and
        /// return it before and after
        /// </summary>
        /// <remarks>
        /// Nothing is read from or written to disk but the fragment itself. <paramref name="map"/> collects every
        /// real value met and the mask it got, as <c>mapping.json</c> does in a real run, so passing the same map
        /// to two calls masks shared values the same way.
        /// </remarks>
        public static (XDocument Original, XDocument Masked) MaskInMemory(string name, MaskingMap map)
        {
            XDocument original = Load(name);
            XDocument masked = new DocumentMasker(MaskingRules.FromTool(), map).Mask(Load(name));
            return (original, masked);
        }
    }

    /// <summary>
    /// A new, empty folder under the system's temporary folder for one test, deleted with everything in it when
    /// disposed: tests create it with <c>using</c>, so it is gone when the test ends, passed or failed
    /// </summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        /// <summary>
        /// A new, empty folder, deleted when the returned value is disposed
        /// </summary>
        public static TemporaryFolder Create() => new(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "forestry-masking-" + Guid.NewGuid().ToString("N")));

        private TemporaryFolder(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
