using System.IO.Pipelines;
using Forestry.Serialization.Converters;
using Forestry.Serialization.Observing;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.Serialization
{
    /// <summary>
    /// Options of one format for reading (e.g. <c>DeserializeXmlOptions</c>): deserializing calls each
    /// converter's <see cref="Converter{T}.Read"/>. Adds to what reading and writing share
    /// (<see cref="TelemetrySerializationOptions"/>: telemetry types, converters, definitions) the policies and
    /// settings of a deserialization. Once first used they are read-only (research R6; spec 004 R44)
    /// </summary>
    public abstract partial class DeserializeOptions : TelemetrySerializationOptions
    {
        /// <summary>
        /// Options of a format, for reading
        /// </summary>
        protected DeserializeOptions()
        {
        }

        #region Policies
        /// <summary>
        /// Policies added by the developer, as instances living as long as the options; they win over
        /// policy attributes for the same method and target (research R7, R19)
        /// </summary>
        public PolicyCollection Policies => _policies ??= new PolicyCollection(this);

        private PolicyCollection? _policies;
        #endregion

        #region Observers
        /// <summary>
        /// Factories of synchronous observers (the BCL's <see cref="IObserver{T}"/>): each is called once per
        /// deserialization, in list order, when its enumeration starts, and the observer it returns hears that
        /// deserialization (each telemetry before it is handed out, then completion or an error); null skips it
        /// (spec 006 research R69). Locked with the options
        /// </summary>
        /// <remarks>
        /// A factory usually returns a new observer per deserialization, since an observer keeps state for one
        /// document. Observers are of <see cref="Telemetry"/>; an observer filters by type itself.
        /// </remarks>
        public IList<Func<IObserver<Telemetry>?>> Observers => _observers ??= new OptionsObservableList<Func<IObserver<Telemetry>?>>(this);

        private OptionsObservableList<Func<IObserver<Telemetry>?>>? _observers;

        /// <summary>
        /// Factories of asynchronous observers (<see cref="IAsyncObserver{T}"/>), as <see cref="Observers"/>. Only an
        /// asynchronous deserialization (<c>DeserializeAsync</c>) can await them: a synchronous one refuses to start
        /// while this list is not empty. Locked with the options
        /// </summary>
        public IList<Func<IAsyncObserver<Telemetry>?>> AsyncObservers => _asyncObservers ??= new OptionsObservableList<Func<IAsyncObserver<Telemetry>?>>(this);

        private OptionsObservableList<Func<IAsyncObserver<Telemetry>?>>? _asyncObservers;

        /// <summary>
        /// Whether any observer factory was added, so a deserialization is wrapped to be observed (spec 006 R70)
        /// </summary>
        internal bool HasObserverFactories => _observers is { Count: > 0 } || _asyncObservers is { Count: > 0 };

        /// <summary>
        /// Whether any asynchronous observer factory was added, which a synchronous deserialization refuses (FR-006)
        /// </summary>
        internal bool HasAsyncObserverFactories => _asyncObservers is { Count: > 0 };
        #endregion

        #region Deserialization context
        /// <summary>
        /// Telemetries policies may keep in the deserialization context after their completion (spec 002 FR-011a,
        /// S1); open telemetries do not count. Going past it throws a
        /// <see cref="DeserializeContextLimitException"/>. Default 100; locked with the options
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Less than 0</exception>
        /// <exception cref="InvalidOperationException">The options are read-only</exception>
        public int MaxContextTelemetries
        {
            get => _maxContextTelemetries;
            set
            {
                ThrowingAssertNotReadOnly();
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _maxContextTelemetries = value;
            }
        }

        private int _maxContextTelemetries = DefaultMaxContextTelemetries;

        /// <summary>
        /// Default of <see cref="MaxContextTelemetries"/>: StanForD hpr documents keep about 16 telemetries (research R28)
        /// </summary>
        internal const int DefaultMaxContextTelemetries = 100;
        #endregion

        #region Format
        /// <summary>
        /// The format's synchronous telemetry enumerator over UTF-8 bytes (research R2)
        /// </summary>
        /// <param name="utf8"></param>
        /// <returns></returns>
        protected internal abstract FormatTelemetryEnumerator CreateTelemetryEnumerator(ReadOnlyMemory<byte> utf8);

        /// <summary>
        /// The format's asynchronous telemetry enumerator over the UTF-8 bytes of a pipe (research R2)
        /// </summary>
        /// <param name="utf8"></param>
        /// <param name="cancellationToken">Cancels a move waiting for bytes</param>
        /// <returns></returns>
        protected internal abstract FormatTelemetryAsyncEnumerator CreateTelemetryAsyncEnumerator(PipeReader utf8, CancellationToken cancellationToken);

        /// <summary>
        /// Whether the core skips a leading UTF-8 byte order mark before the format's reader sees the bytes
        /// (research R18). True by default, for a reader that does not handle one (e.g. JSON's); a format
        /// whose reader checks the mark itself (XML's, against the declared encoding) returns false
        /// </summary>
        protected internal virtual bool SkipsByteOrderMark => true;
        #endregion
    }
}
