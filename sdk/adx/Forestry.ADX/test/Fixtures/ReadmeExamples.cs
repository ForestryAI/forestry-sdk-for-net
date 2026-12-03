using System.Text.RegularExpressions;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// README examples held by tests, between <c>// README: name</c> and <c>// END README</c>, and the READMEs showing them
    /// </summary>
    /// <remarks>
    /// Both are copied to <c>Readme/</c> in the output: CI builds deterministically, so source paths are not usable there.
    /// </remarks>
    public static class ReadmeExamples
    {
        /// <summary>
        /// The examples of a copied test file by name, without their common indentation
        /// </summary>
        public static IReadOnlyDictionary<string, string> Read(string testFile)
        {
            Dictionary<string, string> examples = [];
            MatchCollection matches = Regex.Matches(
                ReadText(testFile),
                @"^[ \t]*// README: (?<name>[^\n]+)\n(?<body>.*?)^[ \t]*// END README",
                RegexOptions.Multiline | RegexOptions.Singleline);

            foreach (Match match in matches)
            {
                string[] lines = match.Groups["body"].Value.TrimEnd('\n').Split('\n');
                int indent = lines.Where(line => line.Trim().Length > 0).Min(line => line.Length - line.TrimStart().Length);
                examples[match.Groups["name"].Value.Trim()] = string.Join(
                    "\n", lines.Select(line => line.Length >= indent ? line[indent..].TrimEnd() : line.TrimEnd()));
            }

            return examples;
        }

        /// <summary>
        /// The text of a copied file, with line feeds
        /// </summary>
        public static string ReadText(string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Readme", file)).Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
