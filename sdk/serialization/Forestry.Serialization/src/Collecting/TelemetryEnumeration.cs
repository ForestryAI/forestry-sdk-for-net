using System.Diagnostics.CodeAnalysis;

namespace Forestry.Serialization
{
    /// <summary>
    /// State shared by every telemetry of one enumeration (one document), ended by the enumeration: completed when
    /// the source was read completely, abandoned on any other end (spec 006 research R68, R69). A telemetry acts
    /// like System.ClientModel's <c>PipelineMessage</c>, carrying state whoever handles it can read and add to, but
    /// this state lives as long as the enumeration (constitution C8). Serializing with collections keeps the
    /// document's collections here
    /// </summary>
    /// <remarks>
    /// Created by every deserialize enumeration and set on each telemetry it builds (<see cref="Telemetry.Enumeration"/>);
    /// for telemetries that did not come from one, begin one with <see cref="Begin"/> and <see cref="Attach"/> them.
    /// Not thread-safe: one enumeration, one consumer.
    /// </remarks>
    public sealed class TelemetryEnumeration : IDisposable, IAsyncDisposable
    {
        /// <summary>
        /// An enumeration for telemetries that did not come from a deserialize enumeration (built by hand, from another
        /// source, in tests); end it with <see cref="Complete"/> or <see cref="CompleteAsync"/>, or dispose it to
        /// abandon it
        /// </summary>
        /// <returns></returns>
        public static TelemetryEnumeration Begin() => throw new NotImplementedException();

        /// <summary>
        /// The enumeration's identity, a version 7 GUID, so enumerations sort by their start; collection factories use
        /// it to keep documents apart
        /// </summary>
        public Guid Id => throw new NotImplementedException();

        /// <summary>
        /// Running, completed or abandoned
        /// </summary>
        public TelemetryEnumerationState State => throw new NotImplementedException();

        /// <summary>
        /// Keep <paramref name="value"/> under <paramref name="key"/>, replacing any value kept there
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <exception cref="InvalidOperationException">The enumeration has ended</exception>
        public void Set<T>(EnumerationPropertyKey<T> key, T value) => throw new NotImplementedException();

        /// <summary>
        /// The value kept under <paramref name="key"/>, if any
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <returns>Whether a value is kept under the key</returns>
        public bool TryGetValue<T>(EnumerationPropertyKey<T> key, [MaybeNullWhen(false)] out T value) => throw new NotImplementedException();

        /// <summary>
        /// Make <paramref name="telemetry"/>, built by hand, part of this enumeration
        /// </summary>
        /// <param name="telemetry"></param>
        /// <exception cref="InvalidOperationException">The telemetry already has an enumeration, or this one has
        /// ended</exception>
        public void Attach(Telemetry telemetry) => throw new NotImplementedException();

        /// <summary>
        /// End the enumeration as a document read completely: its collections are sealed and handed on, through the
        /// handler's synchronous method. Does nothing once ended
        /// </summary>
        public void Complete() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Complete"/>, through the handler's asynchronous method
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask CompleteAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Abandon the enumeration unless it completed: its collections are deleted
        /// </summary>
        public void Dispose() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Dispose"/>, asynchronously
        /// </summary>
        /// <returns></returns>
        public ValueTask DisposeAsync() => throw new NotImplementedException();
    }
}
