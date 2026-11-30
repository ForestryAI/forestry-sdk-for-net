using System.ClientModel.Primitives;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// A pipeline policy appending its name to a shared record each time it runs, then passing the
    /// message on (Core spec 001, tasks T007)
    /// </summary>
    public sealed class RecordingPolicy(string name, List<string> record) : PipelinePolicy
    {
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            Add();
            ProcessNext(message, pipeline, currentIndex);
        }

        public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            Add();
            await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        }

        private void Add()
        {
            lock (record)
            {
                record.Add(name);
            }
        }
    }
}
