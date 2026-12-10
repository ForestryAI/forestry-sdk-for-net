using System.Globalization;
using System.Text;
using Forestry.Serialization;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// Places the stems and logs of a Harvesting document by the document's date and by contract, e.g.
    /// <c>stem/year=2026/month=12/day=02/contract=10000001/7-20261202T101500Z-101.jsonl.gz</c>. Other telemetries are left out
    /// </summary>
    /// <remarks>
    /// <para>
    /// A blob's name is <c>{machine}-{created}-{first stem key}</c>:
    /// </para>
    /// <list type="bullet">
    /// <item><description><b>machine</b>, the <c>MachineUserID</c>: whose telemetries they are. A person names the machine, so
    /// letters such as <c>ö</c> lose their marks and other characters become <c>-</c>; the telemetries keep the real
    /// name.</description></item>
    /// <item><description><b>created</b>, the document's creation time in UTC: which document. The same document sent again
    /// gets the same name and is not stored twice; a later one gets its own.</description></item>
    /// <item><description><b>first stem key</b>: which of the document's blobs.</description></item>
    /// </list>
    /// <para>
    /// The contract must be digits (0-9), as the Swedish market writes it: StanForD gives the contract number no form,
    /// and digits need no encoding, so the path's segment, the <c>Contract</c> partition column and the telemetries'
    /// <c>OperationalContractNumber</c> stay equal. A stem or log without a contract, or with anything else in it, fails
    /// with <see cref="InvalidDataException"/> (StanForD spec 003, FR-022, FR-023).
    /// </para>
    /// <para>
    /// The name alone is not safe against duplicates: stems repeated in a later document are stored again, and two
    /// organisations may name their machines alike.
    /// </para>
    /// </remarks>
    public sealed class HarvestingBlobDefinition : BlobDefinition
    {
        private readonly ContractPartitions _stems = new("stem");
        private readonly ContractPartitions _logs = new("log");

        /// <inheritdoc/>
        public override BlobPartition? GetPartition(Telemetry telemetry) => telemetry switch
        {
            Stem stem => _stems.Get(stem.OperationalContractNumber, stem.MachineUserID, stem.HarvestingCreationTime, stem),
            Log log => _logs.Get(log.OperationalContractNumber, log.MachineUserID, log.HarvestingCreationTime, log),
            _ => null
        };

        /// <summary>
        /// Fails a contract that is empty or holds anything but the digits 0-9
        /// </summary>
        private static void CheckContract(string contract, Telemetry telemetry)
        {
            if (contract.Length == 0)
            {
                throw new InvalidDataException(
                    $"{Name(telemetry)} has no contract: Forestry.ADX.StanForD partitions blobs by contract, and the Forestry AI interpretation needs one.");
            }

            foreach (char character in contract)
            {
                if (!char.IsAsciiDigit(character))
                {
                    throw new InvalidDataException(
                        $"{Name(telemetry)} has contract \"{contract}\", but Forestry.ADX.StanForD needs a contract made of digits.");
                }
            }
        }

        private static string Name(Telemetry telemetry) => telemetry switch
        {
            Stem stem => string.Create(CultureInfo.InvariantCulture, $"Stem {stem.StemKey}"),
            Log log => string.Create(CultureInfo.InvariantCulture, $"Log {log.LogKey} of stem {log.StemKey}"),
            _ => telemetry.GetType().Name
        };

        /// <summary>
        /// The partitions of one telemetry type. A document nearly always has one contract, so the previous telemetry's
        /// partition is tried first
        /// </summary>
        private sealed class ContractPartitions(string folder)
        {
            private readonly Dictionary<string, ContractPartition> _partitions = new(StringComparer.Ordinal);
            private ContractPartition? _previous;

            public ContractPartition Get(string contract, string machine, DateTimeOffset created, Telemetry telemetry)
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
                        string.Create(CultureInfo.InvariantCulture, $"{MachineName.ToBlobName(machine)}-{utc:yyyyMMdd'T'HHmmss'Z'}-"));
                    _partitions.Add(contract, partition);
                }

                return _previous = partition;
            }
        }

        private sealed class ContractPartition(string contract, string path, string namePrefix) : BlobPartition
        {
            public string Contract => contract;

            public override string Path => path;

            public override string GetBlobName(Telemetry first) => string.Create(CultureInfo.InvariantCulture, $"{namePrefix}{GetSequence(first)}");

            public override long GetSequence(Telemetry telemetry) => telemetry is Stem stem ? stem.StemKey : ((Log)telemetry).StemKey;
        }

        /// <summary>
        /// A machine's name in the characters a blob's name can hold
        /// </summary>
        /// <remarks>
        /// A fixed table rather than Unicode normalization, which does nothing where .NET runs without language data
        /// (invariant globalization, common in containers): the same document would get different names there. Changing the
        /// table changes names too, and documents sent again would be stored twice.
        /// </remarks>
        private static class MachineName
        {
            private const string Marked = "ÅÄÁÀÂÃÖÓÒÔÕØÉÈÊËÜÚÙÛÍÌÎÏÇÑÝåäáàâãöóòôõøéèêëüúùûíìîïçñýÿ";
            private const string Plain = "AAAAAAOOOOOOEEEEUUUUIIIICNYaaaaaaooooooeeeeuuuuiiiicnyy";

            public static string ToBlobName(string machine)
            {
                StringBuilder name = new(machine.Length);

                foreach (char character in machine)
                {
                    if (char.IsAsciiLetterOrDigit(character) || character is '-' or '.')
                    {
                        name.Append(character);
                    }
                    else if (Marked.IndexOf(character, StringComparison.Ordinal) is >= 0 and int index)
                    {
                        name.Append(Plain[index]);
                    }
                    else if (character is 'Æ' or 'æ')
                    {
                        name.Append(character is 'Æ' ? "AE" : "ae");
                    }
                    else if (character is < '̀' or > 'ͯ')
                    {
                        name.Append('-');
                    }

                    // the rest are marks written after their letter, e.g. 'o' and two dots: the letter is kept
                }

                return name.ToString();
            }
        }
    }
}
