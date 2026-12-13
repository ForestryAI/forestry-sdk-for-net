using Forestry.Serialization;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Places <see cref="TestReading"/>s by day and contract, one partition instance for each, <see cref="TestPart"/>s
    /// by contract under <c>part/</c>, and leaves other telemetries out; counts what the client asks it (ADX spec 001,
    /// research R8, R13; ADX spec 003)
    /// </summary>
    public sealed class TestBlobDefinition : BlobDefinition
    {
        private readonly Dictionary<(DateOnly Day, string Contract), Partition> _partitions = [];
        private readonly Dictionary<string, PartPartition> _parts = new(StringComparer.Ordinal);

        /// <summary>
        /// Every partition's path, instead of one by day and contract
        /// </summary>
        public string? Path { get; init; }

        /// <summary>
        /// Every blob's name, instead of one by document and first reading
        /// </summary>
        public string? Name { get; init; }

        public int PartitionCalls { get; private set; }

        public int PathCalls { get; private set; }

        public int NameCalls { get; private set; }

        public override BlobPartition? GetPartition(Telemetry telemetry)
        {
            PartitionCalls++;

            if (telemetry is TestPart part)
            {
                if (!_parts.TryGetValue(part.Contract, out PartPartition? parts))
                {
                    _parts[part.Contract] = parts = new PartPartition(part.Contract);
                }

                return parts;
            }

            if (telemetry is not TestReading reading)
            {
                return null;
            }

            if (!_partitions.TryGetValue((reading.Day, reading.Contract), out Partition? partition))
            {
                _partitions[(reading.Day, reading.Contract)] = partition = new Partition(this, reading.Day, reading.Contract);
            }

            return partition;
        }

        private sealed class PartPartition(string contract) : BlobPartition
        {
            public override string Path => $"part/contract={contract}";

            public override string GetBlobName(Telemetry first)
            {
                TestPart part = (TestPart)first;
                return $"{part.Source}-{part.Created.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{part.Sequence}-{part.Index}";
            }

            public override long GetSequence(Telemetry telemetry) => ((TestPart)telemetry).Sequence;
        }

        private sealed class Partition(TestBlobDefinition definition, DateOnly day, string contract) : BlobPartition
        {
            public override string Path
            {
                get
                {
                    definition.PathCalls++;
                    return definition.Path ?? $"reading/day={day:yyyy-MM-dd}/contract={contract}";
                }
            }

            public override string GetBlobName(Telemetry first)
            {
                definition.NameCalls++;
                TestReading reading = (TestReading)first;
                return definition.Name ?? $"{reading.Source}-{reading.Created.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{reading.Sequence}";
            }

            public override long GetSequence(Telemetry telemetry) => ((TestReading)telemetry).Sequence;
        }
    }
}
