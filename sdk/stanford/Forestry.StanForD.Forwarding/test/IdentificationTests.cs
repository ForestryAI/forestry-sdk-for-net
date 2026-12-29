using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: StanForD identifies a partial load by its machine's, its load's and its own
    /// key, each a member of its own since spec 005, the same in every document that repeats it (tasks.md T018, US1-2, US1-3, FR-002, FR-003, R47)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package
    /// </remarks>
    public sealed class IdentificationTests
    {
        // T018 - US1-2, FR-002: MachineKey, LoadKey and PartialLoadKey; both loads have a partial load 1, so the load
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
                [($"{Fragment.MachineKey}", 4798L, 1), ($"{Fragment.MachineKey}", 4798L, 2), ($"{Fragment.MachineKey}", 4799L, 1)],
                partialLoads.Select(Keys));
        }

        // T018 - US1-2, FR-004: the next document gives the repeated partial loads the same keys, and adds one
        [Fact]
        public void PartialLoadsRepeatedInTheNextDocument_ItShould_HaveTheSameKeys()
        {
            // Arrange
            List<(string, long, int)> first = [.. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwarding)).Select(Keys)];

            // Act
            List<(string, long, int)> next = [.. Fragment.PartialLoads(Fragment.Read(Fragment.MinimalForwardingNext)).Select(Keys)];

            // Assert
            Assert.Equal([.. first, ($"{Fragment.MachineKey}", 4800L, 1)], next);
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
            Assert.Equal((key, 4798L, 1), Keys(partialLoad));
        }

        private static (string MachineKey, long LoadKey, int PartialLoadKey) Keys(PartialLoad partialLoad) =>
            (partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey);
    }
}
