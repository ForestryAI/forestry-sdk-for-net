using System.Text;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// Uploading Harvesting documents takes no more memory for larger ones (ADX spec 001, constitution C3)
    /// </summary>
    [Collection(MemoryCollection.Name)]
    [Trait("Category", "Performance")]
    public class PerformanceTests
    {
        private const int BlockSize = 256 * 1024;

        /// <summary>
        /// T045, US3-4, SC-006: ten times the stems and logs take less than one more block of memory
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WhenTheDocumentIsTenTimesLarger_ItShould_NotNeedMoreMemory()
        {
            // Arrange: the first upload also loads what every upload needs
            await MeasureAsync(10);

            // Act
            MeasuringBlobStorage small = await MeasureAsync(10);
            MeasuringBlobStorage large = await MeasureAsync(100);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 5, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(large.PeakBytes - small.PeakBytes < BlockSize, $"{large.PeakBytes - small.PeakBytes} bytes more");
        }

        private static async Task<MeasuringBlobStorage> MeasureAsync(int repeats)
        {
            MeasuringBlobStorage storage = new();
            AzureDataExplorerClientOptions options = storage.CreateOptions().AddHarvesting(harvesting => harvesting.BlockSize = BlockSize);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
            using Stream document = new ChunkedStream(CreateDocument(repeats));

            await client.UploadHarvestingAsync(document);
            return storage;
        }

        /// <summary>
        /// A masked sample with its stems, and their logs, repeated
        /// </summary>
        private static IEnumerable<byte[]> CreateDocument(int repeats)
        {
            const string LastStem = "</Stem>";
            string xml = File.ReadAllText(MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal)));
            int start = xml.IndexOf("<Stem>", StringComparison.Ordinal);
            int end = xml.LastIndexOf(LastStem, StringComparison.Ordinal) + LastStem.Length;
            byte[] stems = Encoding.UTF8.GetBytes(xml[start..end]);

            yield return Encoding.UTF8.GetBytes(xml[..start]);

            for (int i = 0; i < repeats; i++)
            {
                yield return stems;
            }

            yield return Encoding.UTF8.GetBytes(xml[end..]);
        }
    }
}
