using Forestry.Serialization;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// What the Forwarding policies look up in the deserialization context, beyond <see cref="StanForDContext"/>
    /// </summary>
    internal static class ForwardingContext
    {
        /// <summary>
        /// The telemetry open around <paramref name="telemetry"/> of type <typeparamref name="TTelemetry"/>, if any
        /// </summary>
        public static ContextTelemetry? Enclosing<TTelemetry>(ContextTelemetry telemetry, DeserializeContext context) where TTelemetry : Telemetry =>
            context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is TTelemetry);

        /// <summary>
        /// The <see cref="Load"/> open around a partial load, as a context telemetry (to ask what the document set)
        /// </summary>
        /// <exception cref="InvalidDataException">The partial load is not inside a load with a load key</exception>
        public static ContextTelemetry Load(ContextTelemetry partialLoad, DeserializeContext context)
        {
            ContextTelemetry? load = Enclosing<Load>(partialLoad, context);

            if (load is null)
            {
                throw new InvalidDataException($"A {nameof(PartialLoad)} cannot be identified: it is not inside a {nameof(Forwarding.Load)}.");
            }

            if (load.Telemetry.AsType<Load>().LoadKey == 0)
            {
                throw new InvalidDataException($"A {nameof(PartialLoad)} cannot be identified: its {nameof(Forwarding.Load)} has no {nameof(Forwarding.Load.LoadKey)}.");
            }

            return load;
        }

        /// <summary>
        /// The partial load, as named in an error, e.g. "PartialLoad 1 of Load 4798"
        /// </summary>
        /// <exception cref="InvalidDataException">The partial load or its load has no key</exception>
        public static string Describe(ContextTelemetry partialLoad, DeserializeContext context)
        {
            long loadKey = Load(partialLoad, context).Telemetry.AsType<Load>().LoadKey;

            int partialLoadKey = partialLoad.Telemetry.AsType<PartialLoad>().PartialLoadKey;

            if (partialLoadKey == 0)
            {
                throw new InvalidDataException($"A {nameof(PartialLoad)} of Load {loadKey} cannot be identified: it has no {nameof(PartialLoad.PartialLoadKey)}.");
            }

            return $"{nameof(PartialLoad)} {partialLoadKey} of Load {loadKey}";
        }

        /// <summary>
        /// Fails when the document has no key or time a partial load cannot do without. An empty element is read as 0, or
        /// the year 1, so those count as missing: no machine in the samples writes a key of 0 (R53)
        /// </summary>
        /// <param name="value">The key or time</param>
        /// <param name="member">The member, named as StanForD's element</param>
        /// <param name="what">The telemetry, as named in an error</param>
        /// <exception cref="InvalidDataException">The document has none</exception>
        public static void Require<TValue>(TValue value, string member, string what) where TValue : struct, IEquatable<TValue>
        {
            if (value.Equals(default))
            {
                throw new InvalidDataException($"{what} has no {member}.");
            }
        }

        /// <summary>
        /// Fails over a missing value StanForD requires, when its setting says so, naming the setting
        /// </summary>
        public static void FailIfSet(PolicyReaction reaction, string what, string element, string setting)
        {
            if (reaction == PolicyReaction.Fail)
            {
                throw new InvalidDataException(
                    $"{what} has no {element}, which StanForD requires. Set {nameof(ForwardingOptions)}.{setting} to warn or ignore to read it without one.");
            }
        }

        /// <summary>
        /// The machine open around a metric. Not <c>StanForDContext.MachineUserID</c>, which always fails without a user id
        /// </summary>
        /// <param name="metric"></param>
        /// <param name="context"></param>
        /// <param name="what">The metric, as named in an error</param>
        /// <param name="options">What a machine without a user id does</param>
        /// <exception cref="InvalidDataException">No machine, or no user id when configured to fail</exception>
        public static Machine Machine(ContextTelemetry metric, DeserializeContext context, string what, ForwardingOptions options)
        {
            Machine machine = StanForDContext.Machine(metric, context, what);

            if (string.IsNullOrEmpty(machine.MachineUserID))
            {
                FailIfSet(options.MachineUserIDMissing, nameof(StanForD.Machine), nameof(StanForD.Machine.MachineUserID), nameof(ForwardingOptions.MachineUserIDMissing));
            }

            return machine;
        }

        /// <summary>
        /// Sets a text, empty when the document has none. An empty element, e.g. <c>&lt;MachineOwnerID&gt;&lt;/MachineOwnerID&gt;</c>,
        /// is read as <c>null</c>, as StanForD means it; a metric's text is never <c>null</c> (R42)
        /// </summary>
        /// <param name="telemetry">The metric</param>
        /// <param name="member">The text member to set</param>
        /// <param name="value">The text, as written, or <c>null</c></param>
        public static void SetText(this ContextTelemetry telemetry, string member, string? value) =>
            telemetry.Set(member, value ?? string.Empty);

        /// <summary>
        /// The kept definition with <paramref name="value"/> as its key, as a context telemetry
        /// </summary>
        /// <param name="context"></param>
        /// <param name="key">Reads a definition's key</param>
        /// <param name="what">The telemetry referring, as named in an error</param>
        /// <param name="keyMember">The referring member</param>
        /// <param name="value">The referring member's value</param>
        /// <exception cref="InvalidDataException">No such definition is kept (FR-013)</exception>
        public static ContextTelemetry Definition<TDefinition>(DeserializeContext context, Func<TDefinition, int> key, string what, string keyMember, int value)
            where TDefinition : Telemetry =>
            context.Telemetries<TDefinition>()
                .FirstOrDefault(kept => !kept.IsOpen && key(kept.Telemetry.AsType<TDefinition>()) == value)
                ?? throw new InvalidDataException($"{what} refers to {keyMember} {value}, but no {typeof(TDefinition).Name} before it has that key.");

        /// <summary>
        /// When the machine created the document, in UTC, from the kept header
        /// </summary>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error</param>
        /// <exception cref="InvalidDataException">No header creation date is read before the telemetry (FR-013)</exception>
        public static DateTimeOffset CreationTime(DeserializeContext context, string what)
        {
            ContextTelemetry? header = context.Telemetries<ForwardedProductionHeader>().FirstOrDefault();

            if (header is null || header.Telemetry.AsType<ForwardedProductionHeader>().CreationDate == default)
            {
                throw new InvalidDataException($"{what} has no creation time: no {nameof(ForwardedProductionHeader)}/{nameof(ForwardedProductionHeader.CreationDate)} is read before it.");
            }

            return header.Telemetry.AsType<ForwardedProductionHeader>().CreationDate.ToUniversalTime();
        }
    }
}
