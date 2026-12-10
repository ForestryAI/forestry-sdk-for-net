namespace Forestry.StanForD.Harvesting.Tests.Fixtures
{
    /// <summary>
    /// Stems and logs per masked Harvesting sample before Harvesting moved to a package of its own (StanForD spec 003,
    /// T003, SC-006); the move must not change them
    /// </summary>
    internal static class SampleCounts
    {
        /// <summary>
        /// Each committed sample (`samples/stanford/documents/{contract}/harvesting/{name}.hpr.xml`): stems, logs
        /// </summary>
        public static IReadOnlyDictionary<string, (int Stems, int Logs)> Committed { get; } = new Dictionary<string, (int, int)>
        {
            ["03686400/harvesting/2026-01-14-0725.hpr.xml"] = (2, 6),
            ["03686401/harvesting/2026-01-21-0604.hpr.xml"] = (0, 0),
            ["03687424/harvesting/2026-01-23-0537.hpr.xml"] = (704, 2619),
            ["03690497/harvesting/2026-04-10-0624.hpr.xml"] = (0, 0),
            ["03693568/harvesting/2026-03-10-0722.hpr.xml"] = (0, 0),
            ["03700738/harvesting/2026-02-19-1502.hpr.xml"] = (0, 0),
            ["03700739/harvesting/2026-02-18-1212.hpr.xml"] = (108, 255),
            ["03700740/harvesting/2026-03-02-0703.hpr.xml"] = (0, 0),
        };

        /// <summary>
        /// All local masked Harvesting documents (`.hpr.gz` whole contracts, kept outside git): documents, stems, logs
        /// </summary>
        public static (int Documents, int Stems, int Logs) Local { get; } = (246, 90374, 246544);

        /// <summary>
        /// Distinct stem identifications over the local documents: today's `Id` and, after US2, `MachineKey` + `StemKey`
        /// </summary>
        public const int LocalDistinctStems = 35605;
    }
}
