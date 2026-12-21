using Forestry.Serialization;
using Forestry.Serialization.Reading;
using Forestry.StanForD.Diagnostics;

namespace Forestry.StanForD
{
    /// <summary>
    /// What a message package's policies look up in the deserialization context: the machine around a telemetry, its
    /// ids, and the common definitions kept earlier in the document
    /// </summary>
    /// <remarks>
    /// StanForD's production messages share the machine and the common definitions (object, species group, product,
    /// operator), so their lookups live here, where Forestry.StanForD.Harvesting, and Forwarding later, find them.
    /// Every lookup that fails throws <see cref="InvalidDataException"/>, naming the telemetry as the caller passes it
    /// in <c>what</c>, e.g. "Stem 619254".
    /// </remarks>
    public static class StanForDContext
    {
        /// <summary>
        /// The <see cref="StanForD.Machine"/> open around <paramref name="telemetry"/>
        /// </summary>
        /// <param name="telemetry">The telemetry the machine is open around</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Stem 619254"</param>
        /// <exception cref="InvalidDataException">The telemetry is not inside a machine</exception>
        public static Machine Machine(ContextTelemetry telemetry, DeserializeContext context, string what)
        {
            ArgumentNullException.ThrowIfNull(context);

            ContextTelemetry? machine = context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is Machine);

            if (machine is null)
            {
                throw new InvalidDataException($"{what} is not inside a {nameof(StanForD.Machine)}.");
            }

            return machine.Telemetry.AsType<Machine>();
        }

        /// <summary>
        /// The machine key of the <see cref="StanForD.Machine"/> open around <paramref name="telemetry"/>, as written:
        /// the start of every metric's identification
        /// </summary>
        /// <param name="telemetry">The telemetry the machine is open around</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Stem 619254"</param>
        /// <exception cref="InvalidDataException">No machine key is read before the telemetry, or it is empty</exception>
        public static string MachineKey(ContextTelemetry telemetry, DeserializeContext context, string what)
        {
            ArgumentNullException.ThrowIfNull(context);

            ContextTelemetry? machine = context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is Machine);

            if (machine is null || string.IsNullOrEmpty(machine.Telemetry.AsType<Machine>().MachineKey))
            {
                throw new InvalidDataException($"{what} cannot be identified: it has no {nameof(StanForD.Machine.MachineKey)}, since no Machine/{nameof(StanForD.Machine.MachineKey)} is read before it.");
            }

            return machine.Telemetry.AsType<Machine>().MachineKey;
        }

        /// <summary>
        /// The machine user id of the <see cref="StanForD.Machine"/> open around <paramref name="telemetry"/>
        /// </summary>
        /// <param name="telemetry">The telemetry the machine is open around</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Stem 619254"</param>
        /// <exception cref="InvalidDataException">No machine user id is read before the telemetry</exception>
        public static string MachineUserID(ContextTelemetry telemetry, DeserializeContext context, string what)
        {
            ArgumentNullException.ThrowIfNull(context);

            ContextTelemetry? machine = context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is Machine);

            if (machine is null || string.IsNullOrEmpty(machine.Telemetry.AsType<Machine>().MachineUserID))
            {
                throw new InvalidDataException($"{what} has no {nameof(StanForD.Machine.MachineUserID)}: no Machine/{nameof(StanForD.Machine.MachineUserID)} is read before it.");
            }

            return machine.Telemetry.AsType<Machine>().MachineUserID;
        }

        /// <summary>
        /// The <see cref="ObjectDefinition"/> with <paramref name="objectKey"/> kept earlier in the document
        /// </summary>
        /// <param name="telemetry">The telemetry referring to the object</param>
        /// <param name="objectKey">The object key it refers to</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Log 1 of Stem 619254"</param>
        /// <exception cref="InvalidDataException">No object with that key is kept before the telemetry</exception>
        public static ObjectDefinition Object(ContextTelemetry telemetry, int objectKey, DeserializeContext context, string what)
        {
            ArgumentNullException.ThrowIfNull(context);

            ContextTelemetry? definition = context.Telemetries<ObjectDefinition>()
                .FirstOrDefault(kept => !kept.IsOpen && kept.Telemetry.AsType<ObjectDefinition>().ObjectKey == objectKey);

            if (definition is null)
            {
                throw new InvalidDataException($"{what} refers to {nameof(ObjectDefinition.ObjectKey)} {objectKey}, but no {nameof(ObjectDefinition)} before it has that key.");
            }

            return definition.Telemetry.AsType<ObjectDefinition>();
        }

        /// <summary>
        /// Writes the warning <c>RequiredValueMissing</c> to the <c>Forestry-StanForD</c> event source, naming the machine
        /// and the element: for a message package whose setting for that element is <see cref="PolicyReaction.Warn"/>
        /// </summary>
        /// <param name="telemetry">The telemetry without the value, e.g. a forwarder's load</param>
        /// <param name="context"></param>
        /// <param name="element">The missing StanForD element, e.g. "OperatorKey"; never a value of the document</param>
        public static void WarnRequiredValueMissing(ContextTelemetry telemetry, DeserializeContext context, string element)
        {
            ArgumentNullException.ThrowIfNull(telemetry);
            ArgumentNullException.ThrowIfNull(context);

            Machine? machine = telemetry.Telemetry as Machine
                ?? context.Ancestors(telemetry).Select(ancestor => ancestor.Telemetry).OfType<Machine>().FirstOrDefault();
            string name = string.IsNullOrEmpty(machine?.MachineUserID) ? "the machine" : machine.MachineUserID;
            StanForDEventSource.Log.RequiredValueMissing(name, element);
        }

        /// <summary>
        /// Checks that a key set on <paramref name="telemetry"/> refers to a common definition kept earlier in the
        /// document; a key the document does not set is not checked
        /// </summary>
        /// <typeparam name="TDefinition">The common definition's telemetry type</typeparam>
        /// <param name="telemetry">The telemetry referring</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Stem 619254"</param>
        /// <param name="keyMember">The referring member, e.g. <c>nameof(Stem.ObjectKey)</c></param>
        /// <param name="value">The referring member's value</param>
        /// <param name="key">Reads a definition's key</param>
        /// <exception cref="InvalidDataException">No such definition is kept</exception>
        public static void RequireDefinition<TDefinition>(
            ContextTelemetry telemetry,
            DeserializeContext context,
            string what,
            string keyMember,
            int value,
            Func<TDefinition, int> key) where TDefinition : Telemetry
        {
            ArgumentNullException.ThrowIfNull(telemetry);
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(key);

            if (!telemetry.IsSet(keyMember))
            {
                return;
            }

            if (!context.Telemetries<TDefinition>().Any(definition => !definition.IsOpen && key(definition.Telemetry.AsType<TDefinition>()) == value))
            {
                throw new InvalidDataException($"{what} refers to {keyMember} {value}, but no {typeof(TDefinition).Name} before it has that key.");
            }
        }
    }
}
