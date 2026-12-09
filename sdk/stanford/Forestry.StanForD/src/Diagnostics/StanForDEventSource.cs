using System.Diagnostics.Tracing;

namespace Forestry.StanForD.Diagnostics
{
    /// <summary>
    /// The StanForD packages' diagnostic events, in one source for every message package: warnings a client's logging
    /// can listen to with an <see cref="EventListener"/> or <c>dotnet-trace</c>
    /// </summary>
    /// <remarks>
    /// A payload names the machine by its user id and an object by its key: never the machine key, the contract number
    /// or any other value of the document.
    /// </remarks>
    [EventSource(Name = "Forestry-StanForD")]
    internal sealed class StanForDEventSource : EventSource
    {
        /// <summary>
        /// The one instance
        /// </summary>
        public static readonly StanForDEventSource Log = new();

        private StanForDEventSource()
        {
        }

        /// <summary>
        /// A machine key does not parse as a GUID, and the setting is to warn
        /// </summary>
        /// <param name="machine">The machine's user id, or "the machine" when it is not read yet</param>
        [Event(1, Level = EventLevel.Warning)]
        public void MachineKeyNotGuid(string machine) => WriteEvent(1, machine);

        /// <summary>
        /// An object has no contract number, and the setting is to warn
        /// </summary>
        /// <param name="machine">The machine's user id, or "the machine" when it is not read yet</param>
        /// <param name="objectKey">The object's key</param>
        [Event(2, Level = EventLevel.Warning)]
        public void ContractNumberMissing(string machine, int objectKey) => WriteEvent(2, machine, objectKey);
    }
}
