using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// StanForD spec 003, User Story 2 (#199), edge case "a key above <c>int</c>'s range": StanForD types keys as
    /// <c>unsignedLong</c>, the packages hold them as <c>int</c> (R25, #197), so a wider key fails where it is converted
    /// (tasks.md T030)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). It may pass already: the conversion is Forestry.Serialization's,
    /// unchanged by this spec; the shell pins the behaviour the README will describe.
    /// </remarks>
    public sealed class KeyRangeTests
    {
        // T030 - a stem key one above int.MaxValue fails, naming StemKey and Stem, before any policy sees it
        [Fact]
        public void StemKeyAboveIntsRange_ItShould_FailInConversion()
        {
            // Arrange
            string xml = Fragment.WithFirstStemValue(Fragment.Read(Fragment.MinimalHarvesting), nameof(Stem.StemKey), "2147483648");

            // Act
            Exception? thrown = Record.Exception(() => TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting()).ToList());

            // Assert
            Assert.NotNull(thrown);
            string message = thrown.ToString();
            Assert.Contains(nameof(Stem.StemKey), message, StringComparison.Ordinal);
            Assert.Contains(nameof(Stem), message, StringComparison.Ordinal);
        }
    }
}
