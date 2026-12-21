using System.Globalization;
using Forestry.Serialization;
using Forestry.StanForD.Forwarding;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// Places the partial loads and object ends of a Forwarding document by the document's date and by contract, e.g.
    /// <c>partial-load/year=2026/month=12/day=02/contract=10000001/7-20261202T101500Z-54863.jsonl.gz</c>. Other telemetries
    /// are ignored
    /// </summary>
    /// <remarks>
    /// <para>
    /// A blob's name is <c>{machine}-{created}-{first key}</c>:
    /// </para>
    /// <list type="bullet">
    /// <item><description><b>machine</b>, the <c>MachineUserID</c>: whose telemetries they are. Letters such as <c>ö</c>
    /// lose their marks and other characters become <c>-</c>; the telemetries keep the real name.</description></item>
    /// <item><description><b>created</b>, the document's creation time in UTC: which document.</description></item>
    /// <item><description><b>first key</b>, the load key, or the object key for object ends: which of the document's
    /// blobs.</description></item>
    /// </list>
    /// <para>
    /// The contract must be digits (0-9), as <see cref="HarvestingBlobDefinition"/> says and for the same reasons. A
    /// partial load or object end without a contract, or with anything else in it, fails with
    /// <see cref="InvalidDataException"/>.
    /// </para>
    /// </remarks>
    public sealed class ForwardingBlobDefinition : BlobDefinition
    {
        private readonly ContractPartitions _partialLoads = new("partial-load", static load => ((PartialLoad)load).LoadKey, Name);
        private readonly ContractPartitions _objectEnds = new("object-end", static end => ((ObjectEnd)end).ObjectKey, Name);

        /// <inheritdoc/>
        public override BlobPartition? GetPartition(Telemetry telemetry) => telemetry switch
        {
            PartialLoad load => _partialLoads.Get(load.OperationalContractNumber, load.MachineUserID, load.ForwardingCreationTime, load),
            ObjectEnd end => _objectEnds.Get(end.OperationalContractNumber, end.MachineUserID, end.ForwardingCreationTime, end),
            _ => null
        };

        private static string Name(Telemetry telemetry) => telemetry switch
        {
            PartialLoad load => string.Create(CultureInfo.InvariantCulture, $"Partial load {load.PartialLoadKey} of load {load.LoadKey}"),
            ObjectEnd end => string.Create(CultureInfo.InvariantCulture, $"The end of object {end.ObjectKey}"),
            _ => telemetry.GetType().Name
        };
    }
}
