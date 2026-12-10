using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;
using Forestry.Serialization.Xml;

namespace Forestry.StanForD.Tests.Fixtures
{
    /// <summary>
    /// The handwritten fragments in <c>test/Fragments/</c>, read with <see cref="StanForDOptionsExtensions.AddStanForD"/>
    /// alone (R35)
    /// </summary>
    public static class StanForDFragment
    {
        /// <summary>
        /// A machine, object 283 with a contract number, object 284 without one
        /// </summary>
        public const string MachineAndObject = "MachineAndObject.xml";

        /// <summary>
        /// The fragments' machine key
        /// </summary>
        public const string MachineKey = "6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7";

        /// <summary>
        /// A fragment's text
        /// </summary>
        public static string Read(string name) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fragments", name));

        /// <summary>
        /// The fragment with another machine key
        /// </summary>
        public static string WithMachineKey(string xml, string key) =>
            xml.Replace($"<MachineKey>{MachineKey}</MachineKey>", $"<MachineKey>{key}</MachineKey>", StringComparison.Ordinal);

        /// <summary>
        /// Deserializes <paramref name="xml"/> with <c>AddStanForD</c> alone, to its end; returns the machines as they
        /// completed (the machine never comes out, so a policy of the test's own keeps it)
        /// </summary>
        public static List<Machine> Deserialize(string xml, Action<StanForDOptions>? configure = null)
        {
            List<Machine> machines = [];
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddStanForD(configure);
            options.Policies.Add<Machine>(new KeepingMachines(machines));

            _ = TelemetrySerialization.Deserialize(xml, options).ToList();
            return machines;
        }

        /// <summary>
        /// Keeps every machine that completes
        /// </summary>
        private sealed class KeepingMachines(List<Machine> machines) : EnumerationPolicy
        {
            public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
            {
                machines.Add(telemetry.Telemetry.AsType<Machine>());
                next(telemetry);
            }
        }
    }
}
