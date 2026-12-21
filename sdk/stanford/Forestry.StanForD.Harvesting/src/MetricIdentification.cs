namespace Forestry.StanForD.Harvesting {
    /// <summary>
    /// How a stem's and a log's <c>Id</c> are built: StanForD's (<see cref="StanForD"/>) by default, or an
    /// interpretation's, e.g. one combining user ids and keys (Forestry.StanForD constitution 3.0.0, C1)
    /// </summary>
    /// <remarks>
    /// Called when the stem or log completes, after every other policy: its keys and all its dimensions are set, and a
    /// log carries its stem's. StanForD's uses only the members of the identification region, <c>MachineKey</c> and the
    /// keys; another may use any dimension, e.g. the contract and <c>MachineUserID</c>. Set one with
    /// <see cref="HarvestingOptions.MetricIdentification"/> (ADX spec 003, research R15).
    /// </remarks>
    public abstract class MetricIdentification
    {
        /// <summary>
        /// StanForD's identification: a stem <c>{MachineKey}_{StemKey}</c>, a log <c>{MachineKey}_{StemKey}_{LogKey}</c>
        /// (<see cref="Identification.Create(string, ReadOnlySpan{int})"/>)
        /// </summary>
        public static MetricIdentification StanForD { get; } = new StanForDMetricIdentification();

        /// <summary>
        /// A stem's <c>Id</c>
        /// </summary>
        /// <param name="stem">The stem, its identification's dimensions set</param>
        public abstract string StemId(Stem stem);

        /// <summary>
        /// A log's <c>Id</c>
        /// </summary>
        /// <param name="log">The log, its identification's dimensions set</param>
        public abstract string LogId(Log log);

        private sealed class StanForDMetricIdentification : MetricIdentification
        {
            public override string StemId(Stem stem) => Identification.Create(stem.MachineKey, stem.StemKey);

            public override string LogId(Log log) => Identification.Create(log.MachineKey, log.StemKey, log.LogKey);
        }
    }
}
