using Forestry.Serialization;

namespace Forestry.StanForD
{
    /// <summary>
    /// What a StanForD message measures and is written out: a harvested stem or log, later a forwarded load.
    /// The members that identify it are on the metric itself, each a member of its own
    /// </summary>
    /// <remarks>
    /// <para>
    /// "Telemetry" is a mechanical term: deserialization materialises only telemetries, so the machine and the
    /// common definitions extend <see cref="Telemetry"/> too, because they give dimensions to the metrics, not
    /// because they are written out. They are context-only. What is written out extends <see cref="Metric"/>.
    /// </para>
    /// <para>
    /// Which of those members say that two metrics are the same one is an interpretation, StanForD's or somebody else's
    /// (README, "Identification"). It is chosen where metrics are written, never here (constitution C1).
    /// </para>
    /// </remarks>
    public abstract class Metric : Telemetry
    {
    }
}
