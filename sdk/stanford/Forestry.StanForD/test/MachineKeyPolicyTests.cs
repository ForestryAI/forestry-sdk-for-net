using Forestry.StanForD.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199): StanForD asks for a GUID as the machine key; whether another form fails,
    /// warns or is ignored is a setting, and the key is used as written whatever it says (tasks.md T031, FR-018, FR-019,
    /// quickstart 6)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6), reading <c>Fragments/MachineAndObject.xml</c> with
    /// <c>AddStanForD</c> alone (R35). It fails until T037-T038 read the key and add the policy.
    /// </remarks>
    [Collection(StanForDEventsCollection.Name)]
    public sealed class MachineKeyPolicyTests
    {
        private const string Digits = "123456789012345678";

        // T031 - FR-018: with Fail, a key that is not a GUID stops the document, naming the machine
        [Fact]
        public void MachineKeyNotAGuid_WithFail_ItShould_ThrowNamingTheMachine()
        {
            // Arrange
            string xml = StanForDFragment.WithMachineKey(StanForDFragment.Read(StanForDFragment.MachineAndObject), Digits);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => StanForDFragment.Deserialize(xml, stanForD => stanForD.MachineKeyNotGuid = PolicyReaction.Fail));

            // Assert
            Assert.Contains("EX-H01", exception.Message, StringComparison.Ordinal);
            Assert.Contains("not a GUID", exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(Digits, exception.Message, StringComparison.Ordinal);
        }

        // T031 - FR-018, FR-019: with Warn, one event per machine and document, and the key kept as written
        [Fact]
        public void MachineKeyNotAGuid_WithWarn_ItShould_WarnOnceAndKeepTheKey()
        {
            // Arrange
            string xml = StanForDFragment.WithMachineKey(StanForDFragment.Read(StanForDFragment.MachineAndObject), Digits);
            using StanForDListener listener = new();

            // Act
            List<Machine> machines = StanForDFragment.Deserialize(xml, stanForD => stanForD.MachineKeyNotGuid = PolicyReaction.Warn);

            // Assert
            Assert.Equal(Digits, Assert.Single(machines).MachineKey);
            Assert.Equal(["EX-H01"], Assert.Single(listener.Named("MachineKeyNotGuid")).Payload);
        }

        // T031 - FR-018: with Ignore, nothing is said, and the key kept as written
        [Fact]
        public void MachineKeyNotAGuid_WithIgnore_ItShould_SayNothingAndKeepTheKey()
        {
            // Arrange
            string xml = StanForDFragment.WithMachineKey(StanForDFragment.Read(StanForDFragment.MachineAndObject), Digits);
            using StanForDListener listener = new();

            // Act
            List<Machine> machines = StanForDFragment.Deserialize(xml, stanForD => stanForD.MachineKeyNotGuid = PolicyReaction.Ignore);

            // Assert
            Assert.Equal(Digits, Assert.Single(machines).MachineKey);
            Assert.Empty(listener.Named("MachineKeyNotGuid"));
        }

        // T031 - FR-018, S0: a GUID in any of its forms passes, kept as written, with the strictest setting
        [Theory]
        [InlineData("6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7")]
        [InlineData("{6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7}")]
        [InlineData("6F1D2C3B-4A5E-4F60-8A71-92B3C4D5E6F7")]
        [InlineData("6f1d2c3b4a5e4f608a7192b3c4d5e6f7")]
        public void MachineKeyAGuid_WithFail_ItShould_PassAsWritten(string key)
        {
            // Arrange
            string xml = StanForDFragment.WithMachineKey(StanForDFragment.Read(StanForDFragment.MachineAndObject), key);
            using StanForDListener listener = new();

            // Act
            List<Machine> machines = StanForDFragment.Deserialize(xml, stanForD => stanForD.MachineKeyNotGuid = PolicyReaction.Fail);

            // Assert
            Assert.Equal(key, Assert.Single(machines).MachineKey);
            Assert.Empty(listener.Named("MachineKeyNotGuid"));
        }
    }
}
