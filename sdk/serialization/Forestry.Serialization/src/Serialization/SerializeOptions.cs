using System.Collections.Frozen;
using Forestry.Serialization.Collecting;
using Forestry.Serialization.Converters;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Writing;

namespace Forestry.Serialization
{
    /// <summary>
    /// Options of one format for writing (e.g. JSON Lines): serializing calls each converter's
    /// <see cref="Converter{T}.Write"/>, through the format's <see cref="TelemetryWriter"/>. Shares with
    /// <see cref="DeserializeOptions"/> what reading and writing have in common
    /// (<see cref="TelemetrySerializationOptions"/>: telemetry types, converters, definitions). Once first used
    /// they are read-only (spec 004 research R44, R49)
    /// </summary>
    public abstract class SerializeOptions : TelemetrySerializationOptions
    {
        /// <summary>
        /// Options of a format, for writing
        /// </summary>
        protected SerializeOptions()
        {
        }

        /// <summary>
        /// The collection settings used when a collection writer is created without its own; a format can set
        /// its own default here. <see cref="TelemetryCollectionLimits.Default"/> until set; locked with the
        /// options (spec 004 FR-026)
        /// </summary>
        /// <exception cref="InvalidOperationException">The options are read-only</exception>
        public TelemetryCollectionLimits DefaultCollectionLimits
        {
            get => _defaultCollectionLimits;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                ThrowingAssertNotReadOnly();
                _defaultCollectionLimits = value;
            }
        }

        private TelemetryCollectionLimits _defaultCollectionLimits = TelemetryCollectionLimits.Default;

        /// <summary>
        /// Collections switched on: telemetries serialized without an output go into collections, ended with their
        /// enumeration (spec 006 research R71). Null (default) for collections off; locked with the options
        /// </summary>
        /// <exception cref="InvalidOperationException">The options are read-only</exception>
        public CollectingOptions? Collecting
        {
            get => throw new NotImplementedException();
            set => throw new NotImplementedException();
        }

        /// <summary>
        /// The format's grouping when <see cref="CollectingOptions.Grouping"/> is not set:
        /// <see cref="TelemetryCollectionGrouping.Any"/>, or <see cref="TelemetryCollectionGrouping.FromType"/> when
        /// <see cref="RequiresSingleTelemetryType"/> (spec 006 research R76)
        /// </summary>
        protected virtual TelemetryCollectionGrouping DefaultGrouping => throw new NotImplementedException();

        /// <summary>
        /// Whether the format requires each collection to hold a single, exact telemetry type, because it has one
        /// schema per output (e.g. Parquet). The default grouping then becomes
        /// <see cref="TelemetryCollectionGrouping.FromType"/>, and a group accepting other than exactly one type is
        /// refused before its first collection is created. False by default (spec 006 research R76)
        /// </summary>
        protected virtual bool RequiresSingleTelemetryType => false;

        /// <summary>
        /// The collection stream a collection's telemetries are written through, over its
        /// <paramref name="buffer"/>; a format may add its own layer (e.g. compression) or read the
        /// <paramref name="group"/> (e.g. Parquet's schema). By default a plain <see cref="TelemetryCollectionStream"/>
        /// </summary>
        /// <param name="buffer">The collection's buffer, from its factory</param>
        /// <param name="group">The collection's group</param>
        /// <param name="limits">The collection's limits</param>
        /// <returns></returns>
        protected virtual TelemetryCollectionStream CreateCollectionStream(Stream buffer, TelemetryCollectionGroup group, TelemetryCollectionLimits limits) =>
            throw new NotImplementedException();

        /// <summary>
        /// How the format's collections are written: content type, extension, content encoding. By default
        /// <c>application/octet-stream</c>, no extension, no encoding
        /// </summary>
        protected virtual TelemetryCollectionFormat CollectionFormat => throw new NotImplementedException();

        /// <summary>
        /// The format's writer: how a telemetry is framed and how each value is represented. Called once per
        /// serialize call, since a writer keeps state between the telemetries of a call (e.g. whether a member
        /// was written). Protected, so a format package needs no access to the core's internals (research R49)
        /// </summary>
        /// <returns></returns>
        protected abstract TelemetryWriter CreateWriter();

        /// <summary>
        /// A new writer for one serialize call
        /// </summary>
        /// <returns></returns>
        internal TelemetryWriter CreateWriterForCall() => CreateWriter() ?? throw new InvalidOperationException(Formatting.Format(Formatting.NoTelemetryWriter, GetType().FullName));

        /// <summary>
        /// Refuse, when the options lock, any member that cannot be written: a converter that only reads, or a
        /// property without a getter; one exception per telemetry type, before any byte is written (FR-008, S1)
        /// </summary>
        /// <param name="typeDefinitions"></param>
        private protected override void OnDefinitionsBuilt(FrozenDictionary<Type, TypeDefinition> typeDefinitions)
        {
            foreach ((Type type, TypeDefinition definition) in typeDefinitions)
            {
                List<string>? failures = null;

                foreach (PropertyDefinition property in definition.Properties)
                {
                    if (!property.CanGet)
                    {
                        (failures ??= []).Add(Formatting.Format(Formatting.MemberNotReadable, property.Name));
                    }
                    else if (!property.ResolvedConverter.CanWrite)
                    {
                        (failures ??= []).Add(Formatting.Format(
                            Formatting.MemberConverterCannotWrite,
                            property.Name,
                            Throwing.DisplayName(property.MemberType),
                            Throwing.DisplayName(property.ResolvedConverter.GetType())));
                    }
                }

                if (failures is not null)
                {
                    Throwing.WhenTelemetryTypeCannotBeWritten(type, failures);
                }
            }
        }
    }
}
