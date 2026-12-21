using System.Globalization;
using Forestry.Serialization;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// The partitions of one telemetry type, by the document's date and by contract, shared by every StanForD message
    /// (ADX spec 005, R2). A document nearly always has one contract, so the previous telemetry's partition is tried first
    /// </summary>
    /// <param name="folder">The telemetry type's folder, e.g. <c>stem</c></param>
    /// <param name="sequence">A telemetry's key, the last part of its blob's name</param>
    /// <param name="name">What an error calls a telemetry, e.g. <c>Stem 7</c></param>
    internal sealed class ContractPartitions(string folder, Func<Telemetry, long> sequence, Func<Telemetry, string> name)
    {
        private readonly Dictionary<string, ContractPartition> _partitions = new(StringComparer.Ordinal);
        private ContractPartition? _previous;

        public BlobPartition Get(string contract, string machine, DateTimeOffset created, Telemetry telemetry)
        {
            if (_previous?.Contract == contract)
            {
                return _previous;
            }

            if (!_partitions.TryGetValue(contract, out ContractPartition? partition))
            {
                // checked once per contract: only a checked contract gets a partition
                CheckContract(contract, telemetry);

                // the machine and the creation time are the same for the whole document
                DateTime utc = created.UtcDateTime;
                partition = new ContractPartition(
                    contract,
                    string.Create(CultureInfo.InvariantCulture, $"{folder}/year={utc:yyyy}/month={utc:MM}/day={utc:dd}/contract={contract}"),
                    string.Create(CultureInfo.InvariantCulture, $"{MachineName.ToBlobName(machine)}-{utc:yyyyMMdd'T'HHmmss'Z'}-"),
                    sequence);
                _partitions.Add(contract, partition);
            }

            return _previous = partition;
        }

        /// <summary>
        /// Fails a contract that is empty or holds anything but the digits 0-9
        /// </summary>
        private void CheckContract(string contract, Telemetry telemetry)
        {
            if (contract.Length == 0)
            {
                throw new InvalidDataException(
                    $"{name(telemetry)} has no contract: Forestry.ADX.StanForD partitions blobs by contract, and the Forestry AI interpretation needs one.");
            }

            foreach (char character in contract)
            {
                if (!char.IsAsciiDigit(character))
                {
                    throw new InvalidDataException(
                        $"{name(telemetry)} has contract \"{contract}\", but Forestry.ADX.StanForD needs a contract made of digits.");
                }
            }
        }

        private sealed class ContractPartition(string contract, string path, string namePrefix, Func<Telemetry, long> sequence) : BlobPartition
        {
            public string Contract => contract;

            public override string Path => path;

            public override string GetBlobName(Telemetry first) => string.Create(CultureInfo.InvariantCulture, $"{namePrefix}{GetSequence(first)}");

            public override long GetSequence(Telemetry telemetry) => sequence(telemetry);
        }
    }
}
