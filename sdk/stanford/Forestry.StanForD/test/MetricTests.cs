using System.Reflection;
using System.Runtime.CompilerServices;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, the tools (#199): what is written out extends <see cref="Metric"/>, a telemetry with a
    /// required <c>Id</c> (tasks.md T020, FR-016, R26)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). <see cref="Metric"/> is declared already so the shell compiles;
    /// T024 gives it its documentation.
    /// </remarks>
    public sealed class MetricTests
    {
        /// <summary>
        /// A metric of the test's own, standing in for a message package's stem or log
        /// </summary>
        public sealed class Measured : Metric
        {
            /// <summary>
            /// A value of the fragment
            /// </summary>
            public int Value { get; set; }
        }

        // T020 - FR-016: public, abstract and a telemetry
        [Fact]
        public void Metric_ItShould_BeAPublicAbstractTelemetry()
        {
            // Arrange
            Type metric = typeof(Metric);

            // Act, Assert
            Assert.True(metric.IsPublic);
            Assert.True(metric.IsAbstract);
            Assert.True(metric.IsSubclassOf(typeof(Telemetry)));
        }

        // T020 - FR-016: Id is a string every metric must have
        [Fact]
        public void Id_ItShould_BeARequiredString()
        {
            // Arrange
            PropertyInfo? id = typeof(Metric).GetProperty(nameof(Metric.Id));

            // Act
            bool required = id?.GetCustomAttribute<RequiredMemberAttribute>() is not null;

            // Assert
            Assert.NotNull(id);
            Assert.Equal(typeof(string), id.PropertyType);
            Assert.True(required);
        }

        // StanForD spec 005, T005 - FR-001, FR-005: a metric only says that it is written; what identifies it is on the
        // message package's own metrics
        [Fact]
        public void Metric_ItShould_HaveNoMembersOfItsOwn()
        {
            // Arrange
            const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

            // Act
            string[] members = [.. typeof(Metric).GetProperties(Own).Select(member => member.Name)];

            // Assert
            Assert.Empty(members);
        }

        // T020 - R26: Forestry.Serialization constructs a metric from a document, C#'s required notwithstanding
        [Fact]
        public void Deserialize_AMetric_ItShould_ConstructIt()
        {
            // Arrange
            DeserializeXmlOptions options = new();
            options.Telemetries.Add<Measured>();
            const string xml = "<Document><Measured><Value>7</Value></Measured></Document>";

            // Act
            Telemetry[] telemetries = [.. TelemetrySerialization.Deserialize(xml, options)];

            // Assert
            Measured measured = Assert.Single(telemetries).AsType<Measured>();
            Assert.Equal(7, measured.Value);
        }
    }
}
