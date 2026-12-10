using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199): Harvesting's own defaults for Forestry.StanForD's two settings, passed on
    /// to its policies (tasks.md T033, FR-018, FR-022)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). The settings are declared so the shell compiles; their
    /// defaults and their use come with T043, the machine key policy with T038.
    /// </remarks>
    public sealed class HarvestingOptionsTests
    {
        private static readonly string Key = Fragment.MachineKey.ToString("D");

        private static string WithDigitsAsMachineKey() =>
            Fragment.Read(Fragment.MinimalHarvesting)
                .Replace($"<MachineKey>{Key}</MachineKey>", "<MachineKey>123456789012345678</MachineKey>", StringComparison.Ordinal);

        // T033 - FR-018, FR-022: ignore a machine key's form, warn of a missing contract, fail an unmatched category
        [Fact]
        public void HarvestingOptions_ByDefault_ItShould_IgnoreTheKeysFormWarnOfAMissingContractAndFailUnmatched()
        {
            // Arrange, Act
            HarvestingOptions options = new();

            // Assert
            Assert.Equal(PolicyReaction.Ignore, options.MachineKeyNotGuid);
            Assert.Equal(PolicyReaction.Warn, options.ContractNumberMissing);
            Assert.Equal(UnmatchedOccurrence.Fail, options.Unmatched);
        }

        // T033 - FR-018: with Harvesting's defaults an 18-digit machine key deserializes
        [Fact]
        public void EighteenDigitMachineKey_WithDefaults_ItShould_Deserialize()
        {
            // Arrange
            string xml = WithDigitsAsMachineKey();

            // Act
            List<Telemetry> telemetries = [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting())];

            // Assert
            Assert.Equal(2, telemetries.OfType<Stem>().Count());
        }

        // T033 - FR-018: AddHarvesting passes MachineKeyNotGuid on, so Fail stops the same document
        [Fact]
        public void EighteenDigitMachineKey_WithFail_ItShould_Throw()
        {
            // Arrange
            string xml = WithDigitsAsMachineKey();
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting(harvesting => harvesting.MachineKeyNotGuid = PolicyReaction.Fail);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => TelemetrySerialization.Deserialize(xml, options).ToList());

            // Assert
            Assert.Contains("not a GUID", exception.Message, StringComparison.Ordinal);
        }

        // T033 - FR-022: AddHarvesting passes ContractNumberMissing on, so Fail stops a document with an object
        // without a contract
        [Fact]
        public void ObjectWithoutContract_WithFail_ItShould_Throw()
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalHarvesting), "ContractNumber");
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting(harvesting => harvesting.ContractNumberMissing = PolicyReaction.Fail);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => TelemetrySerialization.Deserialize(xml, options).ToList());

            // Assert
            Assert.Contains("283", exception.Message, StringComparison.Ordinal);
            Assert.Contains(nameof(ObjectDefinition.ContractNumber), exception.Message, StringComparison.Ordinal);
        }
    }
}
