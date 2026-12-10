using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;
using Forestry.StanForD.Diagnostics;

namespace Forestry.StanForD.Policies {
    /// <summary>
    /// Checks, by parsing, that a machine's <c>MachineKey</c> is a GUID, as StanForD asks, and reacts as
    /// <see cref="StanForDOptions.MachineKeyNotGuid"/> says; the key is kept as written whatever it says (R28, FR-018)
    /// </summary>
    /// <remarks>
    /// The check names the machine by its user id, which a document may write after the key, so it runs once both are
    /// set, or when the machine completes without a user id ("the machine"). Once per machine and document.
    /// </remarks>
    /// <param name="reaction">What a key that is not a GUID does</param>
    internal sealed class MachineKeyPolicy(PolicyReaction reaction) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Set<T>(ContextTelemetry telemetry, PropertyDefinition<T> property, T value, DeserializeContext context, Action<ContextTelemetry, T> next)
        {
            ArgumentNullException.ThrowIfNull(telemetry);
            ArgumentNullException.ThrowIfNull(property);
            ArgumentNullException.ThrowIfNull(next);

            next(telemetry, value);

            bool key = property.Name == nameof(Machine.MachineKey);
            bool userId = property.Name == nameof(Machine.MachineUserID);

            if ((key && telemetry.IsSet(nameof(Machine.MachineUserID))) || (userId && telemetry.IsSet(nameof(Machine.MachineKey))))
            {
                Check(telemetry.Telemetry.AsType<Machine>());
            }
        }

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            ArgumentNullException.ThrowIfNull(telemetry);
            ArgumentNullException.ThrowIfNull(next);

            if (telemetry.IsSet(nameof(Machine.MachineKey)) && !telemetry.IsSet(nameof(Machine.MachineUserID)))
            {
                Check(telemetry.Telemetry.AsType<Machine>());
            }

            next(telemetry);
        }

        /// <summary>
        /// Reacts to a set key that does not parse as a GUID; an empty key is left to the metrics, which cannot be
        /// identified without one (FR-006)
        /// </summary>
        /// <exception cref="InvalidDataException">The key is not a GUID and the reaction is to fail</exception>
        private void Check(Machine machine)
        {
            if (string.IsNullOrEmpty(machine.MachineKey) || Guid.TryParse(machine.MachineKey, out _))
            {
                return;
            }

            string name = string.IsNullOrEmpty(machine.MachineUserID) ? "the machine" : machine.MachineUserID;

            switch (reaction)
            {
                case PolicyReaction.Fail:
                    throw new InvalidDataException(
                        $"The {nameof(Machine.MachineKey)} of {name} is not a GUID, as StanForD asks. Set {nameof(StanForDOptions)}.{nameof(StanForDOptions.MachineKeyNotGuid)} to warn or ignore to read it as written.");
                case PolicyReaction.Warn:
                    StanForDEventSource.Log.MachineKeyNotGuid(name);
                    break;
            }
        }
    }
}
