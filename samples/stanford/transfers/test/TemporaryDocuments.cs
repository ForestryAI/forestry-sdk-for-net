using System.IO.Compression;

namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// A temporary folder laid out as the samples' documents (<c>&lt;folder&gt;/&lt;message&gt;/&lt;file&gt;</c>),
    /// filled from the test's fixtures and deleted afterwards
    /// </summary>
    public sealed class TemporaryDocuments : IDisposable
    {
        private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");

        public TemporaryDocuments()
        {
            Root = Path.Combine(Path.GetTempPath(), $"transfers-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        /// <summary>
        /// Copies a fixture as <paramref name="name"/> under <paramref name="folder"/>/<paramref name="message"/>
        /// </summary>
        public string Add(string folder, string message, string name, string fixture)
        {
            string path = PathOf(folder, message, name);
            File.Copy(Path.Combine(Fixtures, fixture), path);
            return path;
        }

        /// <summary>
        /// Gzips a fixture as <paramref name="name"/> under <paramref name="folder"/>/<paramref name="message"/>
        /// </summary>
        public string AddGzipped(string folder, string message, string name, string fixture)
        {
            string path = PathOf(folder, message, name);

            using FileStream file = File.Create(path);
            using GZipStream gzip = new(file, CompressionLevel.Fastest);
            gzip.Write(File.ReadAllBytes(Path.Combine(Fixtures, fixture)));
            return path;
        }

        /// <summary>
        /// Writes a file of the given text, e.g. a README
        /// </summary>
        public string Write(string name, string text)
        {
            string path = Path.Combine(Root, name);
            File.WriteAllText(path, text);
            return path;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException)
            {
                // left for the system to clean up
            }
        }

        private string PathOf(string folder, string message, string name)
        {
            string directory = Path.Combine(Root, folder, message);
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, name);
        }
    }
}
