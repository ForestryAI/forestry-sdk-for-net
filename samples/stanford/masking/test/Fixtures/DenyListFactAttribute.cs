using Xunit;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// A test needing the staging folder's <c>mapping.json</c> (the real values): skipped unless
    /// <c>STANFORD_STAGING_FOLDER</c> names a folder holding it, so it runs only on the developer's machine
    /// (StanForD spec 002, research R16)
    /// </summary>
    public sealed class DenyListFactAttribute : FactAttribute
    {
        /// <summary>
        /// The environment variable naming the staging folder
        /// </summary>
        public const string Variable = "STANFORD_STAGING_FOLDER";

        public DenyListFactAttribute()
        {
            string? staging = Environment.GetEnvironmentVariable(Variable);

            if (staging is not { Length: > 0 } || !File.Exists(Path.Combine(staging, "mapping.json")))
            {
                Skip = $"{Variable} does not name a staging folder with mapping.json (the deny list runs only where the real values are)";
            }
        }
    }
}
