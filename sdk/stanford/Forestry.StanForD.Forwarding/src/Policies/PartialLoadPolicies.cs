using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// A partial load's trip, operator, machine, creation time and units (FR-007, R50)
    /// </summary>
    /// <param name="options">What a load without an operator or load number, or a machine without a user id, does;
    /// <see cref="LoadPolicy"/> and <see cref="MachineUserIDPolicy"/> warn</param>
    internal sealed class PartialLoadTripPolicy(ForwardingOptions options) : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine key, load key, partial load key, unloading time or creation
        /// date; no operator, load number or machine user id when configured to fail; or an undefined operator (FR-013)</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            string what = ForwardingContext.Describe(telemetry, context);
            Load load = ForwardingContext.Load(telemetry, context).Telemetry.AsType<Load>();

            ForwardingContext.Require(load.UnloadingTime, nameof(Load.UnloadingTime), $"Load {load.LoadKey}");

            telemetry.Set(nameof(PartialLoad.LoadKey), load.LoadKey);
            telemetry.Set(nameof(PartialLoad.LoadNumber), load.LoadNumber);
            telemetry.Set(nameof(PartialLoad.DistanceFromLastUnloading), load.DistanceFromLastUnloading);
            telemetry.Set(nameof(PartialLoad.UnloadingTime), load.UnloadingTime.ToUniversalTime());
            telemetry.Set(nameof(PartialLoad.ForwardingCreationTime), ForwardingContext.CreationTime(context, what));

            if (load.OperatorKey != 0)
            {
                OperatorDefinition definition = ForwardingContext
                    .Definition<OperatorDefinition>(context, d => d.OperatorKey, what, nameof(Load.OperatorKey), load.OperatorKey)
                    .Telemetry.AsType<OperatorDefinition>();
                telemetry.Set(nameof(PartialLoad.OperatorKey), load.OperatorKey);
                telemetry.SetText(nameof(PartialLoad.OperatorBusinessName), definition.OperatorBusinessName);
                telemetry.SetText(nameof(PartialLoad.OperatorUserID), definition.OperatorUserID);
            }
            else
            {
                FailIfSet(options.OperatorMissing, $"{nameof(Load)} {load.LoadKey}", nameof(Load.OperatorKey), nameof(ForwardingOptions.OperatorMissing));
            }

            if (load.LoadNumber == 0)
            {
                FailIfSet(options.LoadNumberMissing, $"{nameof(Load)} {load.LoadKey}", nameof(Load.LoadNumber), nameof(ForwardingOptions.LoadNumberMissing));
            }

            // Not StanForDContext.MachineUserID, which always fails when it is missing
            Machine machine = StanForDContext.Machine(telemetry, context, what);

            if (string.IsNullOrEmpty(machine.MachineUserID))
            {
                FailIfSet(options.MachineUserIDMissing, nameof(Machine), nameof(Machine.MachineUserID), nameof(ForwardingOptions.MachineUserIDMissing));
            }

            telemetry.Set(nameof(PartialLoad.MachineKey), StanForDContext.MachineKey(telemetry, context, what));
            telemetry.SetText(nameof(PartialLoad.MachineUserID), machine.MachineUserID);
            telemetry.SetText(nameof(PartialLoad.MachineOwnerID), machine.MachineOwnerID);
            telemetry.SetText(nameof(PartialLoad.LoggingContractorBusinessID), machine.LoggingContractorBusinessID);

            if (ForwardingContext.Enclosing<ForwardedProduction>(telemetry, context) is { } root)
            {
                ForwardedProduction document = root.Telemetry.AsType<ForwardedProduction>();
                telemetry.SetText(nameof(PartialLoad.VolumeUnit), document.VolumeUnit);
                telemetry.SetText(nameof(PartialLoad.WeightUnit), document.WeightUnit);
            }

            next(telemetry);
        }

        /// <summary>
        /// Fails over a missing value StanForD requires, when its setting says so, naming the setting
        /// </summary>
        private static void FailIfSet(PolicyReaction reaction, string what, string element, string setting)
        {
            if (reaction == PolicyReaction.Fail)
            {
                throw new InvalidDataException(
                    $"{what} has no {element}, which StanForD requires. Set {nameof(ForwardingOptions)}.{setting} to warn or ignore to read it without one.");
            }
        }
    }

    /// <summary>
    /// A partial load's landing (FR-005) and, through it, its object and contract (FR-007)
    /// </summary>
    internal sealed class PartialLoadLandingPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No landing key, an undefined landing, or a landing with no object key
        /// or an undefined object (FR-013)</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            string what = ForwardingContext.Describe(telemetry, context);
            int locationKey = telemetry.Telemetry.AsType<PartialLoad>().LocationKey;
            ForwardingContext.Require(locationKey, nameof(PartialLoad.LocationKey), what);

            LocationDefinition location = ForwardingContext
                .Definition<LocationDefinition>(context, d => d.LocationKey, what, nameof(PartialLoad.LocationKey), locationKey)
                .Telemetry.AsType<LocationDefinition>();
            string landingOf = $"{nameof(LocationDefinition)} {locationKey}, the landing of {what},";
            ForwardingContext.Require(location.ObjectKey, nameof(LocationDefinition.ObjectKey), landingOf);

            telemetry.SetText(nameof(PartialLoad.LocationUserID), location.LocationUserID);
            telemetry.SetText(nameof(PartialLoad.LocationName), location.LocationName);
            telemetry.SetText(nameof(PartialLoad.LocationInfo), location.LocationInfo);
            telemetry.SetText(nameof(PartialLoad.RoadCondition), location.RoadCondition);
            telemetry.Set(nameof(PartialLoad.LocationLatitude), location.LocationLatitude);
            telemetry.Set(nameof(PartialLoad.LocationLongitude), location.LocationLongitude);
            telemetry.Set(nameof(PartialLoad.CoordinateReferenceSystem), location.CoordinateReferenceSystem);

            ObjectDefinition definition = StanForDContext.Object(telemetry, location.ObjectKey, context, landingOf);
            telemetry.SetText(nameof(PartialLoad.OperationalContractNumber), definition.ContractNumber);
            telemetry.Set(nameof(PartialLoad.ObjectKey), definition.ObjectKey);
            telemetry.SetText(nameof(PartialLoad.ObjectName), definition.ObjectName);
            telemetry.SetText(nameof(PartialLoad.ObjectUserID), definition.ObjectUserID);

            next(telemetry);
        }
    }

    /// <summary>
    /// A partial load's delivery, found by its key within the document, the only place the key is safe (FR-006)
    /// </summary>
    internal sealed class PartialLoadDeliveryPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No delivery key, or an undefined delivery (FR-013)</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            string what = ForwardingContext.Describe(telemetry, context);
            int deliveryKey = telemetry.Telemetry.AsType<PartialLoad>().DeliveryKey;
            ForwardingContext.Require(deliveryKey, nameof(PartialLoad.DeliveryKey), what);

            DeliveryDefinition delivery = ForwardingContext
                .Definition<DeliveryDefinition>(context, d => d.DeliveryKey, what, nameof(PartialLoad.DeliveryKey), deliveryKey)
                .Telemetry.AsType<DeliveryDefinition>();

            telemetry.SetText(nameof(PartialLoad.DeliveryInfo), delivery.DeliveryInfo);
            telemetry.SetText(nameof(PartialLoad.DeliveryDestination), delivery.DeliveryDestination);
            telemetry.SetText(nameof(PartialLoad.DeliveryName), delivery.DeliveryName);
            telemetry.SetText(nameof(PartialLoad.DeliveryUserID), delivery.DeliveryUserID);
            telemetry.SetText(nameof(PartialLoad.DeliveryVersion), delivery.DeliveryVersion);
            telemetry.Set(nameof(PartialLoad.DeliveryDensity), delivery.DeliveryDensity);
            telemetry.SetText(
                nameof(PartialLoad.DeliveryDensityCategory),
                string.IsNullOrEmpty(delivery.DeliveryDensityCategory) ? delivery.ForwardingVolumeCategory : delivery.DeliveryDensityCategory);
            telemetry.SetText(nameof(PartialLoad.DeliveryEstimationMethod), delivery.EstimationMethod);
            telemetry.SetText(nameof(PartialLoad.DeliveryEstimationUnit), delivery.EstimationUnit);

            next(telemetry);
        }
    }

    /// <summary>
    /// A partial load's <c>Id</c>, from the configured <see cref="MetricIdentification"/>. Runs last, so the
    /// identification sees every member (R47)
    /// </summary>
    internal sealed class PartialLoadMetricIdentificationPolicy(MetricIdentification identification) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Set(nameof(PartialLoad.Id), identification.PartialLoadId(telemetry.Telemetry.AsType<PartialLoad>()));
            next(telemetry);
        }
    }
}
