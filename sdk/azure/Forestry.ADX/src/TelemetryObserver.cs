using System.ClientModel.Primitives;
using System.IO.Compression;
using Forestry.Serialization;
using Forestry.Serialization.Observing;

namespace Forestry.ADX
{
    /// <summary>
    /// Observes the deserialization of one uploaded document: gathers its telemetries into blobs, and sends each
    /// block while the document is read. Nothing is committed before <see cref="CommitAsync()"/>
    /// </summary>
    /// <remarks>
    /// The deserialization waits for each call, so a slow Blob Storage slows reading instead of filling memory.
    /// </remarks>
    internal sealed class TelemetryObserver(TelemetryBlockOperations operations, UploadOptions options, UploadClock clock) : IAsyncObserver<Telemetry>
    {
        private readonly Guid _upload = Guid.NewGuid();
        private readonly BlobDefinition _definition = options.CreateBlobDefinition();
        private readonly BlobNames _names = new();

        /// <summary>
        /// Every blob, in the order opened
        /// </summary>
        private readonly List<TelemetryBlob> _blobs = [];

        /// <summary>
        /// The blobs still taking telemetries
        /// </summary>
        private readonly Dictionary<(BlobPartition Partition, Type TelemetryType), TelemetryBlob> _open = [];

        private readonly Dictionary<Type, long> _ignored = [];

        /// <summary>
        /// The compressed block being sent; one is enough, since blocks are sent one at a time
        /// </summary>
        private readonly MemoryStream _compressed = new();

        private TelemetryBlob? _last;
        private PipelineResponse? _response;

        public ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken) =>
            GetPartition(value) is { } partition ? WriteAsync(value, partition, cancellationToken) : ValueTask.CompletedTask;

        /// <summary>
        /// The blob definition's partition of a telemetry; null when it ignores the telemetry, which is then counted in
        /// <see cref="UploadResult.Ignored"/>
        /// </summary>
        public BlobPartition? GetPartition(Telemetry value)
        {
            if (_definition.GetPartition(value) is { } partition)
            {
                return partition;
            }

            Ignore(value.GetType());
            return null;
        }

        /// <summary>
        /// Counts a telemetry left out by choice in <see cref="UploadResult.Ignored"/>
        /// </summary>
        public void Ignore(Type telemetryType) => _ignored[telemetryType] = _ignored.GetValueOrDefault(telemetryType) + 1;

        /// <summary>
        /// Writes a telemetry into its partition's blob, sending a block when one is full
        /// </summary>
        public async ValueTask WriteAsync(Telemetry value, BlobPartition partition, CancellationToken cancellationToken)
        {
            Type telemetryType = value.GetType();
            TelemetryBlob blob = GetBlob(partition, telemetryType, value);
            await blob.WriteAsync(value, options, cancellationToken).ConfigureAwait(false);

            if (blob.IsFull)
            {
                _open.Remove((partition, telemetryType));
                _last = null;
                await CloseAsync(blob, cancellationToken).ConfigureAwait(false);
            }
            else if (blob.Block.Length >= options.BlockSize)
            {
                await PutBlockAsync(blob, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The document was read completely: the final blocks are sent. Committing waits until the deserialization has
        /// ended, since another observer can still fail here
        /// </summary>
        public async ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            foreach (TelemetryBlob blob in _open.Values)
            {
                await CloseAsync(blob, cancellationToken).ConfigureAwait(false);
            }

            _open.Clear();
            _last = null;
        }

        /// <summary>
        /// The document was not read completely: nothing is committed, and Blob Storage drops the blocks after a week
        /// </summary>
        public ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken)
        {
            foreach (TelemetryBlob blob in _open.Values)
            {
                blob.Release();
            }

            return ValueTask.CompletedTask;
        }

        /// <summary>
        /// Commits every blob, one at a time. A commit that fails is reported, not thrown, and the others still run: part
        /// of the document may be visible by then, so the caller needs to know which part. For the same reason it cannot
        /// be cancelled
        /// </summary>
        /// <returns>What was done, and the last response; null when nothing was sent</returns>
        public async Task<(UploadResult Result, PipelineResponse? Response)> CommitAsync()
        {
            List<UploadedBlob> blobs = new(_blobs.Count);

            foreach (TelemetryBlob blob in _blobs)
            {
                blobs.Add(await CommitAsync(blob).ConfigureAwait(false));
            }

            return (new UploadResult(blobs, _ignored), _response);
        }

        private TelemetryBlob GetBlob(BlobPartition partition, Type telemetryType, Telemetry first)
        {
            // telemetries of one partition usually follow each other
            if (_last is not null && ReferenceEquals(_last.Partition, partition) && _last.TelemetryType == telemetryType)
            {
                return _last;
            }

            if (!_open.TryGetValue((partition, telemetryType), out TelemetryBlob? blob))
            {
                blob = new TelemetryBlob(partition, telemetryType, _names.Create(partition, first), options.TargetSize);
                _open.Add((partition, telemetryType), blob);
                _blobs.Add(blob);
            }

            return _last = blob;
        }

        private async ValueTask CloseAsync(TelemetryBlob blob, CancellationToken cancellationToken)
        {
            if (blob.Block.Length > 0)
            {
                await PutBlockAsync(blob, cancellationToken).ConfigureAwait(false);
            }

            blob.Release();
        }

        /// <summary>
        /// Sends a blob's block as one gzip member; a blob's members together are one valid gzip file
        /// </summary>
        private async ValueTask PutBlockAsync(TelemetryBlob blob, CancellationToken cancellationToken)
        {
            _compressed.SetLength(0);
            using (GZipStream gzip = new(_compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                gzip.Write(blob.Block.Span);
            }

            string blockId = TelemetryBlockOperations.CreateBlockId(_upload, blob.BlockIds.Count);
            ReadOnlyMemory<byte> content = _compressed.GetBuffer().AsMemory(0, (int)_compressed.Length);

            long sending = clock.Start();
            Keep(await operations.PutBlockAsync(blob.Name, blockId, content, cancellationToken).ConfigureAwait(false));
            clock.Add(UploadPhase.MetricUploads, sending);
            blob.BlockSent(blockId);
        }

        private async Task<UploadedBlob> CommitAsync(TelemetryBlob blob)
        {
            PipelineResponse? response = null;

            try
            {
                response = await operations.PutBlockListAsync(
                    blob.Name, blob.BlockIds, blob.First, blob.Last, blob.Count, CancellationToken.None).ConfigureAwait(false);
                Keep(response);
            }
            catch (Exception)
            {
                // no response came, after the retries: reported below as not committed
            }

            string? errorCode = response is null ? null : TelemetryBlockOperations.GetErrorCode(response);

            // 409 has other reasons too, e.g. a container being deleted: then nothing is stored
            UploadResponseType responseType = (response?.Status, errorCode) switch
            {
                (201, _) => UploadResponseType.Committed,
                (409, "BlobAlreadyExists") or (412, _) => UploadResponseType.AlreadyUploaded,
                _ => UploadResponseType.NotCommitted
            };
            bool isRefused = responseType == UploadResponseType.NotCommitted && response is not null;

            return new UploadedBlob
            {
                Name = blob.Name,
                TelemetryType = blob.TelemetryType,
                First = blob.First,
                Last = blob.Last,
                Count = blob.Count,
                ResponseType = responseType,
                Status = isRefused ? response!.Status : null,
                ErrorCode = isRefused ? errorCode : null
            };
        }

        /// <summary>
        /// Only the last response is handed to the caller
        /// </summary>
        private void Keep(PipelineResponse response)
        {
            _response?.Dispose();
            _response = response;
        }
    }
}
