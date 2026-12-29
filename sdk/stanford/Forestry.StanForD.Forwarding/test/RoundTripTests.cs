using System.Reflection;
using System.Text;
using System.Text.Json;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: written as JSON Lines, a partial load is one flat line, and missing is still told
    /// from 0 (tasks.md T034, FR-015)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it passes once T036-T038 are built
    /// </remarks>
    public sealed class RoundTripTests
    {
        /// <summary>
        /// Each partial load of a document with its JSON line
        /// </summary>
        private static List<(PartialLoad PartialLoad, JsonElement Line)> Write(string fragment)
        {
            List<PartialLoad> partialLoads = Fragment.PartialLoads(Fragment.Read(fragment));
            SerializeJsonLinesOptions options = new SerializeJsonLinesOptions().AddForwarding();
            using MemoryStream output = new();

            foreach (PartialLoad partialLoad in partialLoads)
            {
                TelemetrySerialization.Serialize(partialLoad, output, options);
            }

            string[] lines = Encoding.UTF8.GetString(output.ToArray()).TrimEnd('\n').Split('\n');
            Assert.Equal(partialLoads.Count, lines.Length);

            return [.. partialLoads.Zip(lines, (partialLoad, line) => (partialLoad, JsonDocument.Parse(line).RootElement))];
        }

        // T034 - FR-015: every member is on the line, with its value
        [Fact]
        public void PartialLoads_ItShould_BeWrittenWithEveryValue()
        {
            // Arrange
            PropertyInfo[] members = typeof(PartialLoad).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            // Act
            List<(PartialLoad PartialLoad, JsonElement Line)> written = Write(Fragment.DescribedAndBare);
            string[] different =
            [
                .. written.SelectMany(pair => members
                    .Where(member => !Same(member.GetValue(pair.PartialLoad), pair.Line.GetProperty(member.Name)))
                    .Select(member => $"{pair.PartialLoad.LoadKey}/{pair.PartialLoad.PartialLoadKey}: {member.Name} {member.GetValue(pair.PartialLoad)} != {pair.Line.GetProperty(member.Name).GetRawText()}")),
            ];

            // Assert
            Assert.Equal(3, written.Count);
            Assert.All(written, pair => Assert.Equal(members.Length, pair.Line.EnumerateObject().Count()));
            Assert.Empty(different);
        }

        // T034 - FR-015: a missing number is null in the file, where a query's sum skips it; a missing text is empty
        [Fact]
        public void MissingValues_ItShould_BeWrittenAsNullAndEmpty()
        {
            // Arrange
            string[] numbers =
            [
                "VolumeUnderBark", "VolumeOverBark", "GreenMassUnloading", "EstimatedNumberOfLogs", "DistanceFromLastUnloading",
                "LocationLatitude", "LocationLongitude", "CoordinateReferenceSystem",
            ];

            // Act
            List<(PartialLoad PartialLoad, JsonElement Line)> written = Write(Fragment.DescribedAndBare);
            JsonElement described = written[0].Line;
            JsonElement bare = written[2].Line;

            // Assert
            Assert.All(numbers, number => Assert.Equal(JsonValueKind.Null, bare.GetProperty(number).ValueKind));
            Assert.Equal(string.Empty, bare.GetProperty("RoadCondition").GetString());
            Assert.Equal(58.5m, described.GetProperty("LocationLatitude").GetDecimal());
            Assert.Equal("WGS84", described.GetProperty("CoordinateReferenceSystem").GetString());
        }

        private static bool Same(object? value, JsonElement json) => value switch
        {
            null => json.ValueKind == JsonValueKind.Null,
            string text => json.GetString() == text,
            int number => json.GetInt32() == number,
            long number => json.GetInt64() == number,
            decimal number => json.GetDecimal() == number,
            DateTimeOffset time => json.GetDateTimeOffset().EqualsExact(time),
            _ => json.GetString() == value.ToString(),
        };
    }
}
