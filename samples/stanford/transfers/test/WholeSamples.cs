using Xunit;

namespace Forestry.Samples.StanForD.Transfers.Tests
{
    /// <summary>
    /// The masked contracts as a whole: their compressed documents (<c>.gz</c>) are ignored by git and stay on the
    /// developer's machine, where masking writes them; the repository holds one small document per kind (samples
    /// README, "Layout"). Tests of the whole contracts run there and are skipped elsewhere, e.g. in CI
    /// </summary>
    public static class WholeSamples
    {
        public static string Documents { get; } = Path.Combine(TestRepository.Root, "samples", "stanford", "documents");

        public static bool Present { get; } =
            Directory.Exists(Documents) && Directory.EnumerateFiles(Documents, "*.gz", SearchOption.AllDirectories).Any();

        public const string SkipReason = "The masked contracts' .gz documents are not here: they stay on the developer's machine (samples/stanford/README.md, Layout).";
    }

    /// <summary>
    /// A test of the whole masked contracts, skipped where their <c>.gz</c> documents are not
    /// </summary>
    public sealed class WholeSamplesFactAttribute : FactAttribute
    {
        public WholeSamplesFactAttribute()
        {
            if (!WholeSamples.Present)
            {
                Skip = WholeSamples.SkipReason;
            }
        }
    }

    /// <inheritdoc cref="WholeSamplesFactAttribute"/>
    public sealed class WholeSamplesTheoryAttribute : TheoryAttribute
    {
        public WholeSamplesTheoryAttribute()
        {
            if (!WholeSamples.Present)
            {
                Skip = WholeSamples.SkipReason;
            }
        }
    }
}
