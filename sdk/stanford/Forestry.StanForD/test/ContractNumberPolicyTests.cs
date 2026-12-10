using Forestry.StanForD.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199): StanForD allows an object without a contract number, the Swedish market
    /// requires one; whether that fails, warns or is ignored is a setting (tasks.md T032, FR-022, quickstart 8)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6), reading <c>Fragments/MachineAndObject.xml</c> with
    /// <c>AddStanForD</c> alone (R35): object 283 has a contract, object 284 none. It fails until T039 adds the policy.
    /// </remarks>
    [Collection(StanForDEventsCollection.Name)]
    public sealed class ContractNumberPolicyTests
    {
        // T032 - FR-022: with Fail, the object without a contract stops the document, naming its key
        [Fact]
        public void ObjectWithoutContract_WithFail_ItShould_ThrowNamingTheObject()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => StanForDFragment.Deserialize(xml, stanForD => stanForD.ContractNumberMissing = PolicyReaction.Fail));

            // Assert
            Assert.Contains("284", exception.Message, StringComparison.Ordinal);
            Assert.Contains(nameof(ObjectDefinition.ContractNumber), exception.Message, StringComparison.Ordinal);
        }

        // T032 - FR-022, FR-019: with Warn, one event for the object without a contract, naming the machine and the
        // object only; none for the object with one
        [Fact]
        public void ObjectWithoutContract_WithWarn_ItShould_WarnOnceNamingTheMachineAndTheObject()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject);
            using StanForDListener listener = new();

            // Act
            StanForDFragment.Deserialize(xml, stanForD => stanForD.ContractNumberMissing = PolicyReaction.Warn);

            // Assert
            Assert.Equal(["EX-H01", 284], Assert.Single(listener.Named("ContractNumberMissing")).Payload);
        }

        // T032 - FR-022: with Ignore, nothing is said
        [Fact]
        public void ObjectWithoutContract_WithIgnore_ItShould_SayNothing()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject);
            using StanForDListener listener = new();

            // Act
            StanForDFragment.Deserialize(xml, stanForD => stanForD.ContractNumberMissing = PolicyReaction.Ignore);

            // Assert
            Assert.Empty(listener.Named("ContractNumberMissing"));
        }

        // T032 - an object with a contract raises nothing, with the strictest setting
        [Fact]
        public void ObjectWithContract_WithFail_ItShould_Pass()
        {
            // Arrange: only object 283, which has a contract
            string fragment = StanForDFragment.Read(StanForDFragment.MachineAndObject);
            int second = fragment.LastIndexOf("<ObjectDefinition>", StringComparison.Ordinal);
            int end = fragment.IndexOf("</ObjectDefinition>", second, StringComparison.Ordinal) + "</ObjectDefinition>".Length;
            string xml = string.Concat(fragment.AsSpan(0, second), fragment.AsSpan(end));

            // Act
            Exception? thrown = Record.Exception(() => StanForDFragment.Deserialize(xml, stanForD => stanForD.ContractNumberMissing = PolicyReaction.Fail));

            // Assert
            Assert.Null(thrown);
        }
    }
}
