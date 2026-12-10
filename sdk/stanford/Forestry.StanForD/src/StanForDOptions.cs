namespace Forestry.StanForD
{
    /// <summary>
    /// Choices for what StanForD's production messages share: the machine and the common definitions
    /// </summary>
    /// <remarks>
    /// A message package (e.g. Forestry.StanForD.Harvesting) passes its own choices on through
    /// <see cref="StanForDOptionsExtensions.AddStanForD"/>.
    /// </remarks>
    public sealed class StanForDOptions
    {
        /// <summary>
        /// What happens when a machine's <c>MachineKey</c> does not parse as a GUID, which StanForD asks for while
        /// machines of some control systems write other forms. <see cref="PolicyReaction.Fail"/> by default; the key
        /// is used as written whatever the setting
        /// </summary>
        public PolicyReaction MachineKeyNotGuid { get; set; } = PolicyReaction.Fail;

        /// <summary>
        /// What happens when an object has no contract number, which StanForD allows and the Swedish market requires.
        /// <see cref="PolicyReaction.Warn"/> by default, once per object and document; the metrics' contract number
        /// is then empty
        /// </summary>
        public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;
    }
}
