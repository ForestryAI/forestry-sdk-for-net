using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 004, R53: an element with nothing in it is a missing one. The reader gives <c>null</c> for an empty
    /// text and 0 for an empty number, so a text came out as <c>null</c> where the member promises an empty one, and an
    /// empty key as 0, in the <c>Id</c> too (tasks.md T070)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it passes once T072 is built
    /// </remarks>
    public sealed class EmptyElementTests
    {
        /// <summary>
        /// The first <paramref name="element"/> after the first <paramref name="parent"/> starts, replaced
        /// </summary>
        /// <param name="xml">The document</param>
        /// <param name="parent">An element around it, e.g. "ObjectDefinition"</param>
        /// <param name="element">The element, with or without attributes</param>
        /// <param name="replacement">A regular expression replacement; <c>$1</c> is the start tag</param>
        private static string Replace(string xml, string parent, string element, string replacement)
        {
            Match start = Regex.Match(xml, $@"<{parent}[\s>]");
            Regex found = new($@"(<{element}(?:\s[^>]*)?>)[^<]*</{element}>");
            Assert.True(start.Success && found.IsMatch(xml, start.Index), $"The fragment has no {element} in a {parent}.");

            return found.Replace(xml, replacement, 1, start.Index);
        }

        private static string Emptied(string xml, string parent, string element) => Replace(xml, parent, element, $"$1</{element}>");

        private static List<Telemetry> Read(string xml) =>
            [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting(harvesting => harvesting.ContractNumberMissing = PolicyReaction.Ignore))];

        /// <summary>
        /// A text member of every stem and log that has it
        /// </summary>
        private static object?[] Values(IEnumerable<Telemetry> telemetries, string member) =>
        [
            .. telemetries
                .Select(telemetry => (Telemetry: telemetry, Member: telemetry.GetType().GetProperty(member)))
                .Where(found => found.Member is not null)
                .Select(found => found.Member!.GetValue(found.Telemetry)),
        ];

        // T070 - R53: every text copied from the machine and the definitions, on stems and logs
        [Theory]
        [InlineData("Machine", "MachineOwnerID", "MachineOwnerID", 5)]
        [InlineData("LoggingContractor", "BusinessID", "LoggingContractorBusinessID", 5)]
        [InlineData("OperatorDefinition", "OperatorUserID", "OperatorUserID", 5)]
        [InlineData("OperatorDefinition", "BusinessName", "OperatorBusinessName", 5)]
        [InlineData("SpeciesGroupDefinition", "SpeciesGroupUserID", "SpeciesGroupUserID", 5)]
        [InlineData("SpeciesGroupDefinition", "SpeciesGroupName", "SpeciesGroupName", 5)]
        [InlineData("SpeciesGroupDefinition", "SpeciesGroupInfo", "SpeciesGroupInfo", 5)]
        [InlineData("SpeciesGroupDefinition", "SpeciesGroupVersion", "SpeciesGroupVersion", 5)]
        [InlineData("ObjectDefinition", "ObjectUserID", "ObjectUserID", 5)]
        [InlineData("ObjectDefinition", "ObjectName", "ObjectName", 5)]
        [InlineData("ObjectDefinition", "ContractNumber", "OperationalContractNumber", 5)]
        [InlineData("SubObject", "SubObjectUserID", "SubObjectUserID", 5)]
        [InlineData("SubObject", "SubObjectName", "SubObjectName", 5)]
        [InlineData("ProductDefinition", "ProductName", "ProductName", 3)]
        [InlineData("ProductDefinition", "ProductInfo", "ProductInfo", 3)]
        [InlineData("ProductDefinition", "ProductVersion", "ProductVersion", 3)]
        [InlineData("ProductDefinition", "ProductUserID", "ProductUserID", 3)]
        [InlineData("ProductDestination", "BusinessName", "ProductDestinationBusinessName", 3)]
        [InlineData("ProductDestination", "BusinessID", "ProductDestinationBusinessID", 3)]
        public void EmptyText_ItShould_BeEmptyNotNull(string parent, string element, string member, int metrics)
        {
            // Arrange
            string xml = Emptied(Fragment.Read(Fragment.MinimalHarvesting), parent, element);

            // Act
            object?[] values = Values(Read(xml), member);

            // Assert
            Assert.Equal(metrics, values.Length);
            Assert.All(values, value => Assert.Equal(string.Empty, value));
        }

        // T070 - R53: the short way to write an empty element is read the same
        [Fact]
        public void SelfClosingText_ItShould_BeEmptyNotNull()
        {
            // Arrange
            string xml = Replace(Fragment.Read(Fragment.MinimalHarvesting), "Machine", "MachineOwnerID", "<MachineOwnerID />");

            // Act
            object?[] values = Values(Read(xml), "MachineOwnerID");

            // Assert
            Assert.Equal(5, values.Length);
            Assert.All(values, value => Assert.Equal(string.Empty, value));
        }

        // T070 - R53: in JSON Lines too, where null and "" were mixed in one column
        [Fact]
        public void EmptyText_WrittenAsJsonLines_ItShould_BeAnEmptyText()
        {
            // Arrange
            Telemetry stem = Read(Emptied(Fragment.Read(Fragment.MinimalHarvesting), "Machine", "MachineOwnerID")).First(telemetry => telemetry is Stem);
            using MemoryStream output = new();

            // Act
            TelemetrySerialization.Serialize((Stem)stem, output, new SerializeJsonLinesOptions().AddHarvesting());
            using JsonDocument line = JsonDocument.Parse(Encoding.UTF8.GetString(output.ToArray()));

            // Assert
            Assert.Equal(JsonValueKind.String, line.RootElement.GetProperty("MachineOwnerID").ValueKind);
            Assert.Equal(string.Empty, line.RootElement.GetProperty("MachineOwnerID").GetString());
        }

        // T070 - R53, S0: without these a stem or log has no identity or no time. Read as 0 or the year 1, two stems would
        // get the same Id, and one would disappear when copies are removed
        [Theory]
        [InlineData("Stem", "StemKey", false)]
        [InlineData("Stem", "StemKey", true)]
        [InlineData("Log", "LogKey", false)]
        [InlineData("Log", "LogKey", true)]
        [InlineData("HarvestedProductionHeader", "CreationDate", false)]
        [InlineData("HarvestedProductionHeader", "CreationDate", true)]
        public void EmptyOrMissingKeyOrTime_ItShould_FailNamingIt(string parent, string element, bool missing)
        {
            // Arrange
            string fragment = Fragment.Read(Fragment.MinimalHarvesting);
            string xml = missing ? Replace(fragment, parent, element, string.Empty) : Emptied(fragment, parent, element);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains(element, exception.Message, StringComparison.Ordinal);
        }

        // T070 - R53, S0: a stem without logs has no log to fail for it
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void StemWithoutLogsAndKey_ItShould_FailNamingTheKey(bool missing)
        {
            // Arrange
            string fragment = Regex.Replace(Fragment.Read(Fragment.MinimalHarvesting), "<Log>.*?</Log>", string.Empty, RegexOptions.Singleline);
            string xml = missing ? Replace(fragment, "Stem", "StemKey", string.Empty) : Emptied(fragment, "Stem", "StemKey");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("StemKey", exception.Message, StringComparison.Ordinal);
        }

        // T070 - R53: the message says which stem the log is in, so it can be found in a document of thousands
        [Fact]
        public void LogWithoutKey_ItShould_NameItsStem()
        {
            // Arrange
            string xml = Replace(Fragment.Read(Fragment.MinimalHarvesting), "Log", "LogKey", string.Empty);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("Stem 619254", exception.Message, StringComparison.Ordinal);
        }
    }
}
