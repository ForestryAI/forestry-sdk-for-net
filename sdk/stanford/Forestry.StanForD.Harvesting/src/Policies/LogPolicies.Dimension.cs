using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A log's dimensions: its stem's key and dimensions (copied, since the stem completes after its logs), its
    /// machine's, and its product's and destination's (spec 003, FR-002). Its product key must refer to a definition
    /// earlier in the document. The stem's first log also gives the stem its <see cref="Stem.ButtLogLength"/>
    /// (ADX spec 003, research R3)
    /// </summary>
    internal sealed class LogDimensionPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No log key, no machine key, no machine user id, no enclosing stem, no object key
        /// on the stem, or a reference to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Log log = telemetry.Telemetry.AsType<Log>();
            ContextTelemetry stem = HarvestingContext.StemTelemetry(telemetry, context);
            int stemKey = stem.Telemetry.AsType<Stem>().StemKey;

            if (log.LogKey == 0)
            {
                throw new InvalidDataException($"A {nameof(Log)} of Stem {stemKey} cannot be identified: its {nameof(Log.LogKey)} is missing, empty or 0.");
            }

            string what = $"Log {log.LogKey} of Stem {stemKey}";
            string machineKey = StanForDContext.MachineKey(telemetry, context, what);
            string machineUserId = StanForDContext.MachineUserID(telemetry, context, what);

            StanForDContext.RequireDefinition<ProductDefinition>(telemetry, context, what, nameof(Log.ProductKey), log.ProductKey, definition => definition.ProductKey);

            telemetry.Set(nameof(Log.MachineKey), machineKey);
            telemetry.Set(nameof(Log.StemKey), stemKey);
            telemetry.SetText(nameof(Log.OperationalContractNumber), HarvestingContext.Contract(stem, context, what));
            telemetry.SetText(nameof(Log.MachineUserID), machineUserId);

            Dimensions.FromStem(stem, telemetry, context, what);

            // The butt log is the first of its stem, the lowest log key: StanForD writes the logs from the butt up.
            // Without a machine length it still decides, as 0, so a later log never stands in for it
            if (!stem.IsSet(nameof(Stem.ButtLogLength)))
            {
                stem.Set(nameof(Stem.ButtLogLength), log.MachineLength);
            }

            if (telemetry.IsSet(nameof(Log.ProductKey)))
            {
                ProductDefinition product = Dimensions.Definition<ProductDefinition>(context, d => d.ProductKey == log.ProductKey, what, nameof(Log.ProductKey), log.ProductKey);
                telemetry.SetText(nameof(Log.ProductName), product.ProductName);
                telemetry.SetText(nameof(Log.ProductInfo), product.ProductInfo);
                telemetry.SetText(nameof(Log.ProductVersion), product.ProductVersion);
                telemetry.SetText(nameof(Log.ProductUserID), product.ProductUserID);
                telemetry.SetText(nameof(Log.ProductDestinationBusinessName), product.ProductDestinationBusinessName);
                telemetry.SetText(nameof(Log.ProductDestinationBusinessID), product.ProductDestinationBusinessID);
            }

            next(telemetry);
        }
    }
}
