using System.Text;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fixtures;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// Serialization spec 006, User Story 5 (#183): a client's collections, as an example (tasks.md T042-T043, C6).
    /// The masked samples are deserialized with <see cref="CollectingObserver"/> returned by a factory in
    /// <c>AsyncObservers</c>; its sealed collections are compared with the telemetries, line by line, through the
    /// round trip's comparison (<see cref="RoundTrip.Result"/>)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C4). Only the repository's masked samples are read; real documents
    /// only through <c>STANFORD_HPR_FOLDER</c>, nothing written into the repository. A document without stems or logs
    /// gets no collection (no empty files), so collections are compared with the telemetry types it gave.
    /// </remarks>
    public sealed class ObservingSamplesTests
    {
        /// <summary>
        /// Deserialize <paramref name="utf8"/> asynchronously with a new <see cref="CollectingObserver"/>, returning it
        /// and the telemetries the consumer received
        /// </summary>
        private static async Task<(CollectingObserver Observer, List<Telemetry> Consumed)> CollectAsync(byte[] utf8)
        {
            CollectingObserver? observer = null;
            SerializeJsonLinesOptions writeOptions = new SerializeJsonLinesOptions().AddHarvesting();
            DeserializeXmlOptions readOptions = new DeserializeXmlOptions().AddHarvesting();
            readOptions.AsyncObservers.Add(() => observer = new CollectingObserver(writeOptions));
            List<Telemetry> consumed = [];

            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(new MemoryStream(utf8), readOptions))
            {
                consumed.Add(telemetry);
            }

            return (observer!, consumed);
        }

        private static RoundTrip.Result Compare(CollectingObserver observer, List<Telemetry> consumed) =>
            new([.. consumed.OfType<Stem>()], observer.Lines<Stem>(), [.. consumed.OfType<Log>()], observer.Lines<Log>());

        private static string[] Names(IEnumerable<Type> types) => [.. types.Select(type => type.Name).Order(StringComparer.Ordinal)];

        // T042 - US5-1, SC-004: each masked sample gives one sealed collection per telemetry type it holds (stems and
        // logs), every line equal to its telemetry
        [Fact]
        public async Task MaskedSamples_ObservedByACollectingObserver_ItShould_SealOneCollectionPerTypeEqualToTheTelemetries()
        {
            // Arrange: one document in memory at a time; the local samples are about 500 MB of XML
            int samples = 0;
            List<string> differences = [];
            int withStemsAndLogs = 0;

            // Act
            foreach ((string name, string xml) in RealDocuments.Read(null, RealDocuments.SamplesFolder))
            {
                samples++;
                (CollectingObserver observer, List<Telemetry> consumed) = await CollectAsync(Encoding.UTF8.GetBytes(xml));
                string[] read = Names(consumed.Select(telemetry => telemetry.GetType()).Distinct());
                string[] sealedTypes = Names(observer.Sealed.Keys);

                if (!read.SequenceEqual(sealedTypes))
                {
                    differences.Add($"{name}: sealed [{string.Join(", ", sealedTypes)}] for telemetries of [{string.Join(", ", read)}]");
                }

                if (observer.Abandoned.Count > 0)
                {
                    differences.Add($"{name}: abandoned {observer.Abandoned.Count}");
                }

                if (observer.Sealed.ContainsKey(typeof(Stem)) && observer.Sealed.ContainsKey(typeof(Log)))
                {
                    withStemsAndLogs++;
                }

                differences.AddRange(Compare(observer, consumed).Differences().Select(difference => $"{name}: {difference}"));
            }

            // Assert
            Assert.True(samples > 0, "There are no masked samples.");
            Assert.Empty(differences);
            Assert.True(withStemsAndLogs > 0, "no masked sample gave both a stems and a logs collection");
        }

        // T043 - US5-2: a sample cut short: its collections are abandoned, none sealed; the consumer gets the exception
        [Fact]
        public async Task MaskedSample_CutShort_ItShould_AbandonItsCollections()
        {
            // Arrange: the sample with the most telemetries, cut in half
            (string name, string xml) = RealDocuments.Read(null, RealDocuments.SamplesFolder)
                .MaxBy(sample => TelemetrySerialization.Deserialize(sample.Xml, new DeserializeXmlOptions().AddHarvesting()).Count());
            byte[] utf8 = Encoding.UTF8.GetBytes(xml);
            byte[] cut = utf8[..(utf8.Length / 2)];
            CollectingObserver? observer = null;
            DeserializeXmlOptions readOptions = new DeserializeXmlOptions().AddHarvesting();
            SerializeJsonLinesOptions writeOptions = new SerializeJsonLinesOptions().AddHarvesting();
            readOptions.AsyncObservers.Add(() => observer = new CollectingObserver(writeOptions));

            // Act
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                await foreach (Telemetry _ in TelemetrySerialization.DeserializeAsync(new MemoryStream(cut), readOptions))
                {
                }
            });

            // Assert
            Assert.NotNull(observer);
            Assert.True(observer.Sealed.Count == 0, $"{name}: a collection was sealed although the document was cut short");
            Assert.NotEmpty(observer.Abandoned);
        }

        // T043 - real documents (or the masked samples without STANFORD_HPR_FOLDER), counts only
        [RealDocumentFact]
        public async Task RealDocuments_ObservedByACollectingObserver_ItShould_SealAsManyLinesAsTelemetries()
        {
            // Arrange: one document in memory at a time; the local samples are about 500 MB of XML
            int documents = 0;
            List<string> mismatches = [];

            // Act
            foreach ((string name, string xml) in RealDocuments.Read())
            {
                documents++;
                (CollectingObserver observer, List<Telemetry> consumed) = await CollectAsync(Encoding.UTF8.GetBytes(xml));

                if (observer.Lines<Stem>().Length != consumed.OfType<Stem>().Count() || observer.Lines<Log>().Length != consumed.OfType<Log>().Count())
                {
                    mismatches.Add(name);
                }
            }

            // Assert
            Assert.True(documents > 0, "There are no documents.");
            Assert.Empty(mismatches);
        }
    }
}
