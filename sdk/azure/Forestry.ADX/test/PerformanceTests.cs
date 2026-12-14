using System.Text;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// The client's memory does not grow with the document (ADX spec 001, constitution C3)
    /// </summary>
    [Collection(MemoryCollection.Name)]
    [Trait("Category", "Performance")]
    public class PerformanceTests
    {
        private const int BlockSize = 256 * 1024;

        /// <summary>
        /// T045, US3-4, SC-006: ten times the readings take less than one more block of memory
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheDocumentIsTenTimesLarger_ItShould_NotNeedMoreMemory()
        {
            // Arrange: the first upload also loads what every upload needs
            await MeasureAsync(20_000);

            // Act
            MeasuringBlobStorage small = await MeasureAsync(20_000);
            MeasuringBlobStorage large = await MeasureAsync(200_000);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 8, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(large.PeakBytes - small.PeakBytes < BlockSize, $"{large.PeakBytes - small.PeakBytes} bytes more");
        }

        /// <summary>
        /// ADX spec 003, T054, SC-006: with an identification, ten times the readings take less than one more block of
        /// memory beyond the manifest holding their keys, which grows with them up to <see cref="UploadOptions.MaxManifestSize"/>.
        /// The manifest is measured on its own, and given 2% slack: measured on 2026-12-13, the upload held some 300 KB
        /// more than that measure for 180,000 more keys (36 MB), under 1%, from how its dictionary grew
        /// </summary>
        [Fact]
        public async Task UploadAsync_WithAnIdentification_ItShould_NeedNoMoreMemoryThanItsManifest()
        {
            // Arrange
            await MeasureAsync(20_000, identified: true);
            long manifestGrowth = MeasuringBlobStorage.ManifestBytes(200_000, "0.5:0") - MeasuringBlobStorage.ManifestBytes(20_000, "0.5:0");

            // Act
            MeasuringBlobStorage small = await MeasureAsync(20_000, identified: true);
            MeasuringBlobStorage large = await MeasureAsync(200_000, identified: true);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 8, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(
                large.PeakBytes - small.PeakBytes < BlockSize + manifestGrowth + (manifestGrowth / 50),
                $"{large.PeakBytes - small.PeakBytes} bytes more; the manifest grew by {manifestGrowth}");
        }

        private static async Task<MeasuringBlobStorage> MeasureAsync(int readings, bool identified = false)
        {
            MeasuringBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.CreateIdentification = identified ? () => new TestIdentification() : null;
            options.BlockSize = BlockSize;
            options.TargetSize = 8 * 1024 * 1024;
            using Stream document = new ChunkedStream(CreateDocument(readings));

            await client.UploadAsync(document, options);
            return storage;
        }

        private static IEnumerable<byte[]> CreateDocument(int readings)
        {
            yield return "<Readings>"u8.ToArray();

            for (int i = 1; i <= readings; i++)
            {
                yield return Encoding.UTF8.GetBytes(
                    $"<Reading><Source>M7</Source><Created>{TestDocuments.Created:O}</Created><Sequence>{i}</Sequence><Contract>A</Contract><Day>2026-12-02</Day><Value>0.5</Value></Reading>");
            }

            yield return "</Readings>"u8.ToArray();
        }
    }
}
