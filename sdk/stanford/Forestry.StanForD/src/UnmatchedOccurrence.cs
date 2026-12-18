namespace Forestry.StanForD {
    /// <summary>
    /// What happens to a StanForD element whose categories match no telemetry member (FR-012)
    /// </summary>
    public enum UnmatchedOccurrence
    {
        /// <summary>
        /// Deserialization fails, naming the element and its categories (the default)
        /// </summary>
        Fail,

        /// <summary>
        /// The element is ignored
        /// </summary>
        Ignore
    }
}
