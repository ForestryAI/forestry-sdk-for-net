using Forestry.StanForD.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 3 (#200): the machine carries its key and owner id, as written, for a message
    /// package to copy onto its metrics (tasks.md T049, US3-3, FR-001)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6), reading <c>Fragments/MachineAndObject.xml</c> with
    /// <c>AddStanForD</c> alone. Here rather than in Harvesting's tests, since the machine never comes out and only
    /// this project's fixture keeps it. It fails until T052 reads the owner id.
    /// </remarks>
    public sealed class MachineTests
    {
        // T049 - US3-3: the key and the owner id, as written
        [Fact]
        public void Machine_ItShould_CarryItsKeyAndOwnerId()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject);

            // Act
            Machine machine = Assert.Single(StanForDFragment.Deserialize(xml));

            // Assert
            Assert.Equal(StanForDFragment.MachineKey, machine.MachineKey);
            Assert.Equal("EX-OWNER", machine.MachineOwnerID);
        }

        // T049 - US3-3: without an owner id the member is empty, and nothing fails
        [Fact]
        public void MachineWithoutOwnerId_ItShould_LeaveItEmpty()
        {
            // Arrange
            string xml = StanForDFragment.Read(StanForDFragment.MachineAndObject)
                .Replace("    <MachineOwnerID agency=\"Other\">EX-OWNER</MachineOwnerID>\n", string.Empty, StringComparison.Ordinal);

            // Act
            Machine machine = Assert.Single(StanForDFragment.Deserialize(xml));

            // Assert
            Assert.DoesNotContain("MachineOwnerID", xml, StringComparison.Ordinal);
            Assert.Equal(string.Empty, machine.MachineOwnerID);
        }
    }
}
