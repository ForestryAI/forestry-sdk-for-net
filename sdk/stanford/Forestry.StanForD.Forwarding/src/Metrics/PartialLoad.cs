namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// What a forwarder put at one landing, for one delivery, on one trip, from StanForD Forwarding <c>PartialLoad</c>,
    /// with its landing, delivery, object, trip and machine copied on, so no query joins
    /// </summary>
    /// <remarks>
    /// <para>
    /// Some machines repeat every partial load so far in each document. Duplicates have the same values in the members that
    /// identify them: keep one of each before adding anything up.
    /// </para>
    /// <para>
    /// <b>What identifies it</b> is members of its own, and which ones is an interpretation, chosen where metrics are written:
    /// </para>
    /// <list type="bullet">
    /// <item><b>Forestry AI</b>: <see cref="OperationalContractNumber"/>, <see cref="MachineUserID"/>,
    /// <see cref="LoadKey"/>, <see cref="PartialLoadKey"/>. Duplicates also have the same <see cref="ObjectKey"/>,
    /// <see cref="LocationKey"/>, <see cref="DeliveryKey"/> and <see cref="UnloadingTime"/></item>
    /// <item><b>StanForD</b>: <see cref="MachineKey"/>, <see cref="LoadKey"/>, <see cref="PartialLoadKey"/></item>
    /// </list>
    /// <para>
    /// Members keep StanForD's names, and each names its source. A number is <c>null</c>, and a text empty, when the
    /// document does not say. Where the Swedish market gives a free text a meaning, the member's remarks say so.
    /// </para>
    /// </remarks>
    public sealed class PartialLoad : Metric
    {
        #region identification
        /// <summary>
        /// The machine's own key, from StanForD <c>Machine/MachineKey</c>, as written. Meant as a GUID; machines of
        /// some control systems write other forms
        /// </summary>
        public string MachineKey { get; set; } = string.Empty;

        /// <summary>
        /// The trip's key, from StanForD <c>Load/LoadKey</c>: unique for its <see cref="MachineKey"/>
        /// </summary>
        /// <remarks>
        /// A <c>long</c>: some machines write 18 digits (spec 004, R41)
        /// </remarks>
        public long LoadKey { get; set; }

        /// <summary>
        /// The partial load's key, from StanForD <c>PartialLoad/PartialLoadKey</c>: unique inside its load only
        /// </summary>
        public int PartialLoadKey { get; set; }
        #endregion

        #region metrics
        /// <summary>
        /// Solid volume under bark, in <see cref="VolumeUnit"/>, from StanForD <c>LoadVolume</c> with category
        /// "Volume, m3sub"; <c>null</c> when missing, which is not a volume of 0
        /// </summary>
        /// <remarks>
        /// Usually an estimate, see <see cref="DeliveryEstimationMethod"/>
        /// </remarks>
        [StanForDCategory("LoadVolume", "loadVolumeCategory", "Volume, m3sub")]
        public decimal? VolumeUnderBark { get; set; }

        /// <summary>
        /// Solid volume over bark, in <see cref="VolumeUnit"/>, from StanForD <c>LoadVolume</c> with category
        /// "Volume, m3sob"; <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadVolume", "loadVolumeCategory", "Volume, m3sob")]
        public decimal? VolumeOverBark { get; set; }

        /// <summary>
        /// Solid volume of bundles, length times cross-sectional area, in <see cref="VolumeUnit"/>, from StanForD
        /// <c>LoadVolume</c> with category "Solid volume of bundles (length*cross sectional area), m3"; <c>null</c> when
        /// missing
        /// </summary>
        [StanForDCategory("LoadVolume", "loadVolumeCategory", "Solid volume of bundles (length*cross sectional area), m3")]
        public decimal? BundleVolume { get; set; }

        /// <summary>
        /// Loose volume, in <see cref="VolumeUnit"/>, from StanForD <c>LoadVolume</c> with category "Loose volume, m3";
        /// <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadVolume", "loadVolumeCategory", "Loose volume, m3")]
        public decimal? LooseVolume { get; set; }

        /// <summary>
        /// Solid volume with bark, branches and needles, in <see cref="VolumeUnit"/>, from StanForD <c>LoadVolume</c>
        /// with category "Solid volume including bark, branches and needles, m3"; <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadVolume", "loadVolumeCategory", "Solid volume including bark, branches and needles, m3")]
        public decimal? WholeTreeVolume { get; set; }

        /// <summary>
        /// Weight measured when loading, in <see cref="WeightUnit"/>, from StanForD <c>LoadGreenMass</c> with category
        /// "Loading"; <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadGreenMass", "loadGreenMassMethod", "Loading")]
        public decimal? GreenMassLoading { get; set; }

        /// <summary>
        /// Weight measured when unloading, in <see cref="WeightUnit"/>, from StanForD <c>LoadGreenMass</c> with category
        /// "Unloading"; <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadGreenMass", "loadGreenMassMethod", "Unloading")]
        public decimal? GreenMassUnloading { get; set; }

        /// <summary>
        /// Estimated number of logs, from StanForD <c>LoadNumberOfItems</c> with category "Estimated number of logs";
        /// <c>null</c> when missing
        /// </summary>
        [StanForDCategory("LoadNumberOfItems", "loadNumberOfCategory", "Estimated number of logs")]
        public int? EstimatedNumberOfLogs { get; set; }

        /// <summary>
        /// Number of bundles, from StanForD <c>LoadNumberOfItems</c> with category "Number of bundles"; <c>null</c> when
        /// missing
        /// </summary>
        [StanForDCategory("LoadNumberOfItems", "loadNumberOfCategory", "Number of bundles")]
        public int? NumberOfBundles { get; set; }

        /// <summary>
        /// Metres driven since the previous unloading, from StanForD <c>Load/DistanceFromLastUnloading</c>; <c>null</c>
        /// when missing
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The trip's, not the partial load's</b>: every partial load of a trip carries the same distance, so count it
        /// once per <see cref="MachineKey"/> and <see cref="LoadKey"/>. That also leaves out copies from other documents.
        /// </para>
        /// <para>
        /// Many trips have none. Leave those out of an average, rather than counting them as 0.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// int? metres = partialLoads
        ///     .DistinctBy(partialLoad => (partialLoad.MachineKey, partialLoad.LoadKey))
        ///     .Sum(trip => trip.DistanceFromLastUnloading);
        /// </code>
        /// </example>
        public int? DistanceFromLastUnloading { get; set; }
        #endregion

        #region time
        /// <summary>
        /// When the load was unloaded, in UTC, from StanForD <c>Load/UnloadingTime</c>
        /// </summary>
        /// <remarks>
        /// Can be later than <see cref="ForwardingCreationTime"/>
        /// </remarks>
        public DateTimeOffset UnloadingTime { get; set; }

        /// <summary>
        /// When the machine created the document, in UTC, from StanForD <c>ForwardedProductionHeader/CreationDate</c>:
        /// the only member that differs between copies, the latest being the latest description
        /// </summary>
        public DateTimeOffset ForwardingCreationTime { get; set; }
        #endregion

        #region landing
        /// <summary>
        /// The landing's key, from StanForD <c>PartialLoad/LocationKey</c>
        /// </summary>
        /// <remarks>
        /// Several machines write 1 for the landing on every contract: tell landings apart by contract, object and this
        /// key together
        /// </remarks>
        public int LocationKey { get; set; }

        /// <summary>
        /// The landing's external reference, from StanForD <c>LocationDefinition/LocationUserID</c>
        /// </summary>
        public string LocationUserID { get; set; } = string.Empty;

        /// <summary>
        /// The landing's name, from StanForD <c>LocationDefinition/LocationName</c>
        /// </summary>
        public string LocationName { get; set; } = string.Empty;

        /// <summary>
        /// Free text about the landing, from StanForD <c>LocationDefinition/LocationInfo</c>, as written
        /// </summary>
        public string LocationInfo { get; set; } = string.Empty;

        /// <summary>
        /// Free text about the road at the landing, from StanForD <c>LocationDefinition/RoadCondition</c>, as written:
        /// also when it is only dashes
        /// </summary>
        /// <remarks>
        /// StanForD has no standard for it. In Sweden it is probably meant to hold the four digits of the road standard,
        /// but that is a guess: no document seen has a digit in it, so nothing is read out of the text
        /// </remarks>
        public string RoadCondition { get; set; } = string.Empty;

        /// <summary>
        /// Latitude in decimal degrees, negative south, from StanForD <c>LocationCoordinates/Latitude</c>: usually
        /// where the forwarder stood; <c>null</c> when missing
        /// </summary>
        public decimal? LocationLatitude { get; set; }

        /// <summary>
        /// Longitude in decimal degrees, negative west, from StanForD <c>LocationCoordinates/Longitude</c>: usually
        /// where the forwarder stood; <c>null</c> when missing
        /// </summary>
        public decimal? LocationLongitude { get; set; }

        /// <summary>
        /// What the coordinates refer to, from StanForD <c>LocationCoordinates@coordinateReferenceSystem</c>
        /// or, in version 4.1, <c>ForwardedProduction@coordinateReferenceSystem</c>; <c>null</c> when missing
        /// </summary>
        public CoordinateReferenceSystem? CoordinateReferenceSystem { get; set; }
        #endregion

        #region delivery
        /// <summary>
        /// The delivery's key, from StanForD <c>PartialLoad/DeliveryKey</c>
        /// </summary>
        /// <remarks>
        /// <b>Safe within one document only</b>: some machines start again at 1 in every document, so the same key can be
        /// birch in one and conifer in the next. Across documents, group by <see cref="DeliveryInfo"/> and
        /// <see cref="DeliveryDestination"/>
        /// </remarks>
        public int DeliveryKey { get; set; }

        /// <summary>
        /// Free text about the delivery, from StanForD <c>DeliveryDefinition/DeliveryInfo</c>, as written
        /// </summary>
        /// <remarks>
        /// In Sweden usually the assortment code, the tradable goods, such as <c>104-1</c> for birch pulpwood. That is
        /// industry practice, not a rule in StanForD, so other texts occur. It is not the product, which is a cutting
        /// instruction. See Skogforsk, Introduction to StanForD 2010, appendix 3
        /// </remarks>
        public string DeliveryInfo { get; set; } = string.Empty;

        /// <summary>
        /// Where the delivery is going, e.g. a terminal or an industry, from StanForD
        /// <c>DeliveryDefinition/DeliveryDestination</c>, as written
        /// </summary>
        public string DeliveryDestination { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's name, from StanForD <c>DeliveryDefinition/DeliveryName</c>
        /// </summary>
        public string DeliveryName { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's external reference, from StanForD <c>DeliveryDefinition/DeliveryUserID</c>
        /// </summary>
        public string DeliveryUserID { get; set; } = string.Empty;

        /// <summary>
        /// The delivery's version, from StanForD <c>DeliveryDefinition/DeliveryVersion</c>
        /// </summary>
        public string DeliveryVersion { get; set; } = string.Empty;

        /// <summary>
        /// Density in kg/m³, from StanForD <c>DeliveryDefinition/Density</c>; <c>null</c> when missing
        /// </summary>
        public decimal? DeliveryDensity { get; set; }

        /// <summary>
        /// The volume <see cref="DeliveryDensity"/> is per, as written, from StanForD <c>Density@densityCategory</c> or,
        /// in version 4.1, <c>DeliveryDefinition/ForwardingVolumeCategory</c>
        /// </summary>
        public string DeliveryDensityCategory { get; set; } = string.Empty;

        /// <summary>
        /// How the amount was estimated, as written, from StanForD <c>DeliveryEstimation/DeliveryEstimationMethod</c>:
        /// keeps an estimate from being taken for a measurement
        /// </summary>
        public string DeliveryEstimationMethod { get; set; } = string.Empty;

        /// <summary>
        /// The unit estimated in, as written, from StanForD <c>DeliveryEstimation/DeliveryEstimationUnit</c>
        /// </summary>
        public string DeliveryEstimationUnit { get; set; } = string.Empty;
        #endregion

        #region object
        /// <summary>
        /// The operational contract, from StanForD <c>ObjectDefinition/ContractNumber</c> of the landing's object; empty
        /// when the object has none (<see cref="ForwardingOptions.ContractNumberMissing"/>)
        /// </summary>
        public string OperationalContractNumber { get; set; } = string.Empty;

        /// <summary>
        /// The landing's object, from StanForD <c>LocationDefinition/ObjectKey</c>
        /// </summary>
        /// <remarks>
        /// Some machines write 1 on every contract, so tell objects apart by contract too
        /// </remarks>
        public int ObjectKey { get; set; }

        /// <summary>
        /// The object's name, from StanForD <c>ObjectDefinition/ObjectName</c>
        /// </summary>
        public string ObjectName { get; set; } = string.Empty;

        /// <summary>
        /// The object's external reference, from StanForD <c>ObjectDefinition/ObjectUserID</c>
        /// </summary>
        public string ObjectUserID { get; set; } = string.Empty;
        #endregion

        #region trip
        /// <summary>
        /// The trip's number on its object, from StanForD <c>Load/LoadNumber</c>; some machines write the load key here.
        /// StanForD requires it; 0 when a document has none and <see cref="ForwardingOptions.LoadNumberMissing"/> lets it
        /// through
        /// </summary>
        public long LoadNumber { get; set; }

        /// <summary>
        /// Who drove, from StanForD <c>Load/OperatorKey</c>. StanForD requires it; 0, with no operator named,
        /// when a document has none and <see cref="ForwardingOptions.OperatorMissing"/> lets it through
        /// </summary>
        public int OperatorKey { get; set; }

        /// <summary>
        /// Business the operator works for, from StanForD <c>OperatorDefinition/ContactInformation/BusinessName</c>;
        /// personal details are never read
        /// </summary>
        public string OperatorBusinessName { get; set; } = string.Empty;

        /// <summary>
        /// The operator's external reference, from StanForD <c>OperatorDefinition/OperatorUserID</c>
        /// </summary>
        public string OperatorUserID { get; set; } = string.Empty;
        #endregion

        #region machine
        /// <summary>
        /// The machine as its user names it, from StanForD <c>Machine/MachineUserID</c>. StanForD requires it; empty
        /// when a document has none and <see cref="ForwardingOptions.MachineUserIDMissing"/> lets it through
        /// </summary>
        public string MachineUserID { get; set; } = string.Empty;

        /// <summary>
        /// The machine's owner, from StanForD <c>Machine/MachineOwnerID</c>
        /// </summary>
        public string MachineOwnerID { get; set; } = string.Empty;

        /// <summary>
        /// The logging contractor's business identity, from StanForD <c>Machine/LoggingContractor/BusinessID</c>
        /// </summary>
        public string LoggingContractorBusinessID { get; set; } = string.Empty;
        #endregion

        #region units
        /// <summary>
        /// The unit of the volumes, e.g. "m3", from StanForD <c>ForwardedProduction@volumeUnit</c>
        /// </summary>
        public string VolumeUnit { get; set; } = string.Empty;

        /// <summary>
        /// The unit of the weights, e.g. "kg", from StanForD <c>ForwardedProduction@weightUnit</c>
        /// </summary>
        public string WeightUnit { get; set; } = string.Empty;
        #endregion
    }
}
