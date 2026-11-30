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
    }
}
