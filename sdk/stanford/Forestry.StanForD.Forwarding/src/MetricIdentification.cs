namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// How a partial load's <c>Id</c> is built: StanForD's (<see cref="StanForD"/>) by default, or an interpretation's,
    /// e.g. one with the contract or the object's key in it (Forestry.StanForD constitution C1; spec 004, R47)
    /// </summary>
    /// <remarks>
    /// Called when the partial load completes, after every other policy, so every member is set. Set one with
    /// <see cref="ForwardingOptions.MetricIdentification"/>
    /// </remarks>
    public abstract class MetricIdentification
    {
        /// <summary>
        /// StanForD's identification: a partial load <c>{MachineKey}_{LoadKey}_{PartialLoadKey}</c>
        /// (<see cref="Identification.Create(string, ReadOnlySpan{long})"/>)
        /// </summary>
        public static MetricIdentification StanForD { get; } = new StanForDMetricIdentification();

        /// <summary>
        /// A partial load's <c>Id</c>
        /// </summary>
        /// <param name="partialLoad">The partial load, every other member set</param>
        public abstract string PartialLoadId(PartialLoad partialLoad);

        private sealed class StanForDMetricIdentification : MetricIdentification
        {
            public override string PartialLoadId(PartialLoad partialLoad) =>
                Identification.Create(partialLoad.MachineKey, partialLoad.LoadKey, partialLoad.PartialLoadKey);
        }
    }
}
