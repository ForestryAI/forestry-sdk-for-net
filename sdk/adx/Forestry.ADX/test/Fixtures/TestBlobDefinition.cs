using Forestry.Serialization;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Places <see cref="TestReading"/>s by day and contract, one partition instance for each, and leaves other
    /// telemetries out; counts what the client asks it (ADX spec 001, research R8, R13)
    /// </summary>
    public sealed class TestBlobDefinition : BlobDefinition
    {
        private readonly Dictionary<(DateOnly Day, string Contract), Partition> _partitions = [];

        /// <summary>
        /// Added to every path, e.g. a character that is not allowed
        /// </summary>
        public string PathSuffix { get; init; } = string.Empty;

        /// <summary>
        /// Added to every blob name, e.g. a character that is not allowed
        /// </summary>
        public string NameSuffix { get; init; } = string.Empty;

        public int PartitionCalls { get; private set; }

        public int PathCalls { get; private set; }

        public int NameCalls { get; private set; }

        public override BlobPartition? GetPartition(Telemetry telemetry)
        {
            PartitionCalls++;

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

        private sealed class Partition(TestBlobDefinition definition, DateOnly day, string contract) : BlobPartition
        {
            public override string Path
            {
                get
                {
                    definition.PathCalls++;
                    return $"reading/day={day:yyyy-MM-dd}/contract={contract}{definition.PathSuffix}";
                }
            }

            public override string GetBlobName(Telemetry first)
            {
                definition.NameCalls++;
                TestReading reading = (TestReading)first;
                return $"{reading.Source}-{reading.Created.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{reading.Sequence}{definition.NameSuffix}";
            }

            public override long GetSequence(Telemetry telemetry) => ((TestReading)telemetry).Sequence;
        }
    }
}
