using Forestry.StanForD.Harvesting;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// One choice for both sides of Harvesting's identity (ADX spec 003, research R12, R15): the metrics' <c>Id</c>, built
    /// while reading, and the upload's identification, which decides what is a copy. Set with
    /// <see cref="HarvestingUpload.UseIdentification"/>; <see cref="ForestryAI"/> unless another is chosen
    /// </summary>
    /// <remarks>
    /// The surface only, declared before User Story 5's shells (T031-T033); built in T035.
    /// </remarks>
    public sealed class HarvestingIdentification
    {
        private HarvestingIdentification()
        {
        }

        /// <summary>
        /// <c>forestry-ai</c>: a stem is <c>{MachineUserID}_{OperationalContractNumber}_{StemKey}</c>, kept per contract
        /// and machine user id, with the fingerprint <c>StemNumber:DBH:ButtLogLength</c>
        /// </summary>
        public static HarvestingIdentification ForestryAI => throw new NotImplementedException("ADX spec 003, T035");

        /// <summary>
        /// <c>papinet</c>: a stem is <c>{MachineKey}_{ObjectKey}_{StemKey}</c>, kept per machine and object, without a
        /// fingerprint
        /// </summary>
        public static HarvestingIdentification PapiNet => throw new NotImplementedException("ADX spec 003, T035");

        /// <summary>
        /// <c>stanford</c>: a stem is <c>{MachineKey}_{StemKey}</c>, kept per machine and block of 100,000 stem keys,
        /// without a fingerprint
        /// </summary>
        public static HarvestingIdentification StanForD => throw new NotImplementedException("ADX spec 003, T035");

        /// <summary>
        /// The name, and the manifests' folder: <c>manifest/{Name}/</c>
        /// </summary>
        public string Name => throw new NotImplementedException("ADX spec 003, T035");

        /// <summary>
        /// The reading's side: how <c>Stem.Id</c> and <c>Log.Id</c> are built
        /// </summary>
        public MetricIdentification MetricIdentification => throw new NotImplementedException("ADX spec 003, T035");

        /// <summary>
        /// The upload's side: a stem's scope, key and fingerprint; a log follows its stem
        /// </summary>
        public TelemetryIdentification CreateIdentification() => throw new NotImplementedException("ADX spec 003, T035");
    }
}
