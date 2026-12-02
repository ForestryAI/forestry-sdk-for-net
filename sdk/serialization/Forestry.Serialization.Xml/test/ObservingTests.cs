using System.Text;
using Forestry.Serialization.Observing;
using Forestry.Serialization.Xml.Tests.Fixtures;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006: observing a deserialization through the real XML enumerators (tasks.md T007-T038, by story in
    /// <c>ObservingTests.US*.cs</c>). Here rather than in the core's tests because it reads documents (C3)
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4); they compile against the surface declared in T002-T004, whose
    /// bodies throw until the stories' implementation. For the review gates, the assumed behaviour (research
    /// R68-R71): every factory in <c>DeserializeOptions.Observers</c>/<c>AsyncObservers</c> is called once per
    /// deserialization, when enumeration starts; its observer hears each telemetry before the consumer gets it, then
    /// completion (before <c>MoveNext</c> returns false) or one error; reading waits for each call.
    /// </remarks>
    public sealed partial class ObservingTests
    {
        /// <summary>
        /// Two orders with their lines: an order completes after its lines, so the read order is line 1, line 2,
        /// order 1, line 3, order 2
        /// </summary>
        private const string Document = """
            <Root>
              <Order>
                <OrderNumber>1</OrderNumber>
                <Line>
                  <LineNumber>1</LineNumber>
                </Line>
                <Line>
                  <LineNumber>2</LineNumber>
                </Line>
              </Order>
              <Order>
                <OrderNumber>2</OrderNumber>
                <Line>
                  <LineNumber>3</LineNumber>
                </Line>
              </Order>
            </Root>
            """;

        /// <summary>
        /// The document's telemetries in read order, as the log names them
        /// </summary>
        private static readonly string[] ReadOrder = ["Line 1", "Line 2", "Order 1", "Line 3", "Order 2"];

        private static DeserializeXmlOptions Options()
        {
            DeserializeXmlOptions options = new();
            options.Telemetries.Add<Order>();
            options.Telemetries.Add<Line>();
            return options;
        }

        private static MemoryStream Utf8(string xml) => new(Encoding.UTF8.GetBytes(xml));

        /// <summary>
        /// Enumerate <paramref name="xml"/> asynchronously to its end, logging each telemetry the consumer receives
        /// </summary>
        private static async Task<List<Telemetry>> ConsumeAsync(string xml, DeserializeOptions options, ObservingLog log, CancellationToken cancellationToken = default)
        {
            List<Telemetry> consumed = [];

            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(Utf8(xml), options, cancellationToken))
            {
                log.Consumed(telemetry);
                consumed.Add(telemetry);
            }

            return consumed;
        }

        /// <summary>
        /// Enumerate <paramref name="xml"/> synchronously to its end, logging each telemetry the consumer receives
        /// </summary>
        private static List<Telemetry> Consume(string xml, DeserializeOptions options, ObservingLog log)
        {
            List<Telemetry> consumed = [];

            foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(xml, options))
            {
                log.Consumed(telemetry);
                consumed.Add(telemetry);
            }

            return consumed;
        }

        /// <summary>
        /// A factory counting its calls, returning what <c>create</c> gives
        /// </summary>
        private sealed class CountingFactory<TObserver>(Func<TObserver?> create) where TObserver : class
        {
            public int Calls { get; private set; }

            public TObserver? Create()
            {
                Calls++;
                return create();
            }
        }
    }
}
