using System.Reflection;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// Spec 001, User Story 7: the shape of the telemetries that come out (tasks.md T058, T059; constitution C0, C3;
    /// spec FR-016, FR-017)
    /// </summary>
    public sealed class TelemetryShapeTests
    {
        /// <summary>
        /// The telemetries that come out of a Harvesting document
        /// </summary>
        public static TheoryData<Type> Telemetries => new() { typeof(Stem), typeof(Log) };

        /// <summary>
        /// The public members a telemetry type declares
        /// </summary>
        private static IEnumerable<PropertyInfo> Members(Type telemetry) =>
            telemetry.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        /// <summary>
        /// A single value (C0): a primitive, a single-value struct, an enum or text, or a nullable one of them
        /// </summary>
        private static bool IsSingleValue(Type type)
        {
            Type value = Nullable.GetUnderlyingType(type) ?? type;

            return value.IsPrimitive
                || value.IsEnum
                || value == typeof(string)
                || value == typeof(decimal)
                || value == typeof(Guid)
                || value == typeof(DateTime)
                || value == typeof(DateTimeOffset);
        }

        /// <summary>
        /// The spec's data model (<c>specs/001-harvesting-telemetries/data-model.md</c>), copied next to the tests by
        /// the test project, since the build output is outside the package folder
        /// </summary>
        private static string DataModel() =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data-model.md"));

        /// <summary>
        /// T058, quickstart 12, US7-5, C0, FR-016: every member of Stem and Log is a single value
        /// </summary>
        [Theory]
        [MemberData(nameof(Telemetries))]
        public void Telemetry_ItShould_HaveOnlySingleValueMembers(Type telemetry)
        {
            // Arrange, Act
            List<string> others = Members(telemetry)
                .Where(member => !IsSingleValue(member.PropertyType))
                .Select(member => $"{member.Name} ({member.PropertyType.Name})")
                .ToList();

            // Assert
            Assert.Empty(others);
        }

        // StanForD spec 005, T005 - FR-001: what identifies a metric is members of their own, never combined into an Id
        [Theory]
        [InlineData(typeof(Stem))]
        [InlineData(typeof(Log))]
        public void Metric_ItShould_HaveNoId(Type metric)
        {
            // Arrange, Act
            string[] members = [.. metric.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(member => member.Name)];

            // Assert
            Assert.DoesNotContain("Id", members);
        }

        /// <summary>
        /// T059, C3, FR-017: every member of Stem and Log is named in the data model, which traces it to the
        /// query groups
        /// </summary>
        [Theory]
        [MemberData(nameof(Telemetries))]
        public void Telemetry_ItShould_HaveEveryMemberInTheDataModel(Type telemetry)
        {
            // Arrange
            string dataModel = DataModel();

            // Act
            List<string> missing = Members(telemetry)
                .Select(member => member.Name)
                .Where(name => !dataModel.Contains($"`{name}`", StringComparison.Ordinal))
                .ToList();

            // Assert
            Assert.Empty(missing);
        }
    }
}
