using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: a partial load's <c>Id</c> is its machine's, its load's and its own key, the
    /// same in every document that repeats it (tasks.md T018, US1-2, US1-3, FR-002, FR-003, R47)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package
    /// </remarks>
    public sealed class IdentificationTests
    {
        // T018 - US1-2, FR-002: {MachineKey}_{LoadKey}_{PartialLoadKey}; both loads have a partial load 1, so the load
        // key is what tells them apart
        [Fact]
        public void PartialLoad_ItShould_BeIdentifiedByMachineLoadAndPartialLoadKey()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml);

            // Assert
            Assert.Equal(
                [$"{Fragment.MachineKey}_4798_1", $"{Fragment.MachineKey}_4798_2", $"{Fragment.MachineKey}_4799_1"],
                partialLoads.Select(partialLoad => partialLoad.Id));
        }

        // T018 - US1-2, FR-004: the next document gives the repeated partial loads the same Ids, and adds one
        [Fact]
        public void PartialLoadsRepeatedInTheNextDocument_ItShould_HaveTheSameIds()
        {
            // Arrange
            List<string> first = [.. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding)).Select(partialLoad => partialLoad.Id)];

            // Act
            List<string> next = [.. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext)).Select(partialLoad => partialLoad.Id)];

            // Assert
            Assert.Equal([.. first, $"{Fragment.MachineKey}_4800_1"], next);
        }

        // T018 - US1-3, FR-003, R41: some machines write load keys of 18 digits; every digit is kept
        [Fact]
        public void EighteenDigitLoadKey_ItShould_KeepEveryDigit()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Load", "LoadKey", "202601020304050607");

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal(202601020304050607L, partialLoad.LoadKey);
            Assert.Equal($"{Fragment.MachineKey}_202601020304050607_1", partialLoad.Id);
        }

        // T018 - S0: a machine key is used as written, whatever its form
        [Theory]
        [InlineData("3C2B1A09-8D7E-4F6A-9B5C-4D3E2F1A0B9C")]
        [InlineData("123456789012345678")]
        public void MachineKeyOfAnyForm_ItShould_BeUsedAsWritten(string key)
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Machine", "MachineKey", key);

            // Act
            PartialLoad partialLoad = Fragment.PartialLoads(xml)[0];

            // Assert
            Assert.Equal($"{key}_4798_1", partialLoad.Id);
        }

        // T018 - FR-002, R47: another identification replaces StanForD's, and sees the members it may need
        [Fact]
        public void ReplacedIdentification_ItShould_BuildEveryIdFromTheMembers()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml, forwarding => forwarding.MetricIdentification = new FromManyMembers());

            // Assert
            Assert.Equal(
                [
                    "10000001/182/4798/1 at 181 for 104-1 by EX-F01",
                    "10000001/182/4798/2 at 181 for 100-1 by EX-F01",
                    "10000001/182/4799/1 at 181 for 104-1 by EX-F01",
                ],
                partialLoads.Select(partialLoad => partialLoad.Id));
        }

        // T018 - FR-002: StanForD's is the default, and null is refused
        [Fact]
        public void MetricIdentification_ItShould_DefaultToStanForDsAndRefuseNull()
        {
            // Arrange
            ForwardingOptions options = new();

            // Act
            void SetNull() => options.MetricIdentification = null!;

            // Assert
            Assert.Same(MetricIdentification.StanForD, options.MetricIdentification);
            Assert.Throws<ArgumentNullException>(SetNull);
        }

        /// <summary>
        /// An identification of the test's own, from the object's, landing's, delivery's and machine's members
        /// </summary>
        private sealed class FromManyMembers : MetricIdentification
        {
            public override string PartialLoadId(PartialLoad partialLoad) =>
                $"{partialLoad.OperationalContractNumber}/{partialLoad.ObjectKey}/{partialLoad.LoadKey}/{partialLoad.PartialLoadKey} " +
                $"at {partialLoad.LocationKey} for {partialLoad.DeliveryInfo} by {partialLoad.MachineUserID}";

            public override string ObjectEndId(ObjectEnd objectEnd) => StanForD.ObjectEndId(objectEnd);
        }
    }
}
