using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Converters;
using Forestry.StanForD.Forwarding.Policies;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// Choices for reading Forwarding documents
    /// </summary>
    public sealed class ForwardingOptions
    {
        /// <summary>
        /// What happens to a volume, weight or number of items whose category matches no <see cref="PartialLoad"/> member,
        /// and to a coordinate that is neither north nor south, or neither east nor west;
        /// <see cref="UnmatchedOccurrence.Fail"/> by default. Ignored, an amount is on no member, and the landing has no
        /// coordinates
        /// </summary>
        public UnmatchedOccurrence Unmatched { get; set; } = UnmatchedOccurrence.Fail;

        /// <summary>
        /// What happens when a machine key is not a GUID (Forestry.StanForD's
        /// <see cref="StanForDOptions.MachineKeyNotGuid"/>); <see cref="PolicyReaction.Ignore"/> by default:
        /// manufacturers hard code the key, and machines of some control systems write other forms, so a client cannot
        /// change it. The key is used as written whatever the setting
        /// </summary>
        public PolicyReaction MachineKeyNotGuid { get; set; } = PolicyReaction.Ignore;

        /// <summary>
        /// What happens when an object has no contract number (Forestry.StanForD's
        /// <see cref="StanForDOptions.ContractNumberMissing"/>); <see cref="PolicyReaction.Warn"/> by default: StanForD,
        /// a global standard, makes it optional, while the Swedish market requires it. Its partial loads'
        /// <c>OperationalContractNumber</c> is then empty
        /// </summary>
        public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;

        /// <summary>
        /// What happens when a load has no operator key; <see cref="PolicyReaction.Fail"/> by default, since StanForD
        /// requires one. Otherwise its partial loads come out with <c>OperatorKey</c> 0 and no operator named. A key the
        /// document does not define fails whatever the setting
        /// </summary>
        public PolicyReaction OperatorMissing { get; set; } = PolicyReaction.Fail;

        /// <summary>
        /// What happens when a load has no load number; <see cref="PolicyReaction.Fail"/> by default, since StanForD
        /// requires one. Otherwise its partial loads come out with <c>LoadNumber</c> 0
        /// </summary>
        public PolicyReaction LoadNumberMissing { get; set; } = PolicyReaction.Fail;

        /// <summary>
        /// What happens when the machine has no user id; <see cref="PolicyReaction.Fail"/> by default, since StanForD
        /// requires one. Otherwise its partial loads come out with an empty <c>MachineUserID</c>
        /// </summary>
        public PolicyReaction MachineUserIDMissing { get; set; } = PolicyReaction.Fail;

        /// <summary>
        /// How each partial load's and object end's <c>Id</c> is built; <see cref="MetricIdentification.StanForD"/> by default
        /// (Forestry.StanForD constitution C1)
        /// </summary>
        /// <exception cref="ArgumentNullException">Set to null</exception>
        public MetricIdentification MetricIdentification
        {
            get => _metricIdentification;
            set => _metricIdentification = value ?? throw new ArgumentNullException(nameof(value));
        }

        private MetricIdentification _metricIdentification = MetricIdentification.StanForD;
    }

    /// <summary>
    /// Sets up options for StanForD Forwarding (fpr) documents and metrics
    /// </summary>
    public static class ForwardingOptionsExtensions
    {
        /// <summary>
        /// Adds what reading a Forwarding document needs: <see cref="PartialLoad"/> and <see cref="ObjectEnd"/>, which come out;
        /// the root, header, landings, deliveries, loads and their parts, and, through
        /// <see cref="StanForDOptionsExtensions.AddStanForD"/>, the machine and the common definitions, which never come
        /// out but are read for the partial loads; and the policies that copy their values
        /// </summary>
        /// <param name="options">Options not used yet, and not for another message: one options object reads one kind of
        /// document</param>
        /// <param name="configure">Changes the <see cref="ForwardingOptions"/> defaults</param>
        /// <returns>The same options</returns>
        /// <exception cref="InvalidOperationException">The options are set up for a message already, e.g.
        /// Harvesting</exception>
        public static DeserializeXmlOptions AddForwarding(this DeserializeXmlOptions options, Action<ForwardingOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            ForwardingOptions forwarding = new();
            configure?.Invoke(forwarding);

            options.AddStanForD(stanForD =>
            {
                stanForD.MachineKeyNotGuid = forwarding.MachineKeyNotGuid;
                stanForD.ContractNumberMissing = forwarding.ContractNumberMissing;
            });

            options.Telemetries
                .Add<PartialLoad>()
                .Add<ObjectEnd>()
                .Add<ForwardedProduction>()
                .Add<ForwardedProductionHeader>()
                .Add<LocationDefinition>()
                .Add<DeliveryDefinition>()
                .Add<Load>()
                .Add<LoadVolume>()
                .Add<LoadGreenMass>()
                .Add<LoadNumberOfItems>()
                .Add<LocationCoordinates>()
                .Add<Latitude>()
                .Add<Longitude>()
                .Add<DeliveryDensity>()
                .Add<DeliveryEstimation>();

            AddEnumConverters(options);

            options.Policies
                .Add<ForwardedProduction>(new ContextOnlyPolicy())
                .Add<ForwardedProductionHeader>(new HeaderPolicy())
                .Add<LocationDefinition>(new DefinitionPolicy<LocationDefinition>(d => d.LocationKey, nameof(LocationDefinition.LocationKey)))
                .Add<DeliveryDefinition>(new DefinitionPolicy<DeliveryDefinition>(d => d.DeliveryKey, nameof(DeliveryDefinition.DeliveryKey)))
                .Add<Load>(new LoadPolicy(forwarding))
                .Add<Machine>(new MachineUserIDPolicy(forwarding.MachineUserIDMissing))
                .Add<LoadVolume>(new LoadVolumePolicy(forwarding.Unmatched))
                .Add<LoadGreenMass>(new LoadGreenMassPolicy(forwarding.Unmatched))
                .Add<LoadNumberOfItems>(new LoadNumberOfItemsPolicy(forwarding.Unmatched))
                .Add<Latitude>(new LatitudePolicy(forwarding.Unmatched))
                .Add<Longitude>(new LongitudePolicy(forwarding.Unmatched))
                .Add<LocationCoordinates>(new LocationCoordinatesPolicy())
                .Add<DeliveryDensity>(new DeliveryDensityPolicy())
                .Add<DeliveryEstimation>(new DeliveryEstimationPolicy())
                .Add<ObjectEnd>(new ObjectEndPolicy(forwarding))
                .Add<PartialLoad>(new PartialLoadTripPolicy(forwarding))
                .Add<PartialLoad>(new PartialLoadLandingPolicy())
                .Add<PartialLoad>(new PartialLoadDeliveryPolicy())
                // Last: an identification sees every member set before it (R47)
                .Add<PartialLoad>(new PartialLoadMetricIdentificationPolicy(forwarding.MetricIdentification));

            return options;
        }

        /// <summary>
        /// Adds what writing Forwarding metrics needs, in any format: <see cref="PartialLoad"/>, <see cref="ObjectEnd"/> and the
        /// converters writing StanForD's enums as their StanForD texts. One options object may write several messages' metrics
        /// </summary>
        /// <typeparam name="TOptions">A format's serialize options, e.g. JSON Lines</typeparam>
        /// <param name="options">Options not used yet</param>
        /// <returns>The same options</returns>
        public static TOptions AddForwarding<TOptions>(this TOptions options) where TOptions : SerializeOptions
        {
            ArgumentNullException.ThrowIfNull(options);

            options.Telemetries.Add<PartialLoad>().Add<ObjectEnd>();

            AddEnumConverters(options);
            return options;
        }

        /// <summary>
        /// StanForD's enum converters, registered so they win over any format's enum converter
        /// </summary>
        private static void AddEnumConverters(TelemetrySerializationOptions options) =>
            options.Converters.Add(new StanForDEnumConverter<CoordinateReferenceSystem>());
    }
}
