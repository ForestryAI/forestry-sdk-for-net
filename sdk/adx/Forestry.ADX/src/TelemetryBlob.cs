using Forestry.Serialization;
using Forestry.Serialization.Writing;

namespace Forestry.ADX
{
    /// <summary>
    /// The telemetries of one blob while they are gathered: one type, one partition. Holds at most one block of them, as
    /// JSON Lines; the blocks already sent are only their IDs
    /// </summary>
    internal sealed class TelemetryBlob
    {
        private readonly MemoryStream _block = new();
        private readonly BoundedTelemetryStream _writer;
        private readonly List<string> _blockIds = [];

        public TelemetryBlob(BlobPartition partition, Type telemetryType, string name, long targetSize)
        {
            Partition = partition;
            TelemetryType = telemetryType;
            Name = name;
            _writer = new BoundedTelemetryStream(_block, new TelemetryBounds { TargetSize = targetSize });
        }

        public BlobPartition Partition { get; }

        public Type TelemetryType { get; }

        public string Name { get; }

        /// <summary>
        /// The sequence value of the first telemetry
        /// </summary>
        public long First { get; private set; }

        /// <summary>
        /// The sequence value of the last telemetry written so far
        /// </summary>
        public long Last { get; private set; }

        public long Count => _writer.Sequence;

        /// <summary>
        /// Whether the target size is reached
        /// </summary>
        public bool IsFull => _writer.IsFull;

        /// <summary>
        /// The IDs of the blocks sent, in order
        /// </summary>
        public IReadOnlyList<string> BlockIds => _blockIds;

        /// <summary>
        /// The telemetries not sent yet
        /// </summary>
        public ReadOnlyMemory<byte> Block => _block.GetBuffer().AsMemory(0, (int)_block.Length);

        public async ValueTask WriteAsync(Telemetry telemetry, UploadOptions options, CancellationToken cancellationToken)
        {
            long sequence = Partition.GetSequence(telemetry);
            if (Count == 0)
            {
                First = sequence;
            }
            Last = sequence;

            await TelemetrySerialization.SerializeAsync(telemetry, _writer, options.SerializeOptions, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// The block was sent: its memory takes the next one
        /// </summary>
        public void BlockSent(string blockId)
        {
            _blockIds.Add(blockId);
            _block.SetLength(0);
        }

        /// <summary>
        /// Gives the block's memory back, when nothing more is written
        /// </summary>
        public void Release()
        {
            _block.SetLength(0);
            _block.Capacity = 0;
        }
    }
}
