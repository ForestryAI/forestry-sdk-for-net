namespace Forestry.StanForD
{
    /// <summary>
    /// What a StanForD deserialization policy does when a value is not as StanForD expects, such as a machine key that
    /// is not a GUID (<see cref="StanForDOptions"/>)
    /// </summary>
    public enum PolicyReaction
    {
        /// <summary>
        /// Deserialization throws, naming what is wrong
        /// </summary>
        Fail,

        /// <summary>
        /// A warning is written to the <c>Forestry-StanForD</c> event source, and deserialization goes on
        /// </summary>
        Warn,

        /// <summary>
        /// Nothing is said, and deserialization goes on
        /// </summary>
        Ignore,
    }
}
