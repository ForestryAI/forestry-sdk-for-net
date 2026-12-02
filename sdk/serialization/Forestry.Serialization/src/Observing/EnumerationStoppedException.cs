namespace Forestry.Serialization.Observing
{
    /// <summary>
    /// Told to observers when the consumer stopped a deserialization before its source was read completely (e.g. a
    /// <c>break</c>, the enumerator disposed early) (spec 006 research R71). Derives from
    /// <see cref="OperationCanceledException"/>, so code treating cancellation treats it alike; its type tells it apart
    /// from a cancellation by a token
    /// </summary>
    public sealed class EnumerationStoppedException : OperationCanceledException
    {
        /// <summary>
        /// The consumer stopped the enumeration before its source was read completely
        /// </summary>
        public EnumerationStoppedException()
            : base(Formatting.EnumerationStopped)
        {
        }

        /// <summary>
        /// The consumer stopped the enumeration, with a message
        /// </summary>
        /// <param name="message"></param>
        public EnumerationStoppedException(string? message)
            : base(message)
        {
        }

        /// <summary>
        /// The consumer stopped the enumeration, with a message and an inner exception
        /// </summary>
        /// <param name="message"></param>
        /// <param name="innerException"></param>
        public EnumerationStoppedException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }
}
