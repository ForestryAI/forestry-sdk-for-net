using System.Text;
using System.Text.RegularExpressions;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// Uploading Harvesting documents takes no more memory for larger ones (ADX spec 001, constitution C3), beyond the
    /// manifest of their stem keys when an identification is used (ADX spec 003, SC-006)
    /// </summary>
    [Collection(MemoryCollection.Name)]
    [Trait("Category", "Performance")]
    public class PerformanceTests
    {
        private const int BlockSize = 256 * 1024;

        /// <summary>
        /// T045, US3-4, SC-006: ten times the stems and logs take less than one more block of memory, without an
        /// identification
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WhenTheDocumentIsTenTimesLarger_ItShould_NotNeedMoreMemory()
        {
            // Arrange: the first upload also loads what every upload needs
            await MeasureAsync(10, identified: false);

            // Act
            MeasuringBlobStorage small = await MeasureAsync(10, identified: false);
            MeasuringBlobStorage large = await MeasureAsync(100, identified: false);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 5, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(large.PeakBytes - small.PeakBytes < BlockSize, $"{large.PeakBytes - small.PeakBytes} bytes more");
        }

        /// <summary>
        /// ADX spec 003, T054, SC-006: with the preset's <c>forestry-ai</c>, ten times the stems and logs take less than
        /// one more block of memory beyond the manifest of their stem keys, given 2% slack as Forestry.ADX's test
        /// </summary>
        [Fact]
        public async Task UploadHarvestingAsync_WithAnIdentification_ItShould_NeedNoMoreMemoryThanItsManifest()
        {
            // Arrange
            await MeasureAsync(10, identified: true);
            long manifestGrowth = MeasuringBlobStorage.ManifestBytes(StemsPerRepeat * 100, "15:322:430")
                - MeasuringBlobStorage.ManifestBytes(StemsPerRepeat * 10, "15:322:430");

            // Act
            MeasuringBlobStorage small = await MeasureAsync(10, identified: true);
            MeasuringBlobStorage large = await MeasureAsync(100, identified: true);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 5, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(
                large.PeakBytes - small.PeakBytes < BlockSize + manifestGrowth + (manifestGrowth / 50),
                $"{large.PeakBytes - small.PeakBytes} bytes more; the manifest grew by {manifestGrowth}");
        }

        /// <summary>
        /// ADX spec 005, T010, SC-002: with Forwarding's preset, ten times the loads take less than one more block of
        /// memory beyond the manifest of their keys, given 2% slack as above. Measured on 2026-12-21: some 265 KB beyond
        /// it, of the 360 KB allowed, partly since the measured manifest's keys lack the partial load key
        /// </summary>
        [Fact]
        public async Task UploadForwardingAsync_WhenTheDocumentIsTenTimesLarger_ItShould_NeedNoMoreMemoryThanItsManifest()
        {
            // Arrange
            const string Fingerprint = "605952:1:1:2026-01-28T09:01:30.0000000Z";
            await MeasureForwardingAsync(2_000);
            long manifestGrowth = MeasuringBlobStorage.ManifestBytes(20_000, Fingerprint) - MeasuringBlobStorage.ManifestBytes(2_000, Fingerprint);

            // Act
            MeasuringBlobStorage small = await MeasureForwardingAsync(2_000);
            MeasuringBlobStorage large = await MeasureForwardingAsync(20_000);

            // Assert
            Assert.True(large.Blocks > small.Blocks * 5, $"{small.Blocks} and {large.Blocks} blocks");
            Assert.True(
                large.PeakBytes - small.PeakBytes < BlockSize + manifestGrowth + (manifestGrowth / 50),
                $"{large.PeakBytes - small.PeakBytes} bytes more; the manifest grew by {manifestGrowth}");
        }

        private static async Task<MeasuringBlobStorage> MeasureForwardingAsync(int loads)
        {
            MeasuringBlobStorage storage = new();
            AzureDataExplorerClientOptions options = storage.CreateOptions().AddForwarding(forwarding => forwarding.BlockSize = BlockSize);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
            using Stream document = new ChunkedStream(CreateForwardingDocument(loads));

            await client.UploadForwardingAsync(document);
            return storage;
        }

        /// <summary>
        /// A masked sample with its one load repeated, each repeat under a load key of its own, so none is a copy
        /// </summary>
        private static IEnumerable<byte[]> CreateForwardingDocument(int loads)
        {
            const string LastLoad = "</Load>";
            const string LoadKey = "<LoadKey>253<";
            string xml = File.ReadAllText(MaskedSamples.Forwarding.Single(path => path.EndsWith("2026-01-28-1001.fpr.xml", StringComparison.Ordinal)));
            int start = xml.IndexOf("<Load>", StringComparison.Ordinal);
            int end = xml.LastIndexOf(LastLoad, StringComparison.Ordinal) + LastLoad.Length;
            string load = xml[start..end];
            Assert.Contains(LoadKey, load, StringComparison.Ordinal);

            yield return Encoding.UTF8.GetBytes(xml[..start]);

            for (int i = 1; i <= loads; i++)
            {
                yield return Encoding.UTF8.GetBytes(load.Replace(LoadKey, $"<LoadKey>{i}<", StringComparison.Ordinal));
            }

            yield return Encoding.UTF8.GetBytes(xml[end..]);
        }

        /// <summary>
        /// The sample's stems
        /// </summary>
        private const int StemsPerRepeat = 108;

        private static async Task<MeasuringBlobStorage> MeasureAsync(int repeats, bool identified)
        {
            MeasuringBlobStorage storage = new();
            AzureDataExplorerClientOptions options = storage.CreateOptions().AddHarvesting(harvesting =>
            {
                harvesting.BlockSize = BlockSize;

                if (!identified)
                {
                    harvesting.CreateIdentification = null;
                }
            });
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), options);
            using Stream document = new ChunkedStream(CreateDocument(repeats));

            await client.UploadHarvestingAsync(document);
            return storage;
        }

        /// <summary>
        /// A masked sample with its stems, and their logs, repeated, each repeat under stem keys of its own, so none is
        /// a copy
        /// </summary>
        private static IEnumerable<byte[]> CreateDocument(int repeats)
        {
            const string LastStem = "</Stem>";
            string xml = File.ReadAllText(MaskedSamples.Harvesting.Single(path => path.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal)));
            int start = xml.IndexOf("<Stem>", StringComparison.Ordinal);
            int end = xml.LastIndexOf(LastStem, StringComparison.Ordinal) + LastStem.Length;
            string stems = xml[start..end];

            yield return Encoding.UTF8.GetBytes(xml[..start]);

            for (int i = 0; i < repeats; i++)
            {
                yield return Encoding.UTF8.GetBytes(Regex.Replace(
                    stems, "<StemKey>(\\d+)</StemKey>", key => $"<StemKey>{(i * 1_000_000) + int.Parse(key.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)}</StemKey>"));
            }

            yield return Encoding.UTF8.GetBytes(xml[end..]);
        }
    }
}
