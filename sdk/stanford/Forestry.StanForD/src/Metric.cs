using Forestry.Serialization;

namespace Forestry.StanForD
{
    /// <summary>
    /// What a StanForD message measures and is written out: a harvested stem or log, later a forwarded load.
    /// Every metric is identified by StanForD's keys (<see cref="Id"/>)
    /// </summary>
    /// <remarks>
    /// <para>
    /// "Telemetry" is a mechanical term: deserialization materialises only telemetries, so the machine and the
    /// common definitions extend <see cref="Telemetry"/> too, because they give dimensions to the metrics, not
    /// because they are written out. They are context-only. What is written out extends <see cref="Metric"/>.
    /// </para>
    /// <para>
    /// A message package builds <see cref="Id"/> with
    /// <see cref="Identification.Create(string, ReadOnlySpan{int})"/>: the machine's key and the keys making the metric unique within the machine (constitution C1).
    /// </para>
    /// </remarks>
    public abstract class Metric : Telemetry
    {
        /// <summary>
        /// StanForD's identification of the metric, e.g. "{MachineKey}_{StemKey}" for a stem. Not a global identifier
        /// beyond what StanForD's keys promise (README, "Identification")
        /// </summary>
        public required string Id { get; set; }
    }
}
