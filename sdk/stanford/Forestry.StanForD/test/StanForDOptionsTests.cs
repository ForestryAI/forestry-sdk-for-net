using Forestry.Serialization.Xml;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, the tools (#199): what a policy does about a value StanForD does not expect is a setting
    /// (tasks.md T022, R31)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). <see cref="PolicyReaction"/> and the two settings are declared
    /// so the shell compiles; their defaults come with T025. What each reaction does to a document is US2's (#199).
    /// </remarks>
    public sealed class StanForDOptionsTests
    {
        // T022 - R31: fail, warn or ignore, in that order
        [Fact]
        public void PolicyReaction_ItShould_BeFailWarnOrIgnore()
        {
            // Arrange, Act
            string[] names = Enum.GetNames<PolicyReaction>();

            // Assert
            Assert.Equal(["Fail", "Warn", "Ignore"], names);
        }

        // T022 - FR-018, FR-022: a machine key that is not a GUID fails, and a missing contract warns, by default
        [Fact]
        public void StanForDOptions_ByDefault_ItShould_FailAMachineKeyAndWarnAMissingContract()
        {
            // Arrange, Act
            StanForDOptions options = new();

            // Assert
            Assert.Equal(PolicyReaction.Fail, options.MachineKeyNotGuid);
            Assert.Equal(PolicyReaction.Warn, options.ContractNumberMissing);
        }

        // T022 - R31: AddStanForD hands its options to configure, which sets both
        [Fact]
        public void AddStanForD_WithConfigure_ItShould_SetBothSettings()
        {
            // Arrange
            StanForDOptions? configured = null;

            // Act
            new DeserializeXmlOptions().AddStanForD(stanForD =>
            {
                stanForD.MachineKeyNotGuid = PolicyReaction.Ignore;
                stanForD.ContractNumberMissing = PolicyReaction.Fail;
                configured = stanForD;
            });

            // Assert
            Assert.NotNull(configured);
            Assert.Equal(PolicyReaction.Ignore, configured.MachineKeyNotGuid);
            Assert.Equal(PolicyReaction.Fail, configured.ContractNumberMissing);
        }

        // Spec 004 T006 - R44: one options object reads one message, so a second call fails at once and says what to do
        [Fact]
        public void AddStanForD_CalledTwice_ItShould_ThrowSayingToUseOneOptionsObjectPerMessage()
        {
            // Arrange
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddStanForD();

            // Act
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => options.AddStanForD());

            // Assert
            Assert.Contains(nameof(DeserializeXmlOptions), thrown.Message, StringComparison.Ordinal);
            Assert.Contains("per message", thrown.Message, StringComparison.Ordinal);
        }

        // Spec 004 T006 - R44: an options object for each message is how it is meant to be used
        [Fact]
        public void AddStanForD_OnTwoOptionsObjects_ItShould_Work()
        {
            // Arrange
            DeserializeXmlOptions harvesting = new DeserializeXmlOptions().AddStanForD();

            // Act
            Exception? thrown = Record.Exception(() => new DeserializeXmlOptions().AddStanForD());

            // Assert
            Assert.NotNull(harvesting);
            Assert.Null(thrown);
        }
    }
}
