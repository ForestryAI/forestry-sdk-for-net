namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// How a partial load's and an object end's <c>Id</c> is built: StanForD's (<see cref="StanForD"/>) by default, or an interpretation's,
    /// e.g. one with the contract or the object's key in it (Forestry.StanForD constitution C1; spec 004, R47)
    /// </summary>
    /// <remarks>
    /// Called when the metric completes, after every other policy, so every member is set. Set one with
    /// <see cref="ForwardingOptions.MetricIdentification"/>
    /// </remarks>
    public abstract class MetricIdentification
    {
        /// <summary>
        /// StanForD's identification: a partial load <c>{MachineKey}_{LoadKey}_{PartialLoadKey}</c>, an object end
        /// <c>{MachineKey}_{ObjectKey}</c>
        /// (<see cref="Identification.Create(string, ReadOnlySpan{long})"/>)
        /// </summary>
        public static MetricIdentification StanForD { get; } = new StanForDMetricIdentification();

        /// <summary>
        /// A partial load's <c>Id</c>
        /// </summary>
        /// <param name="partialLoad">The partial load, every other member set</param>
        public abstract string PartialLoadId(PartialLoad partialLoad);

        /// <summary>
        /// An object end's <c>Id</c>. StanForD's can repeat across contracts, see <see cref="ObjectEnd"/>
        /// </summary>
        /// <param name="objectEnd">The object end, every other member set</param>
        public abstract string ObjectEndId(ObjectEnd objectEnd);

        private sealed class StanForDMetricIdentification : MetricIdentification
        {
            public override string PartialLoadId(PartialLoad partialLoad) =>
                Identification.Create(partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey);

            public override string ObjectEndId(ObjectEnd objectEnd) =>
                Identification.Create(objectEnd.MachineKey, objectEnd.ObjectKey);
        }
    }
}
