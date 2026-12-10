using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;
using Forestry.StanForD.Diagnostics;

namespace Forestry.StanForD.Policies {
    /// <summary>
    /// An object without a contract number, which StanForD allows and the Swedish market requires, reacts as
    /// <see cref="StanForDOptions.ContractNumberMissing"/> says (R29, FR-022); once per object and document
    /// </summary>
    /// <param name="reaction">What an object without a contract number does</param>
    internal sealed class ObjectDefinitionPolicy(PolicyReaction reaction) : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">The object has no contract number and the reaction is to fail</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            ArgumentNullException.ThrowIfNull(telemetry);
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            ObjectDefinition definition = telemetry.Telemetry.AsType<ObjectDefinition>();

            if (string.IsNullOrEmpty(definition.ContractNumber))
            {
                switch (reaction)
                {
                    case PolicyReaction.Fail:
                        throw new InvalidDataException(
                            $"{nameof(ObjectDefinition)} {definition.ObjectKey} has no {nameof(ObjectDefinition.ContractNumber)}. Set {nameof(StanForDOptions)}.{nameof(StanForDOptions.ContractNumberMissing)} to warn or ignore to read it without one.");
                    case PolicyReaction.Warn:
                        Machine? machine = context.Ancestors(telemetry).Select(ancestor => ancestor.Telemetry).OfType<Machine>().FirstOrDefault();
                        string name = string.IsNullOrEmpty(machine?.MachineUserID) ? "the machine" : machine.MachineUserID;
                        StanForDEventSource.Log.ContractNumberMissing(name, definition.ObjectKey);
                        break;
                }
            }

            next(telemetry);
        }
    }
}
