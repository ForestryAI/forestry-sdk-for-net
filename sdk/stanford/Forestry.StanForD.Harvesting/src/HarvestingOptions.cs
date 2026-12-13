using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Converters;
using Forestry.StanForD.Harvesting.Policies;

namespace Forestry.StanForD.Harvesting {
    /// <summary>
    /// What happens to a StanForD element whose categories match no telemetry member (FR-012)
    /// </summary>
    public enum UnmatchedOccurrence
    {
        /// <summary>
        /// Deserialization fails, naming the element and its categories (the default)
        /// </summary>
        Fail,

        /// <summary>
        /// The element is ignored
        /// </summary>
        Ignore
    }

    /// <summary>
    /// Choices for shredding Harvesting documents
    /// </summary>
    public sealed class HarvestingOptions
    {
        /// <summary>
        /// What happens to a volume, diameter or measurement whose categories match no <see cref="Log"/>
        /// member; <see cref="UnmatchedOccurrence.Fail"/> by default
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
        /// a global standard, makes it optional, while the Swedish market requires it. Its stems' and logs'
        /// <c>OperationalContractNumber</c> is then empty
        /// </summary>
        public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;

        /// <summary>
        /// How each stem's and log's <c>Id</c> is built; <see cref="MetricIdentification.StanForD"/> by default
        /// (Forestry.StanForD constitution 3.0.0, C1). Another interpretation's is set by the package that defines it,
        /// e.g. Forestry.ADX.StanForD's <c>UseIdentification</c>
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
    /// Sets up XML deserialization options for StanForD Harvesting (hpr) documents
    /// </summary>
    public static class HarvestingOptionsExtensions
    {
        /// <summary>
        /// Adds what shredding a Harvesting document needs: <see cref="Stem"/> and <see cref="Log"/>, the only
        /// telemetries that come out; the header and the log measurements, and, through
        /// <see cref="StanForDOptionsExtensions.AddStanForD"/>, the machine and the common definitions, which never
        /// come out but are read for the stems and logs; converters for the StanForD texts the
        /// telemetries use; and the policies setting each telemetry's identification, creation time and measurements
        /// </summary>
        /// <param name="options">Options not used yet</param>
        /// <param name="configure">Changes the <see cref="HarvestingOptions"/> defaults, e.g. ignoring unmatched
        /// measurements</param>
        /// <returns>The same options</returns>
        public static DeserializeXmlOptions AddHarvesting(this DeserializeXmlOptions options, Action<HarvestingOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            HarvestingOptions harvesting = new();
            configure?.Invoke(harvesting);

            options.AddStanForD(stanForD =>
            {
                stanForD.MachineKeyNotGuid = harvesting.MachineKeyNotGuid;
                stanForD.ContractNumberMissing = harvesting.ContractNumberMissing;
            });

            options.Telemetries
                .Add<Stem>()
                .Add<Log>()
                .Add<HarvestedProductionHeader>()
                .Add<StemCoordinates>()
                .Add<Latitude>()
                .Add<Longitude>()
                .Add<BoomPositioning>()
                .Add<SingleTreeProcessedStem>()
                .Add<LogVolume>()
                .Add<LogMeasurement>()
                .Add<LogDiameter>();

            AddEnumConverters(options);

            options.Policies
                .Add<HarvestedProductionHeader>(new HeaderPolicy())
                .Add<StemCoordinates>(new StemCoordinatesPolicy())
                .Add<Latitude>(new LatitudePolicy(harvesting.Unmatched))
                .Add<Longitude>(new LongitudePolicy(harvesting.Unmatched))
                .Add<BoomPositioning>(new BoomPositioningPolicy(harvesting.Unmatched))
                .Add<SingleTreeProcessedStem>(new SingleTreeProcessedStemPolicy())
                .Add<LogVolume>(new LogVolumePolicy(harvesting.Unmatched))
                .Add<LogMeasurement>(new LogMeasurementPolicy(harvesting.Unmatched))
                .Add<LogDiameter>(new LogDiameterPolicy(harvesting.Unmatched))
                .Add<Stem>(new StemDimensionPolicy())
                .Add<Log>(new LogDimensionPolicy())
                .Add<Stem>(new StemDocumentPolicy())
                .Add<Log>(new LogDocumentPolicy())
                // Last: an identification sees every member set before it (ADX spec 003, R15)
                .Add<Stem>(new StemMetricIdentificationPolicy(harvesting.MetricIdentification))
                .Add<Log>(new LogMetricIdentificationPolicy(harvesting.MetricIdentification));

            return options;
        }

        /// <summary>
        /// Adds what writing Harvesting telemetries needs, in any format: <see cref="Stem"/> and <see cref="Log"/>,
        /// and the converters writing StanForD's enums as their StanForD texts, the writing counterpart of
        /// <see cref="AddHarvesting(DeserializeXmlOptions, Action{HarvestingOptions}?)"/> (serialization spec 005,
        /// research R63)
        /// </summary>
        /// <typeparam name="TOptions">A format's serialize options, e.g. JSON Lines</typeparam>
        /// <param name="options">Options not used yet</param>
        /// <returns>The same options</returns>
        public static TOptions AddHarvesting<TOptions>(this TOptions options) where TOptions : SerializeOptions
        {
            ArgumentNullException.ThrowIfNull(options);

            options.Telemetries
                .Add<Stem>()
                .Add<Log>();

            AddEnumConverters(options);
            return options;
        }

        /// <summary>
        /// StanForD's enum converters, registered so they win over any format's enum converter
        /// </summary>
        private static void AddEnumConverters(TelemetrySerializationOptions options)
        {
            options.Converters.Add(new StanForDEnumConverter<ProcessingCategory>());
            options.Converters.Add(new StanForDEnumConverter<CoordinateReferenceSystem>());
            options.Converters.Add(new StanForDEnumConverter<CuttingReason>());
        }
    }
}
