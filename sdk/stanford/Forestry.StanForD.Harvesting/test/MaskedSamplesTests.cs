using System.Globalization;
using System.Xml.Linq;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 2 (#155): a masked sample gives the same stems and logs, with the same
    /// measurements, as its original (tasks.md T024, US2-3, SC-004)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). It needs the originals, so it runs only on the
    /// developer's machine, with <c>STANFORD_HPR_FOLDER</c> naming a folder of real Harvesting documents
    /// (<see cref="OriginalDocumentFactAttribute"/>); skipped in CI. A masked sample is named by its creation
    /// time (research R15), so it is paired with the original created in the same minute. Only measurements
    /// are compared, never a masked value, and a failure names the masked sample, never the original.
    /// </remarks>
    public sealed class MaskedSamplesTests
    {
        /// <summary>
        /// A document's creation time as a masked sample is named: <c>yyyy-MM-dd-HHmm</c>
        /// </summary>
        private static string? Created(string xml)
        {
            string? text = XDocument.Parse(xml).Descendants().FirstOrDefault(element => element.Name.LocalName == "CreationDate")?.Value;
            return text is not null && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset created)
                ? created.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)
                : null;
        }

        private static List<Telemetry> Telemetries(string xml) =>
            [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting())];

        // T024 - US2-3, SC-004: per masked sample with its original at hand, as many stems and logs, and the
        // same diameters, lengths and volumes; the contract is not the original's
        [OriginalDocumentFact]
        public void MaskedSamples_AgainstTheirOriginals_ItShould_GiveTheSameStemsAndLogs()
        {
            // Arrange
            Dictionary<string, string> originals = [];

            foreach ((_, string xml) in RealDocuments.Read(RealDocuments.Folder, null))
            {
                if (Created(xml) is string created)
                {
                    originals.TryAdd(created, xml);
                }
            }

            List<(string Name, string Masked, string Original)> pairs =
            [
                .. RealDocuments.Read(null, RealDocuments.SamplesFolder)
                    .Select(sample => (sample.Name, sample.Xml, Created: Path.GetFileName(sample.Name).Split('.')[0]))
                    .Where(sample => originals.ContainsKey(sample.Created))
                    .Select(sample => (sample.Name, sample.Xml, originals[sample.Created])),
            ];

            // Act, Assert
            Assert.NotEmpty(pairs);   // the folder holds the originals of at least one sample

            foreach ((string name, string masked, string original) in pairs)
            {
                List<Telemetry> before = Telemetries(original);
                List<Telemetry> after = Telemetries(masked);

                Assert.True(before.OfType<Stem>().Count() == after.OfType<Stem>().Count(), $"{name}: not as many stems as its original");
                Assert.True(before.OfType<Log>().Count() == after.OfType<Log>().Count(), $"{name}: not as many logs as its original");
                Assert.True(
                    before.OfType<Stem>().Select(stem => stem.DBH).SequenceEqual(after.OfType<Stem>().Select(stem => stem.DBH)),
                    $"{name}: a stem's DBH differs from its original's");
                Assert.True(
                    before.OfType<Log>().Select(Measurements).SequenceEqual(after.OfType<Log>().Select(Measurements)),
                    $"{name}: a log's measurements differ from its original's");
                Assert.True(
                    before.OfType<Stem>().Select(stem => stem.OperationalContractNumber).Distinct().Intersect(after.OfType<Stem>().Select(stem => stem.OperationalContractNumber)).Any() is false,
                    $"{name}: holds its original's contract number");
            }
        }

        /// <summary>
        /// The measurements masking must not change
        /// </summary>
        private static (decimal, decimal, int, int, int, int, int) Measurements(Log log) => (
            log.MachineVolumeOverBark,
            log.MachineVolumeUnderBark,
            log.MachineLength,
            log.MachineDiameterButtOverBark,
            log.MachineDiameterMidOverBark,
            log.MachineDiameterTopOverBark,
            log.MachineDiameterTopUnderBark);
    }

    /// <summary>
    /// A test comparing masked samples with real originals: skipped unless <c>STANFORD_HPR_FOLDER</c> names a
    /// folder of real Harvesting documents (only on the developer's machine)
    /// </summary>
    public sealed class OriginalDocumentFactAttribute : FactAttribute
    {
        public OriginalDocumentFactAttribute()
        {
            if (RealDocuments.Folder is null)
            {
                Skip = $"{RealDocuments.FolderVariable} is not set to a folder of the real originals.";
            }
        }
    }
}
