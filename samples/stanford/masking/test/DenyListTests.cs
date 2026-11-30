using System.IO.Compression;
using Xunit;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 1 (#155): no sample holds a real value (tasks.md T013, FR-016, S1,
    /// research R16)
    /// </summary>
    /// <remarks>
    /// The committed samples are checked against <c>mapping.json</c> at the top of the staging folder named by
    /// <c>STANFORD_STAGING_FOLDER</c>, on the developer's machine only (the real values never leave it); skipped
    /// elsewhere. The other tests prove the check itself with made-up values.
    /// </remarks>
    public sealed class DenyListTests
    {
        // T013 - US1-5, SC-001: every committed sample, unzipped, and every file and folder name
        [DenyListFact]
        public void Check_ForTheCommittedSamples_ItShould_FindNoRealValue()
        {
            // Arrange
            MaskingMap map = MaskingMap.Load(Path.Combine(Environment.GetEnvironmentVariable(DenyListFactAttribute.Variable)!, "mapping.json"));
            string documents = Path.Combine(Fragment.RepositoryRoot(), "samples", "stanford", "documents");

            // Act
            IReadOnlyList<DenyListHit> hits = DenyList.FromMap(map).Check(documents);

            // Assert
            Assert.Empty(hits);
        }

        // T013 - US1-5: a planted value is found in a file's text, named by file and kind, never by value
        [Fact]
        public void Check_ForAPlantedValue_ItShould_NameTheFileAndKindButNotTheValue()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            MaskingMap map = new();
            Fragment.MaskInMemory("Harvesting.xml", map);   // fills the map with the fragment's real values, the deny list
            Directory.CreateDirectory(Path.Combine(folder.Path, "contract", "harvesting"));
            string file = Path.Combine(folder.Path, "contract", "harvesting", "planted.hpr.xml");
            File.WriteAllText(file, "<x>Tilda Testberg</x>");

            // Act
            DenyListHit hit = Assert.Single(DenyList.FromMap(map).Check(folder.Path));

            // Assert
            Assert.EndsWith("planted.hpr.xml", hit.File);
            Assert.Equal("LastName", hit.Kind);
            Assert.DoesNotContain("Testberg", hit.ToString());
        }

        // T013 - inside a .gz, and in a file name
        [Fact]
        public void Check_ForAValueInAGzipOrAName_ItShould_FindIt()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            MaskingMap map = new();
            Fragment.MaskInMemory("Harvesting.xml", map);   // fills the map with the fragment's real values, the deny list

            using (GZipStream gzip = new(File.Create(Path.Combine(folder.Path, "a.hpr.gz")), CompressionLevel.Optimal))
            using (StreamWriter writer = new(gzip))
            {
                writer.Write("<x>Exempelskog Entreprenad AB</x>");
            }

            File.WriteAllText(Path.Combine(folder.Path, "Provsson.hpr.xml"), "<x/>");

            // Act
            IReadOnlyList<DenyListHit> hits = DenyList.FromMap(map).Check(folder.Path);

            // Assert
            Assert.Contains(hits, hit => hit.File.EndsWith("a.hpr.gz", StringComparison.Ordinal));
            Assert.Contains(hits, hit => hit.File.EndsWith("Provsson.hpr.xml", StringComparison.Ordinal));
        }

        // T013 - R16: digits match only as a whole number, not inside a longer one
        [Fact]
        public void Check_ForDigitsInsideALongerNumber_ItShould_NotFindThem()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            MaskingMap map = new();
            Fragment.MaskInMemory("Harvesting.xml", map);   // the contract 10000001 is on the list
            File.WriteAllText(Path.Combine(folder.Path, "inside.hpr.xml"), "<x>0.0310000001</x>");
            File.WriteAllText(Path.Combine(folder.Path, "whole.hpr.xml"), "<x>10000001</x>");

            // Act
            IReadOnlyList<DenyListHit> hits = DenyList.FromMap(map).Check(folder.Path);

            // Assert
            DenyListHit hit = Assert.Single(hits);
            Assert.Equal(("whole.hpr.xml", "ContractNumber"), (hit.File, hit.Kind));
        }

        // T013 - R16: the elements naming software, makes and models are not read
        [Fact]
        public void Check_ForAValueInANotIdentifyingElement_ItShould_NotFindIt()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            MaskingMap map = new();
            Fragment.MaskInMemory("Harvesting.xml", map);
            File.WriteAllText(Path.Combine(folder.Path, "model.hpr.xml"), "<Machine><MachineBaseModel>EX-H01</MachineBaseModel></Machine>");

            // Act
            IReadOnlyList<DenyListHit> hits = DenyList.FromMap(map).Check(folder.Path);

            // Assert
            Assert.Empty(hits);
        }

        // T013 - R16: short values are not on the list, so chance matches do not fail
        [Fact]
        public void Check_ForAShortRealValue_ItShould_NotFindIt()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            MaskingMap map = new();
            Fragment.MaskInMemory("Harvesting.xml", map);   // fills the map with the fragment's real values, the deny list
            File.WriteAllText(Path.Combine(folder.Path, "short.hpr.xml"), "<x>Olle</x>");   // a 4-character first name

            // Act
            IReadOnlyList<DenyListHit> hits = DenyList.FromMap(map).Check(folder.Path);

            // Assert
            Assert.Empty(hits);
        }
    }
}
