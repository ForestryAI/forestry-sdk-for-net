using System.Globalization;
using System.IO.Pipelines;
using System.Text;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// XML documents of <see cref="TestReading"/>s, each with its <see cref="TestPart"/>s inside it, and the options to
    /// read and upload them
    /// </summary>
    public static class TestDocuments
    {
        public static readonly DateTimeOffset Created = new(2026, 12, 2, 10, 15, 0, TimeSpan.Zero);

        public static readonly DateOnly Day = new(2026, 12, 2);

        /// <summary>
        /// The blob of a document's readings with the defaults of <see cref="Create"/>
        /// </summary>
        public const string BlobName = "reading/day=2026-12-02/contract=A/M7-20261202T101500Z-1.jsonl.gz";

        /// <summary>
        /// A document of readings numbered from 1, going round the contracts and days given
        /// </summary>
        /// <param name="readings">How many readings</param>
        /// <param name="contracts">Contract A when not given</param>
        /// <param name="days"><see cref="Day"/> when not given</param>
        /// <param name="created"><see cref="Created"/> when not given</param>
        /// <param name="unreadable">The number of a reading whose value cannot be read, if any</param>
        /// <param name="notes">How many <see cref="TestNote"/>s follow the readings</param>
        /// <param name="parts">How many <see cref="TestPart"/>s each reading holds, valued 1, 2, …</param>
        /// <param name="firstSequence">The first reading's sequence, e.g. to repeat the readings of another document</param>
        /// <param name="value">Every reading's value, e.g. to reuse sequences for other readings</param>
        /// <param name="orphanParts">How many parts follow the readings outside any reading, of a reading that never
        /// comes (the sequence after the last): a document cut inside a reading, still well-formed</param>
        public static byte[] Create(
            int readings,
            string[]? contracts = null,
            DateOnly[]? days = null,
            DateTimeOffset? created = null,
            int? unreadable = null,
            int notes = 0,
            int parts = 0,
            long firstSequence = 1,
            decimal value = 0.5m,
            int orphanParts = 0)
        {
            contracts ??= ["A"];
            days ??= [Day];
            StringBuilder xml = new("<Readings>");

            for (int i = 0; i < readings; i++)
            {
                long sequence = firstSequence + i;
                string contract = contracts[i % contracts.Length];
                xml.Append(CultureInfo.InvariantCulture, $"""
                    <Reading>
                      <Source>M7</Source>
                      <Created>{created ?? Created:O}</Created>
                      <Sequence>{sequence}</Sequence>
                      <Contract>{contract}</Contract>
                      <Day>{days[i % days.Length]:O}</Day>
                      <Value>{(i + 1 == unreadable ? "unreadable" : value.ToString(CultureInfo.InvariantCulture))}</Value>
                      <FirstPartValue>{(parts > 0 ? 1 : 0)}</FirstPartValue>
                    """);
                AppendParts(xml, parts, contract, sequence, value, created ?? Created);
                xml.Append("</Reading>");
            }

            AppendParts(xml, orphanParts, contracts[readings % contracts.Length], firstSequence + readings, value, created ?? Created);

            for (int i = 0; i < notes; i++)
            {
                xml.Append("<Note><Text>A note</Text></Note>");
            }

            return Encoding.UTF8.GetBytes(xml.Append("</Readings>").ToString());
        }

        private static void AppendParts(StringBuilder xml, int parts, string contract, long sequence, decimal readingValue, DateTimeOffset created)
        {
            for (int index = 1; index <= parts; index++)
            {
                xml.Append(CultureInfo.InvariantCulture, $"""
                    <Part>
                      <Source>M7</Source>
                      <Contract>{contract}</Contract>
                      <Sequence>{sequence}</Sequence>
                      <Index>{index}</Index>
                      <Value>{index}</Value>
                      <ReadingValue>{readingValue}</ReadingValue>
                      <Created>{created:O}</Created>
                    </Part>
                    """);
            }
        }

        public static Stream AsStream(byte[] document) => new MemoryStream(document, writable: false);

        public static PipeReader AsPipeReader(byte[] document) => PipeReader.Create(AsStream(document));

        public static DeserializeXmlOptions CreateDeserializeOptions()
        {
            DeserializeXmlOptions options = new();
            options.Telemetries.Add<TestReading>();
            options.Telemetries.Add<TestPart>();
            return options;
        }

        /// <summary>
        /// Upload options for <see cref="TestReading"/> documents, with a new <see cref="TestBlobDefinition"/> per upload
        /// </summary>
        public static UploadOptions CreateUploadOptions(Func<DeserializeOptions>? createDeserializeOptions = null)
        {
            SerializeJsonLinesOptions serialize = new();
            serialize.Telemetries.Add<TestReading>();
            serialize.Telemetries.Add<TestPart>();
            return new UploadOptions(createDeserializeOptions ?? CreateDeserializeOptions, serialize)
            {
                CreateBlobDefinition = () => new TestBlobDefinition()
            };
        }
    }
}
