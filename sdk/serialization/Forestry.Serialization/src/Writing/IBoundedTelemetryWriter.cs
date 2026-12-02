namespace Forestry.Serialization.Writing
{
    /// <summary>
    /// A writer that counts what goes into one bounded output and knows its bounds (spec 004 research R51; renamed
    /// in spec 006): what <see cref="BoundedTelemetryStream"/> and <see cref="BoundedTelemetryPipeWriter"/> share,
    /// so a client can read either the same way
    /// </summary>
    public interface IBoundedTelemetryWriter
    {
        /// <summary>
        /// Its bounds
        /// </summary>
        TelemetryBounds Options { get; }

        /// <summary>
        /// Telemetries written so far, raised by the serializer after each whole telemetry
        /// </summary>
        long Sequence { get; }

        /// <summary>
        /// Bytes that reached the bounded writer
        /// </summary>
        long BytesWritten { get; }

        /// <summary>
        /// A limit in <see cref="Options"/> is reached; checked by whoever collects between telemetries
        /// </summary>
        bool IsFull { get; }
    }

    /// <summary>
    /// How the serializer raises <see cref="IBoundedTelemetryWriter.Sequence"/> at each telemetry boundary; internal,
    /// so nothing else can (research R52)
    /// </summary>
    internal interface IBoundedTelemetryWriterSequence
    {
        /// <summary>
        /// One whole telemetry reached the bounded writer
        /// </summary>
        void OnTelemetryWritten();
    }
}
