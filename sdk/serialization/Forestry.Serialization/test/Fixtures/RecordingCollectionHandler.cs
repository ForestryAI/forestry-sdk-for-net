using System.Text;
using Forestry.Serialization.Collecting;

namespace Forestry.Serialization.Tests.Fixtures
{
    /// <summary>
    /// A collection read at hand-over: what the handler saw (spec 006 tasks.md T009)
    /// </summary>
    public sealed record RecordedCollection(
        TelemetryCollection Collection,
        TelemetryCollectionGroup Group,
        int Sequence,
        IReadOnlyList<Type> TelemetryTypes,
        long Count,
        long Size,
        string Text)
    {
        /// <summary>
        /// The collection's lines, in order
        /// </summary>
        public string[] Lines => Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// A document's set as the handler received it
    /// </summary>
    public sealed record RecordedSet(TelemetryCollectionSet Set, string Method, IReadOnlyList<RecordedCollection> Collections);

    /// <summary>
    /// What the recording handler does with a set after recording it
    /// </summary>
    public enum HandlerDecision
    {
        /// <summary>
        /// Keep every collection
        /// </summary>
        Keep,

        /// <summary>
        /// Delete every collection
        /// </summary>
        Delete,

        /// <summary>
        /// Neither keep nor delete
        /// </summary>
        Nothing
    }

    /// <summary>
    /// A handler recording each set it receives, with every collection's bytes read at hand-over, the order and
    /// which method was called; it can then keep, delete, delete the first collection and throw, or wait
    /// </summary>
    public sealed class RecordingCollectionHandler : TelemetryCollectionHandler
    {
        private readonly List<RecordedSet> _sets = [];

        /// <summary>
        /// Sets received, in order
        /// </summary>
        public IReadOnlyList<RecordedSet> Sets => _sets;

        /// <summary>
        /// What to do with each set after recording it; <see cref="HandlerDecision.Keep"/> by default
        /// </summary>
        public HandlerDecision Decision { get; init; } = HandlerDecision.Keep;

        /// <summary>
        /// Read each collection a second time, to check reading is repeatable (US3-2)
        /// </summary>
        public bool ReadTwice { get; init; }

        /// <summary>
        /// The second reads, when <see cref="ReadTwice"/>
        /// </summary>
        public List<string> SecondReads { get; } = [];

        /// <summary>
        /// Thrown after recording (and, when set, after deleting the first collection)
        /// </summary>
        public Exception? Throw { get; init; }

        /// <summary>
        /// Delete the first collection before throwing (US3-4)
        /// </summary>
        public bool DeleteFirstBeforeThrowing { get; init; }

        /// <summary>
        /// Awaited by <see cref="HandleAsync"/> before returning (US3-5)
        /// </summary>
        public Task? WaitFor { get; init; }

        public override void Handle(TelemetryCollectionSet collections)
        {
            Record(collections, nameof(Handle));
            Decide(collections);
        }

        public override async ValueTask HandleAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken)
        {
            Record(collections, nameof(HandleAsync));

            if (WaitFor is not null)
            {
                await WaitFor.ConfigureAwait(false);
            }

            Decide(collections);
        }

        private void Record(TelemetryCollectionSet collections, string method)
        {
            List<RecordedCollection> recorded = [];

            foreach (TelemetryCollection collection in collections)
            {
                recorded.Add(new RecordedCollection(
                    collection,
                    collection.Group,
                    collection.Sequence,
                    collection.TelemetryTypes,
                    collection.Count,
                    collection.Size,
                    ReadAll(collection)));

                if (ReadTwice)
                {
                    SecondReads.Add(ReadAll(collection));
                }
            }

            _sets.Add(new RecordedSet(collections, method, recorded));
        }

        private void Decide(TelemetryCollectionSet collections)
        {
            if (Throw is not null)
            {
                if (DeleteFirstBeforeThrowing)
                {
                    collections.First().Delete();
                }

                throw Throw;
            }

            switch (Decision)
            {
                case HandlerDecision.Keep:
                    collections.KeepAll();
                    break;
                case HandlerDecision.Delete:
                    collections.DeleteAll();
                    break;
            }
        }

        /// <summary>
        /// A collection's bytes as UTF-8 text
        /// </summary>
        public static string ReadAll(TelemetryCollection collection)
        {
            using Stream stream = collection.OpenRead();
            using StreamReader reader = new(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }
}
