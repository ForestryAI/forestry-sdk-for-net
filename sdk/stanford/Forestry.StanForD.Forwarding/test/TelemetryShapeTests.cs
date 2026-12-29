using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: a partial load is flat, and has exactly the members the data model says, with
    /// StanForD's names (tasks.md T022, constitution C0 and C3, FR-001, FR-012)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T025 declares the metric. User Story 3
    /// added <c>ObjectEnd</c> (T043)
    /// </remarks>
    public sealed partial class TelemetryShapeTests
    {
        /// <summary>
        /// The types the data model uses, by their C# names
        /// </summary>
        private static readonly Dictionary<string, Type> Types = new(StringComparer.Ordinal)
        {
            ["string"] = typeof(string),
            ["int"] = typeof(int),
            ["int?"] = typeof(int?),
            ["long"] = typeof(long),
            ["decimal?"] = typeof(decimal?),
            ["DateTimeOffset"] = typeof(DateTimeOffset),
            ["DateTimeOffset?"] = typeof(DateTimeOffset?),
            ["CoordinateReferenceSystem?"] = typeof(CoordinateReferenceSystem?),
        };

        // T022, T043 - C3, FR-012: the members and their types are the data model's, no more and no fewer
        [Theory]
        [InlineData(typeof(PartialLoad), 46)]
        [InlineData(typeof(ObjectEnd), 11)]
        public void Metric_ItShould_HaveTheDataModelsMembers(Type metric, int count)
        {
            // Arrange
            List<(string Name, Type Type)> expected = InTheDataModel(metric.Name);

            // Act
            List<(string Name, Type Type)> members =
            [
                .. metric.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Select(member => (member.Name, member.PropertyType))
                    .OrderBy(member => member.Name, StringComparer.Ordinal),
            ];

            // Assert
            Assert.Equal(count, expected.Count);
            Assert.Equal(expected, members);
        }

        // StanForD spec 005, T005 - FR-001: what identifies a metric is members of their own, never combined into an Id
        [Theory]
        [InlineData(typeof(PartialLoad))]
        [InlineData(typeof(ObjectEnd))]
        public void Metric_ItShould_HaveNoId(Type metric)
        {
            // Arrange, Act
            string[] members = [.. metric.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(member => member.Name)];

            // Assert
            Assert.DoesNotContain("Id", members);
        }

        // T022, T043 - C0: every member is one value, so a metric is one row
        [Theory]
        [InlineData(typeof(PartialLoad))]
        [InlineData(typeof(ObjectEnd))]
        public void Metric_ItShould_HaveSingleValuesOnly(Type metric)
        {
            // Arrange
            HashSet<Type> single = [typeof(string), typeof(int), typeof(long), typeof(decimal), typeof(DateTimeOffset)];

            // Act
            string[] others =
            [
                .. metric.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Select(member => (member.Name, Type: Nullable.GetUnderlyingType(member.PropertyType) ?? member.PropertyType))
                    .Where(member => !member.Type.IsEnum && !single.Contains(member.Type))
                    .Select(member => member.Name),
            ];

            // Assert
            Assert.Empty(others);
        }

        /// <summary>
        /// The members of one metric in <c>specs/004-forwarding/data-model.md</c>, by name; the test project copies the
        /// file next to the tests. A table row names one or several members of one type
        /// </summary>
        private static List<(string Name, Type Type)> InTheDataModel(string metric)
        {
            string dataModel = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data-model.md"));
            int start = dataModel.IndexOf($"### `{metric}`", StringComparison.Ordinal);
            int end = dataModel.IndexOf("\n##", start + 3, StringComparison.Ordinal);

            return
            [
                .. dataModel[start..end].Split('\n')
                    .Select(line => line.Split('|'))
                    .Where(cells => cells.Length > 4 && cells[3].Contains('`', StringComparison.Ordinal))
                    .SelectMany(cells => Code().Matches(cells[2]).Select(member => (member.Groups[1].Value, Types[Code().Match(cells[3]).Groups[1].Value])))
                    .OrderBy(member => member.Item1, StringComparer.Ordinal),
            ];
        }

        [GeneratedRegex("`([^`]+)`")]
        private static partial Regex Code();
    }
}
