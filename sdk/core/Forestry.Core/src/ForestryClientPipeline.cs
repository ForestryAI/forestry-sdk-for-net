using System.ClientModel.Primitives;
using System.Reflection;

namespace Forestry.Core
{
    /// <summary>
    /// Creates System.ClientModel's <see cref="ClientPipeline"/> with Forestry's defaults: a retry policy that
    /// waits between tries, and a <c>User-Agent</c> naming the client.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The client user's options are never changed: Forestry works on a copy (<see cref="ClientPipelineOptions.Clone"/>),
    /// as System.ClientModel asks of clients, so options already used by another pipeline can be used again.
    /// </para>
    /// <para>
    /// When the options set no retry policy, the copy gets a <see cref="ForestryRetryPolicy"/>. This works around
    /// <see href="https://github.com/Azure/azure-sdk-for-net/issues/64378">Azure/azure-sdk-for-net#64378</see>:
    /// System.ClientModel's <c>ClientRetryPolicy.Default</c> is built before its default delay is set, so it
    /// retries without waiting. The workaround goes once a fixed System.ClientModel is referenced; a test in
    /// Forestry.Core shows the gap and fails when it is fixed.
    /// </para>
    /// <para>
    /// System.ClientModel's <see cref="UserAgentPolicy"/> with the client's assembly runs first per call, so a
    /// request says which Forestry client sent it, e.g. <c>Forestry.Adx/1.0.0 (.NET 10.0.0; Microsoft Windows 10.0.26300)</c>.
    /// </para>
    /// </remarks>
    public static class ForestryClientPipeline
    {
        /// <summary>
        /// Creates a pipeline with Forestry's defaults
        /// </summary>
        /// <param name="options">The client user's options; never changed</param>
        /// <param name="clientAssembly">The client's assembly, named in the <c>User-Agent</c> with its version</param>
        /// <param name="applicationId">The application's id, first in the <c>User-Agent</c>; at most 24 characters</param>
        /// <returns>System.ClientModel's pipeline</returns>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="clientAssembly"/> is null</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="applicationId"/> is longer than 24 characters</exception>
        public static ClientPipeline Create(
            ClientPipelineOptions options,
            Assembly clientAssembly,
            string? applicationId = null
        ) => Create(options, clientAssembly, applicationId, default, default, default);

        /// <summary>
        /// Creates a pipeline with Forestry's defaults and the client's own pipeline policies
        /// </summary>
        /// <param name="options">The client user's options; never changed</param>
        /// <param name="clientAssembly">The client's assembly, named in the <c>User-Agent</c> with its version</param>
        /// <param name="applicationId">The application's id, first in the <c>User-Agent</c>; at most 24 characters</param>
        /// <param name="perCallPolicies">The client's policies run once per call, after the <c>User-Agent</c> is set</param>
        /// <param name="perTryPolicies">The client's policies run on every try</param>
        /// <param name="beforeTransportPolicies">The client's policies run right before the transport on every try</param>
        /// <returns>System.ClientModel's pipeline</returns>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="clientAssembly"/> is null</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="applicationId"/> is longer than 24 characters</exception>
        public static ClientPipeline Create(
            ClientPipelineOptions options,
            Assembly clientAssembly,
            string? applicationId,
            ReadOnlySpan<PipelinePolicy> perCallPolicies,
            ReadOnlySpan<PipelinePolicy> perTryPolicies,
            ReadOnlySpan<PipelinePolicy> beforeTransportPolicies
        )
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(clientAssembly);

            ClientPipelineOptions copy = options.Clone();
            copy.RetryPolicy ??= new ForestryRetryPolicy();

            PipelinePolicy[] perCall = new PipelinePolicy[perCallPolicies.Length + 1];
            perCall[0] = new UserAgentPolicy(clientAssembly, applicationId);
            perCallPolicies.CopyTo(perCall.AsSpan(1));

            return ClientPipeline.Create(copy, perCall, perTryPolicies, beforeTransportPolicies);
        }
    }
}
