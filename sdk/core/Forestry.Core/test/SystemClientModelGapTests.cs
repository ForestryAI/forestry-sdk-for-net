using System.ClientModel.Primitives;
using System.Diagnostics;
using Forestry.Core.Tests.Fixtures;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// Gaps in System.ClientModel itself that Forestry.Core works around (constitution C2). Each test shows
    /// the gap and fails once System.ClientModel fixes it, so the workaround is removed.
    /// </summary>
    public class SystemClientModelGapTests
    {
        /// <summary>
        /// Azure/azure-sdk-for-net#64378: <c>ClientRetryPolicy.Default</c> is built before its default delay
        /// is set, so a pipeline with no retry policy retries without waiting (T008, research R3)
        /// </summary>
        [Fact]
        public async Task ClientRetryPolicyDefault_WhenTheResourceKeepsFailing_ItShould_RetryWithoutWaiting()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(503));
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            Stopwatch clock = Stopwatch.StartNew();

            // Act
            await pipeline.SendAsync(message);
            clock.Stop();

            // Assert
            Assert.Equal(4, handler.Sends);
            Assert.True(
                clock.Elapsed < TimeSpan.FromMilliseconds(500),
                $"4 tries took {clock.ElapsedMilliseconds} ms: System.ClientModel fixed Azure/azure-sdk-for-net#64378: " +
                "remove ForestryClientPipeline's retry workaround (C2)");
        }

        /// <summary>
        /// #222: <c>BearerTokenPolicy</c> asks its provider for a token on every request and keeps none, so a
        /// provider that keeps none either (the Azure CLI's, about a second a token) is paid for on every request
        /// </summary>
        [Fact]
        public async Task BearerTokenPolicy_ForManyRequests_ItShould_AskForATokenEachTime()
        {
            // Arrange
            CountingTokenProvider provider = new(TimeProvider.System);
            (ClientPipelineOptions options, _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            ClientPipeline pipeline = ClientPipeline.Create(options, [], [new BearerTokenPolicy(provider, "https://storage.azure.com/.default")], []);

            // Act
            for (int i = 0; i < 3; i++)
            {
                using PipelineMessage message = PipelineMessages.Put(pipeline);
                await pipeline.SendAsync(message);
            }

            // Assert
            Assert.True(
                provider.Asked == 3,
                $"BearerTokenPolicy asked {provider.Asked} times for 3 requests: System.ClientModel caches tokens now: " +
                "use its BearerTokenPolicy and remove ForestryBearerTokenPolicy (C2)");
        }
    }
}
