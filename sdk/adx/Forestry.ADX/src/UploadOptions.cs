using System.Collections.Concurrent;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;

namespace Forestry.ADX
{
    /// <summary>
    /// What uploading one kind of document needs: how it is read, how its telemetries are written, which blobs they
    /// go to, and the sizes of blocks and blobs. Reused for every document of that kind
    /// </summary>
    /// <remarks>
    /// Sizes are in bytes of JSON Lines, before compression. Set everything before the first upload.
    /// </remarks>
    public sealed class UploadOptions
    {
        private const long DefaultBlockSize = 4L * 1024 * 1024;
        private const long DefaultTargetSize = 100L * 1024 * 1024;

        /// <summary>
        /// Deserialize options no upload is using: as many as uploads overlapped. Reused, since creating them again would
        /// rebuild everything they know about the telemetries
        /// </summary>
        private readonly ConcurrentBag<ObservedDeserialization> _idle = [];

        /// <summary>
        /// Creates upload options; <see cref="CreateBlobDefinition"/> must be set before they are used
        /// </summary>
        /// <param name="createDeserializeOptions">
        /// Creates the format's options, with the telemetries to read; see <see cref="CreateDeserializeOptions"/>
        /// </param>
        /// <param name="serialize">JSON Lines options, with the telemetries to write</param>
        /// <exception cref="ArgumentNullException">An argument is null</exception>
        public UploadOptions(Func<DeserializeOptions> createDeserializeOptions, SerializeJsonLinesOptions serialize)
        {
            ArgumentNullException.ThrowIfNull(createDeserializeOptions);
            ArgumentNullException.ThrowIfNull(serialize);

            _createDeserializeOptions = createDeserializeOptions;
            SerializeOptions = serialize;
        }

        /// <summary>
        /// Creates the options a document is read with: new ones each time. Called for the first upload, and again only
        /// when uploads overlap or one has failed
        /// </summary>
        /// <exception cref="ArgumentNullException">The value is null</exception>
        public Func<DeserializeOptions> CreateDeserializeOptions
        {
            get => _createDeserializeOptions;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _createDeserializeOptions = value;
            }
        }

        private Func<DeserializeOptions> _createDeserializeOptions;

        /// <summary>
        /// How telemetries are written
        /// </summary>
        public SerializeJsonLinesOptions SerializeOptions { get; }

        /// <summary>
        /// Creates the blob definition of an upload. Called once per upload, so a blob definition can cache what is the
        /// same for a whole document
        /// </summary>
        /// <exception cref="ArgumentNullException">The value is null</exception>
        public Func<BlobDefinition> CreateBlobDefinition
        {
            get => _createBlobDefinition;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _createBlobDefinition = value;
            }
        }

        private Func<BlobDefinition> _createBlobDefinition = static () =>
            throw new InvalidOperationException($"{nameof(UploadOptions)}.{nameof(CreateBlobDefinition)} is not set: it says which blobs telemetries go to.");

        /// <summary>
        /// The size at which a block is sent, after a whole telemetry. An upload holds one block per open blob in memory.
        /// Default 4 MiB
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not positive</exception>
        public long BlockSize
        {
            get => _blockSize;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
                _blockSize = value;
            }
        }

        private long _blockSize = DefaultBlockSize;

        /// <summary>
        /// The size at which a blob is full, after a whole telemetry; the next telemetry starts another blob. At least
        /// <see cref="BlockSize"/>. Default 100 MiB
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not positive</exception>
        public long TargetSize
        {
            get => _targetSize;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
                _targetSize = value;
            }
        }

        private long _targetSize = DefaultTargetSize;

        /// <summary>
        /// Deserialize options for one upload alone
        /// </summary>
        internal ObservedDeserialization Rent() =>
            _idle.TryTake(out ObservedDeserialization? deserialization) ? deserialization : new ObservedDeserialization(CreateDeserializeOptions());

        /// <summary>
        /// The upload has read its document: the next one can use the options
        /// </summary>
        internal void Return(ObservedDeserialization deserialization)
        {
            deserialization.Observer = null;
            _idle.Add(deserialization);
        }
    }
}
