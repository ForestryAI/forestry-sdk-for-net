using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 2: a document with more loads takes no more memory, since a load is let go after its
    /// last partial load (tasks.md T041, SC-007, R45, quickstart row 10)
    /// </summary>
    /// <remarks>
    /// The live heap is measured between the first partial load and the last. It is the whole process's, so the project's
    /// default run settings leave this test out, and <c>dotnet test -s Performance.runsettings</c> runs it alone.
    /// </remarks>
    [Trait("Category", "Performance")]
    public sealed class PerformanceTests
    {
        /// <summary>
        /// Live heap growth allowed, in bytes: 100,000 kept loads would hold over ten times as much
        /// </summary>
        private const long AllowedGrowth = 1024 * 1024;

        // T041 - SC-007: 1,000 loads, and 100 times as many, each with two partial loads that are read and let go
        [Fact]
        public void PartialLoads_WhenThereAre100TimesMoreLoads_ItShould_HoldNoMoreMemory()
        {
            // Arrange
            byte[] small = CreateDocument(1_000);
            byte[] large = CreateDocument(100_000);

            // Act
            long smallGrowth = GrowthWhileReading(small, 2_000);
            long largeGrowth = GrowthWhileReading(large, 200_000);

            // Assert
            Assert.InRange(smallGrowth, long.MinValue, AllowedGrowth);
            Assert.InRange(largeGrowth, long.MinValue, AllowedGrowth);
            Assert.InRange(largeGrowth - smallGrowth, long.MinValue, AllowedGrowth);
        }

        /// <summary>
        /// Reads every partial load without keeping any, and returns how much the live heap grew from the first to the last
        /// </summary>
        private static long GrowthWhileReading(byte[] document, int count)
        {
            using IEnumerator<Telemetry> telemetries = TelemetrySerialization
                .Deserialize(document, new DeserializeXmlOptions().AddForwarding())
                .GetEnumerator();

            Assert.True(telemetries.MoveNext());
            long first = GC.GetTotalMemory(forceFullCollection: true);
            int read = 1;

            while (read < count && telemetries.MoveNext())
            {
                read++;
            }

            long last = GC.GetTotalMemory(forceFullCollection: true);

            Assert.Equal(count, read);
            Assert.False(telemetries.MoveNext());

            return last - first;
        }

        /// <summary>
        /// The minimal document with its first load repeated, each under a key of its own
        /// </summary>
        private static byte[] CreateDocument(int loads)
        {
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            Match load = Regex.Match(xml, "<Load>.*?</Load>", RegexOptions.Singleline);
            int end = xml.LastIndexOf("</Load>", StringComparison.Ordinal) + "</Load>".Length;
            StringBuilder document = new(xml[..load.Index]);

            for (int i = 1; i <= loads; i++)
            {
                document.Append(load.Value.Replace("<LoadKey>4798<", string.Create(CultureInfo.InvariantCulture, $"<LoadKey>{i}<"), StringComparison.Ordinal));
            }

            return Encoding.UTF8.GetBytes(document.Append(xml, end, xml.Length - end).ToString());
        }
    }
}
