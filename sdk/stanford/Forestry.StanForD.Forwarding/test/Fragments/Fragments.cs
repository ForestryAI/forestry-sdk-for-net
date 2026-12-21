using System.Text.RegularExpressions;
using Forestry.Serialization;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Forwarding.Tests.Fragments
{
    /// <summary>
    /// Handwritten Forwarding documents in <c>test/Fragments/</c>, valid by StanForD's V4p1 schema and copied next to
    /// the tests (A4, spec 004, tasks.md T016)
    /// </summary>
    public static class Fragment
    {
        /// <summary>
        /// One landing (181), two deliveries and two trips: load 4798 with partial loads 1 (10.5 of 104-1) and 2 (4.25
        /// of 100-1), load 4799 with partial load 1 (9 of 104-1)
        /// </summary>
        public const string MinimalForwarding = "MinimalForwarding.xml";

        /// <summary>
        /// The same machine's next document: both loads again, and load 4800 with partial load 1 (8.75 of 104-1)
        /// </summary>
        public const string MinimalForwardingNext = "MinimalForwardingNext.xml";

        /// <summary>
        /// One trip, load 4801, to landings 181 and 183 of object 182 and landing 191 of object 192, which has another
        /// contract
        /// </summary>
        public const string TwoContracts = "TwoContracts.xml";

        /// <summary>
        /// Landing 181 with everything filled in, and landing 183 with only what StanForD requires. Load 4798's partial
        /// load 1 is at the first, with a volume, a weight and a number of logs; load 4799's is at the second, with no
        /// amount and no distance
        /// </summary>
        public const string DescribedAndBare = "DescribedAndBare.xml";

        /// <summary>
        /// The machine key in every fragment
        /// </summary>
        public const string MachineKey = "3c2b1a09-8d7e-4f6a-9b5c-4d3e2f1a0b9c";

        /// <summary>
        /// A fragment's text
        /// </summary>
        public static string Read(string name) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fragments", name));

        /// <summary>
        /// The telemetries that come out of a document, read with <c>AddForwarding</c>
        /// </summary>
        public static List<Telemetry> Deserialize(string xml, Action<ForwardingOptions>? configure = null) =>
            [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddForwarding(configure))];

        /// <summary>
        /// The partial loads that come out of a document, read with <c>AddForwarding</c>
        /// </summary>
        public static List<PartialLoad> PartialLoads(string xml, Action<ForwardingOptions>? configure = null) =>
            [.. Deserialize(xml, configure).OfType<PartialLoad>()];

        /// <summary>
        /// The document with another value in the first <paramref name="element"/> inside the first
        /// <paramref name="parent"/>, its attributes kept
        /// </summary>
        public static string WithValue(string xml, string parent, string element, string value)
        {
            Match match = Find(xml, parent, element);
            string replaced = $"<{element}{match.Groups["attributes"].Value}>{value}</{element}>";

            return string.Concat(xml.AsSpan(0, match.Index), replaced, xml.AsSpan(match.Index + match.Length));
        }

        /// <summary>
        /// The document without the first <paramref name="element"/> inside the first <paramref name="parent"/>
        /// </summary>
        public static string Without(string xml, string parent, string element)
        {
            Match match = Find(xml, parent, element);

            return string.Concat(xml.AsSpan(0, match.Index), xml.AsSpan(match.Index + match.Length));
        }

        /// <summary>
        /// The first <paramref name="element"/> after the first <paramref name="parent"/> starts
        /// </summary>
        /// <exception cref="ArgumentException">There is none, so the test would change nothing</exception>
        private static Match Find(string xml, string parent, string element)
        {
            Match start = Regex.Match(xml, $@"<{parent}[\s>]");
            Match match = new Regex($@"<{element}(?<attributes>(\s[^>]*)?)>.*?</{element}>", RegexOptions.Singleline).Match(xml, start.Index);

            return start.Success && match.Success
                ? match
                : throw new ArgumentException($"The fragment has no {element} in a {parent}.", nameof(element));
        }
    }
}
