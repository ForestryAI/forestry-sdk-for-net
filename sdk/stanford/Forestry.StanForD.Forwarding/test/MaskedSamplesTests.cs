using System.Reflection;
using Forestry.Serialization;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: the masked samples are read with the defaults, and missing is told from 0 in them
    /// (tasks.md T040, SC-001 to SC-003, quickstart rows 1-4 and 13). User Story 3: which objects have ended (T044, SC-004)
    /// </summary>
    /// <remarks>
    /// The expected numbers were first counted straight from the XML, without this package. Only one document per contract
    /// is committed; the rest are on the developer's machine, so the totals are checked there.
    /// </remarks>
    public sealed class MaskedSamplesTests
    {
        private const int LocalDocuments = 217;

        private static List<Telemetry> Read(IEnumerable<(string Name, string Xml)> documents) =>
            [.. documents.SelectMany(document => Fragments.Fragment.Deserialize(document.Xml))];

        /// <summary>
        /// Every partial load and object end of the local documents, read once for the tests that need them
        /// </summary>
        private static readonly Lazy<(int Documents, List<PartialLoad> PartialLoads, List<ObjectEnd> Ends)> s_local = new(() =>
        {
            int documents = 0;
            List<Telemetry> telemetries = Read(RealDocuments.Read(null, RealDocuments.SamplesFolder).Select(document =>
            {
                documents++;
                return document;
            }));
            return (documents, [.. telemetries.OfType<PartialLoad>()], [.. telemetries.OfType<ObjectEnd>()]);
        });

        /// <summary>
        /// One of each partial load, its latest copy
        /// </summary>
        private static List<PartialLoad> WithoutCopies(IEnumerable<PartialLoad> partialLoads) =>
            [.. partialLoads.GroupBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey)).Select(copies => copies.MaxBy(copy => copy.ForwardingCreationTime)!)];

        // T040 - SC-001: every committed document, one per contract, is read with the defaults. The
        // first, 03686400, is from before any load was driven, so it gives no partial load
        [Fact]
        public void CommittedSamples_ItShould_BeReadWithTheDefaults()
        {
            // Arrange
            string[] paths = Directory.GetFiles(RealDocuments.SamplesFolder!, "*.fpr.xml", SearchOption.AllDirectories);

            // Act
            List<Telemetry> telemetries = Read(paths.Select(path => (path, File.ReadAllText(path))));
            List<PartialLoad> partialLoads = [.. telemetries.OfType<PartialLoad>()];

            // Assert
            Assert.Equal(6, paths.Length);
            Assert.Equal(8, partialLoads.Count);
            Assert.Equal(
                ["03686401", "03687424", "03690497", "03700738", "03700739"],
                partialLoads.Select(partialLoad => partialLoad.OperationalContractNumber).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
            Assert.All(partialLoads, partialLoad => Assert.Equal(("m3", "kg"), (partialLoad.VolumeUnit, partialLoad.WeightUnit)));
            Assert.All(partialLoads, partialLoad => Assert.NotNull(partialLoad.VolumeUnderBark));
            Assert.Equal(["03686401"], telemetries.OfType<ObjectEnd>().Select(end => end.OperationalContractNumber));
        }

        // T040 - SC-001 to SC-003, quickstart rows 1-4 and 13, over every local masked document
        [LocalSamplesFact(LocalDocuments)]
        public void LocalSamples_ItShould_GiveTheCountsTakenFromTheXml()
        {
            // Arrange, Act
            (int documents, List<PartialLoad> all, _) = s_local.Value;
            List<PartialLoad> partialLoads = WithoutCopies(all);

            // Assert: row 1
            Assert.Equal((LocalDocuments, 5755, 371), (documents, all.Count, partialLoads.Count));
            Assert.Equal(242, partialLoads.Select(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey)).Distinct().Count());

            // Row 3
            Assert.Equal(45, partialLoads.Select(partialLoad => (
                partialLoad.OperationalContractNumber, partialLoad.LocationKey, partialLoad.DeliveryInfo, partialLoad.DeliveryDestination)).Distinct().Count());

            // Row 4: missing is null, and a written 0 is 0
            Assert.Equal(265, partialLoads.Count(partialLoad => partialLoad.VolumeOverBark is null));
            Assert.Equal(55, partialLoads.Count(partialLoad => partialLoad.LocationLatitude is null));
            Assert.Equal(55, partialLoads.Count(partialLoad => partialLoad.LocationLongitude is null));
            Assert.Equal(55, partialLoads.Count(partialLoad => partialLoad.CoordinateReferenceSystem is null));
            Assert.Equal(18, partialLoads.Count(partialLoad => partialLoad.VolumeUnderBark == 0m));
            Assert.Equal(0, partialLoads.Count(partialLoad => partialLoad.VolumeUnderBark is null));

            // Row 13
            Assert.All(partialLoads, partialLoad => Assert.Equal(("m3", "kg"), (partialLoad.VolumeUnit, partialLoad.WeightUnit)));
        }

        // T044 - SC-004, quickstart row 5: 5 of the 6 contracts have ended, each said once, in its last document
        [LocalSamplesFact(LocalDocuments)]
        public void LocalSamples_ItShould_GiveFiveEndsOnFiveContracts()
        {
            // Arrange, Act
            List<ObjectEnd> ends = s_local.Value.Ends;

            // Assert
            Assert.Equal(
                ["03686401", "03687424", "03690497", "03700738", "03700739"],
                ends.Select(end => end.OperationalContractNumber).Order(StringComparer.Ordinal));
        }

        // T049 - FR-009: 242 trips, 135 with a distance. Counted on every partial load, it would be 22.6 km too much
        [LocalSamplesFact(LocalDocuments)]
        public void DistanceInLocalSamples_ItShould_BeCountedOncePerTrip()
        {
            // Arrange
            List<PartialLoad> partialLoads = WithoutCopies(s_local.Value.PartialLoads);

            // Act
            List<PartialLoad> trips = [.. partialLoads.DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey))];

            // Assert
            Assert.Equal((242, 135), (trips.Count, trips.Count(trip => trip.DistanceFromLastUnloading is not null)));
            Assert.Equal(196_955, trips.Sum(trip => trip.DistanceFromLastUnloading));
            Assert.Equal(219_553, partialLoads.Sum(partialLoad => partialLoad.DistanceFromLastUnloading));
        }

        // T040 - FR-004, quickstart row 2: copies of a partial load differ only in when their document was created
        [LocalSamplesFact(LocalDocuments)]
        public void CopiesInLocalSamples_ItShould_DifferOnlyInCreationTime()
        {
            // Arrange
            PropertyInfo[] members =
            [
                .. typeof(PartialLoad).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(member => member.Name != nameof(PartialLoad.ForwardingCreationTime)),
            ];

            // Act
            List<PartialLoad> all = s_local.Value.PartialLoads;
            string[] differing =
            [
                .. all.GroupBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey))
                    .SelectMany(copies => members.Where(member => copies.Select(member.GetValue).Distinct().Skip(1).Any()))
                    .Select(member => member.Name)
                    .Distinct(StringComparer.Ordinal),
            ];

            // Assert
            Assert.Empty(differing);
        }
    }

    /// <summary>
    /// A test over the local masked documents: skipped unless <c>samples/stanford/documents</c> holds the compressed whole
    /// contracts, which only the developer's machine has
    /// </summary>
    public sealed class LocalSamplesFactAttribute : FactAttribute
    {
        public LocalSamplesFactAttribute(int documents)
        {
            string? samples = RealDocuments.SamplesFolder;
            int compressed = samples is null ? 0 : Directory.EnumerateFiles(samples, "*.fpr.gz", SearchOption.AllDirectories).Count();

            if (compressed < documents)
            {
                Skip = $"samples/stanford/documents holds {compressed} compressed Forwarding documents, not the {documents} local ones.";
            }
        }
    }
}
