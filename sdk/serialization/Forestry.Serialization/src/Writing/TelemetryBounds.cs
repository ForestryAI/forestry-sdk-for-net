using System.Buffers;

namespace Forestry.Serialization.Writing
{
    /// <summary>
    /// The bounds of one bounded output: its limits, whether completing it leaves its inner target open, and how a
    /// <see cref="BoundedTelemetryPipeWriter"/> created over a stream buffers (spec 004 research R53; renamed in spec
    /// 006). Immutable once created, shared by <see cref="BoundedTelemetryStream"/> and
    /// <see cref="BoundedTelemetryPipeWriter"/>
    /// </summary>
    /// <remarks>
    /// A client that collects telemetries into collections (e.g. by observing a deserialization) can write each
    /// collection through a bounded writer and seal it when it is full.
    /// </remarks>
    public sealed class TelemetryBounds
    {
        /// <summary>
        /// No limits, the inner target disposed or completed with the bounded writer, default buffering
        /// </summary>
        public static TelemetryBounds Default { get; } = new();

        /// <summary>
        /// Whether completing the bounded writer leaves its inner <see cref="Stream"/> undisposed, or its
        /// inner <c>PipeWriter</c> uncompleted. Default false
        /// </summary>
        public bool LeaveOpen { get; init; }

        /// <summary>
        /// Bytes after which the output is full, checked between telemetries; null for no limit
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not positive</exception>
        public long? TargetSize
        {
            get => _targetSize;
            init
            {
                if (value is { } size)
                {
                    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size, nameof(TargetSize));
                }

                _targetSize = value;
            }
        }

        private readonly long? _targetSize;

        /// <summary>
        /// Telemetries after which the output is full; null for no limit
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not positive</exception>
        public long? MaxTelemetries
        {
            get => _maxTelemetries;
            init
            {
                if (value is { } count)
                {
                    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count, nameof(MaxTelemetries));
                }

                _maxTelemetries = value;
            }
        }

        private readonly long? _maxTelemetries;

        /// <summary>
        /// Whether <see cref="TargetSize"/> means compressed bytes. Default false: the bytes the bounded
        /// writer sees. Kept for formats that compress (research R53)
        /// </summary>
        public bool SizeIsCompressed { get; init; }

        /// <summary>
        /// Minimum buffer size of the <c>PipeWriter</c> that <see cref="BoundedTelemetryPipeWriter.Create"/>
        /// creates over a stream. Default 4096
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not positive</exception>
        public int MinimumBufferSize
        {
            get => _minimumBufferSize;
            init
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(MinimumBufferSize));
                _minimumBufferSize = value;
            }
        }

        private readonly int _minimumBufferSize = 4096;

        /// <summary>
        /// Memory pool of the <c>PipeWriter</c> that <see cref="BoundedTelemetryPipeWriter.Create"/> creates
        /// over a stream; null for the shared pool
        /// </summary>
        public MemoryPool<byte>? Pool { get; init; }

        /// <summary>
        /// Full once a limit is reached
        /// </summary>
        /// <param name="sequence"></param>
        /// <param name="bytesWritten"></param>
        /// <returns></returns>
        internal bool IsFull(long sequence, long bytesWritten) =>
            (TargetSize is { } size && bytesWritten >= size) || (MaxTelemetries is { } max && sequence >= max);
    }
}
