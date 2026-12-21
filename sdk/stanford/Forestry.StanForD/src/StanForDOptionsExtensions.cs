using Forestry.Serialization.Xml;
using Forestry.StanForD.Policies;

namespace Forestry.StanForD
{
    /// <summary>
    /// Sets up XML deserialization options for what StanForD's production messages share
    /// </summary>
    public static class StanForDOptionsExtensions
    {
        /// <summary>
        /// Adds what every StanForD production message shares: the <see cref="Machine"/>, the common definitions
        /// (object, species group, operator, product) and their parts, and their policies. They are context-only
        /// telemetries: read so a message package's policies can copy their values onto its metrics, never enumerated.
        /// A message package calls this first, then adds its own telemetries and policies
        /// </summary>
        /// <param name="options">Options not used yet</param>
        /// <param name="configure">Changes the <see cref="StanForDOptions"/> defaults</param>
        /// <returns>The same options</returns>
        /// <exception cref="InvalidOperationException">The options have StanForD's telemetries already: one options
        /// object reads one message</exception>
        public static DeserializeXmlOptions AddStanForD(this DeserializeXmlOptions options, Action<StanForDOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            if (options.Telemetries.Contains(typeof(Machine)))
            {
                throw new InvalidOperationException(
                    $"StanForD is already added to these options. Use one {nameof(DeserializeXmlOptions)} object per message, " +
                    "e.g. one for Harvesting and another for Forwarding.");
            }

            StanForDOptions stanForD = new();
            configure?.Invoke(stanForD);

            options.Telemetries
                .Add<Machine>()
                .Add<ObjectDefinition>()
                .Add<SpeciesGroupDefinition>()
                .Add<OperatorDefinition>()
                .Add<ProductDefinition>()
                .Add<SubObject>()
                .Add<ContactInformation>()
                .Add<ClassifiedProductDefinition>()
                .Add<ProductDestination>()
                .Add<LoggingContractor>();

            options.Policies
                .Add<Machine>(new MachinePolicy())
                .Add<Machine>(new MachineKeyPolicy(stanForD.MachineKeyNotGuid))
                .Add<ObjectDefinition>(new CommonDefinitionPolicy<ObjectDefinition>(nameof(ObjectDefinition.ObjectKey)))
                .Add<ObjectDefinition>(new ObjectDefinitionPolicy(stanForD.ContractNumberMissing))
                .Add<SpeciesGroupDefinition>(new CommonDefinitionPolicy<SpeciesGroupDefinition>(nameof(SpeciesGroupDefinition.SpeciesGroupKey)))
                .Add<OperatorDefinition>(new CommonDefinitionPolicy<OperatorDefinition>(nameof(OperatorDefinition.OperatorKey)))
                .Add<ProductDefinition>(new CommonDefinitionPolicy<ProductDefinition>(nameof(ProductDefinition.ProductKey)))
                .Add<SubObject>(new SubObjectPolicy())
                .Add<ContactInformation>(new ContactInformationPolicy())
                .Add<ClassifiedProductDefinition>(new ClassifiedProductDefinitionPolicy())
                .Add<ProductDestination>(new ProductDestinationPolicy())
                .Add<LoggingContractor>(new LoggingContractorPolicy());

            return options;
        }
    }
}
