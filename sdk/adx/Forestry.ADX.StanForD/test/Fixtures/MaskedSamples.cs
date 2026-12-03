namespace Forestry.ADX.StanForD.Tests.Fixtures
{
    /// <summary>
    /// The repository's masked Harvesting documents, never real ones (constitution A4):
    /// <c>samples/stanford/documents/&lt;masked contract&gt;/harvesting/*.hpr.xml</c>. Only plain XML is committed,
    /// so every machine and CI read the same documents.
    /// </summary>
    public static class MaskedSamples
    {
        /// <summary>
        /// The paths of the documents, in a fixed order
        /// </summary>
        public static IReadOnlyList<string> Harvesting { get; } = Find();

        private static string[] Find()
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                string documents = Path.Combine(folder.FullName, "samples", "stanford", "documents");

                if (Directory.Exists(documents))
                {
                    return [.. Directory.EnumerateFiles(documents, "*.hpr.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
                }
            }

            throw new DirectoryNotFoundException("samples/stanford/documents is not above the test assembly");
        }
    }
}
