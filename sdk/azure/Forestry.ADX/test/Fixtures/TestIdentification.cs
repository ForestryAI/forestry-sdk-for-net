using System.Globalization;
using Forestry.Serialization;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// The tests' own identification, as Forestry AI's is for stems and logs (ADX spec 003, research R11, R12): a
    /// <see cref="TestReading"/> is identified in the scope of its source and contract by its sequence, its
    /// <see cref="TestPart"/>s follow it; the fingerprint is the reading's value and its first part's, which the first
    /// part also gives
    /// </summary>
    public sealed class TestIdentification : TelemetryIdentification
    {
        /// <summary>
        /// Whether telemetries get a fingerprint; without one, as StanForD's and papiNet's, a repeated key is a copy
        /// </summary>
        public bool WithFingerprint { get; init; } = true;

        /// <summary>
        /// How many telemetries it was asked about
        /// </summary>
        public int Calls { get; private set; }

        public override string Name => "test";

        public override TelemetryIdentity? Identify(Telemetry telemetry)
        {
            Calls++;

            return telemetry switch
            {
                TestReading reading => TelemetryIdentity.Identified(
                    [reading.Source, reading.Contract], Key(reading.Sequence), Fingerprint(reading.Value, reading.FirstPartValue)),
                TestPart part => TelemetryIdentity.Follows(
                    [part.Source, part.Contract], Key(part.Sequence), Fingerprint(part.ReadingValue, part.Value)),
                _ => null
            };
        }

        private static string Key(long sequence) => sequence.ToString(CultureInfo.InvariantCulture);

        private string? Fingerprint(decimal readingValue, decimal firstPartValue) =>
            WithFingerprint ? string.Create(CultureInfo.InvariantCulture, $"{readingValue}:{firstPartValue}") : null;
    }
}
