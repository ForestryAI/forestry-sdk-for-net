using System.Runtime.CompilerServices;

namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Where a <see cref="TelemetryCollectionGroupKey{TTelemetry}"/> writes one telemetry's key (spec 006 research R72):
    /// a reused buffer, through an interpolated string, invariant culture, with no string built per telemetry. One
    /// writer per thread, reused for every telemetry; created by the key, never by a developer
    /// </summary>
    /// <remarks>
    /// A class rather than a <c>ref struct</c>: a <c>ref struct</c> writer passed into its own interpolated string
    /// handler breaks C#'s ref-safety rules (CS8350), found when the shape was tried (2026-12-01).
    /// </remarks>
    public sealed class TelemetryCollectionGroupKeyWriter
    {
        internal TelemetryCollectionGroupKeyWriter() => throw new NotImplementedException();

        /// <summary>
        /// Write the key, e.g. <c>key.Write($"{stem.HarvestingCreationTime:yyyy-MM}/{stem.OperationalContractNumber}")</c>;
        /// each hole's value formats itself into the buffer, and the hole is recorded with its format
        /// </summary>
        /// <param name="text">The interpolated string; written as the compiler builds it</param>
        public void Write([InterpolatedStringHandlerArgument("")] ref TelemetryCollectionGroupKeyHandler text) => throw new NotImplementedException();
    }

    /// <summary>
    /// The interpolated string handler of <see cref="TelemetryCollectionGroupKeyWriter.Write"/>: literals and values
    /// formatted into the writer's buffer (values through <see cref="ISpanFormattable"/>, invariant culture), each hole
    /// recorded in order. Not for direct use
    /// </summary>
    [InterpolatedStringHandler]
    public ref struct TelemetryCollectionGroupKeyHandler
    {
        /// <summary>
        /// A handler over <paramref name="key"/>'s buffer
        /// </summary>
        /// <param name="literalLength">Characters in the literals</param>
        /// <param name="formattedCount">Number of holes</param>
        /// <param name="key">The writer the key goes to</param>
        public TelemetryCollectionGroupKeyHandler(int literalLength, int formattedCount, TelemetryCollectionGroupKeyWriter key) =>
            throw new NotImplementedException();

        /// <summary>
        /// Write a literal part
        /// </summary>
        /// <param name="value"></param>
        public void AppendLiteral(string value) => throw new NotImplementedException();

        /// <summary>
        /// Write a hole's value with its format
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="value"></param>
        /// <param name="format"></param>
        public void AppendFormatted<T>(T value, string? format = null) => throw new NotImplementedException();

        /// <summary>
        /// Write a hole's text as is
        /// </summary>
        /// <param name="value"></param>
        public void AppendFormatted(ReadOnlySpan<char> value) => throw new NotImplementedException();

        /// <summary>
        /// Write a hole's text as is
        /// </summary>
        /// <param name="value"></param>
        public void AppendFormatted(string? value) => throw new NotImplementedException();
    }
}
