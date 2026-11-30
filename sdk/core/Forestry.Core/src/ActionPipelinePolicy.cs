using System.ClientModel.Primitives;

namespace Forestry.Core
{
    /// <summary>
    /// A pipeline policy made from a delegate: it runs the action on the message, then passes the message on.
    /// For simple cases, such as setting a header or a query parameter, without writing a policy class.
    /// </summary>
    /// <remarks>
    /// <para>
    /// System.ClientModel has no policy from a delegate; the OpenAI .NET SDK writes its own
    /// (<c>GenericActionPipelinePolicy</c>) for its custom headers.
    /// </para>
    /// <para>
    /// The action runs the same way on the synchronous and asynchronous paths. An exception from the action
    /// ends the call with that exception, unchanged. An action cannot stop the pipeline: a policy that must
    /// stop it, or do asynchronous work, is written as a class deriving from <see cref="PipelinePolicy"/>.
    /// </para>
    /// </remarks>
    public sealed class ActionPipelinePolicy : PipelinePolicy
    {
        private readonly Action<PipelineMessage> _action;

        /// <summary>
        /// Creates a policy running <paramref name="action"/> on every message it sees
        /// </summary>
        /// <param name="action">What to do with the message before passing it on</param>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null</exception>
        public ActionPipelinePolicy(Action<PipelineMessage> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            _action = action;
        }

        /// <summary>
        /// Runs the action, then the rest of the pipeline
        /// </summary>
        /// <param name="message">The message in the pipeline</param>
        /// <param name="pipeline">The pipeline's policies</param>
        /// <param name="currentIndex">This policy's place in <paramref name="pipeline"/></param>
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            _action(message);
            ProcessNext(message, pipeline, currentIndex);
        }

        /// <summary>
        /// Runs the action, then the rest of the pipeline
        /// </summary>
        /// <param name="message">The message in the pipeline</param>
        /// <param name="pipeline">The pipeline's policies</param>
        /// <param name="currentIndex">This policy's place in <paramref name="pipeline"/></param>
        /// <returns>A task completing when the rest of the pipeline has run</returns>
        public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            _action(message);
            return ProcessNextAsync(message, pipeline, currentIndex);
        }
    }
}
