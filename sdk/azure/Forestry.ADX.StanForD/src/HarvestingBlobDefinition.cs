using System.Globalization;
using Forestry.Serialization;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// Places the stems and logs of a Harvesting document by the document's date and by contract, e.g.
    /// <c>stem/year=2026/month=12/day=02/contract=10000001/7-20261202T101500Z-101.jsonl.gz</c>. Other telemetries are ignored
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
        private readonly ContractPartitions _stems = new("stem", static stem => ((Stem)stem).StemKey, Name);
        private readonly ContractPartitions _logs = new("log", static log => ((Log)log).StemKey, Name);

        /// <inheritdoc/>
        public override BlobPartition? GetPartition(Telemetry telemetry) => telemetry switch
        {
            Stem stem => _stems.Get(stem.OperationalContractNumber, stem.MachineUserID, stem.HarvestingCreationTime, stem),
            Log log => _logs.Get(log.OperationalContractNumber, log.MachineUserID, log.HarvestingCreationTime, log),
            _ => null
        };

        private static string Name(Telemetry telemetry) => telemetry switch
        {
            Stem stem => string.Create(CultureInfo.InvariantCulture, $"Stem {stem.StemKey}"),
            Log log => string.Create(CultureInfo.InvariantCulture, $"Log {log.LogKey} of stem {log.StemKey}"),
            _ => telemetry.GetType().Name
        };
    }
}
