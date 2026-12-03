using System.Buffers;
using Forestry.Serialization;

namespace Forestry.ADX
{
    /// <summary>
    /// The names of one upload's blobs, from what its blob definition says. A path or name that is not allowed is
    /// refused, never escaped: the blob would not be where an ADX external table looks for it
    /// </summary>
    internal sealed class BlobNames
    {
        private const string Extension = ".jsonl.gz";

        private static readonly SearchValues<char> Allowed =
            SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789=/-.");

        private readonly Dictionary<BlobPartition, string> _paths = new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<string> _names = new(StringComparer.Ordinal);

        /// <summary>
        /// The full name of a new blob. Asks the partition for its path once, and for a name every time
        /// </summary>
        /// <param name="partition">The blob's partition</param>
        /// <param name="first">The first telemetry of the blob</param>
        /// <exception cref="InvalidOperationException">The path or name is not allowed, or the upload has a blob of that name</exception>
        public string Create(BlobPartition partition, Telemetry first)
        {
            Type telemetryType = first.GetType();

            if (!_paths.TryGetValue(partition, out string? path))
            {
                path = partition.Path;
                Check(path, "path", telemetryType);
                _paths.Add(partition, path);
            }

            string name = partition.GetBlobName(first);
            Check(name, "blob name", telemetryType);

            string fullName = $"{path}/{name}{Extension}";
            return _names.Add(fullName) ? fullName : throw new InvalidOperationException(
                $"The blob definition gave two blobs of {telemetryType.Name} the name '{fullName}'. A name must tell the blobs of a document apart. Nothing of the document was committed.");
        }

        private static void Check(string value, string kind, Type telemetryType)
        {
            int index = value.AsSpan().IndexOfAnyExcept(Allowed);
            if (index >= 0)
            {
                throw Refused(value, kind, telemetryType, $"has the character '{value[index]}'; allowed are a-z, A-Z, 0-9, '=', '/', '-' and '.'");
            }

            // '..' would leave the container
            if (value.Split('/').Any(part => part is "" or "." or ".."))
            {
                throw Refused(value, kind, telemetryType, "is empty or has an empty, '.' or '..' part");
            }
        }

        private static InvalidOperationException Refused(string value, string kind, Type telemetryType, string reason) =>
            new($"The blob definition's {kind} '{value}' for {telemetryType.Name} {reason}. Nothing of the document was committed.");
    }
}
