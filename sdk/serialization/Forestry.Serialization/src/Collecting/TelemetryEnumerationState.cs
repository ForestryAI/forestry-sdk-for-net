namespace Forestry.Serialization
{
    /// <summary>
    /// How far a <see cref="TelemetryEnumeration"/> has come (spec 006 research R68)
    /// </summary>
    public enum TelemetryEnumerationState
    {
        /// <summary>
        /// Telemetries are still enumerated
        /// </summary>
        Running,

        /// <summary>
        /// The source was read completely: the document's collections were handed on
        /// </summary>
        Completed,

        /// <summary>
        /// The enumeration ended otherwise (an exception, a cancellation, disposed early): the document's
        /// collections were deleted
        /// </summary>
        Abandoned
    }
}
