using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Reflection;
using Forestry.Core.Tests.Fixtures;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// A client pipeline with Forestry's defaults (Core spec 001, User Story 1, #172)
    /// </summary>
    public class ForestryClientPipelineTests
    {
        private static readonly Assembly ClientAssembly = typeof(ForestryClientPipelineTests).Assembly;

        /// <summary>
        /// T009, US1-1, FR-004: no retry policy set, so Forestry's retry policy is used
        /// </summary>
        [Fact]
        public async Task Create_WhenOptionsSetNoRetryPolicy_ItShould_RetryAServerError()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(
                ScriptStep.Answer(503), ScriptStep.Answer(201));
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.Equal(201, message.Response!.Status);
        }

        /// <summary>
        /// T010, SC-003: the retry waits, unlike System.ClientModel's default (#64378); the only test of
        /// Forestry's own types on the real clock
        /// </summary>
        [Fact]
        public async Task Create_WhenOptionsSetNoRetryPolicy_ItShould_WaitBeforeRetrying()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(
                ScriptStep.Answer(503), ScriptStep.Answer(201));
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            Stopwatch clock = Stopwatch.StartNew();

            // Act
            await pipeline.SendAsync(message);
            clock.Stop();

            // Assert
            Assert.True(
                clock.Elapsed >= TimeSpan.FromSeconds(0.64),
                $"The retry came after {clock.ElapsedMilliseconds} ms, under the base delay × 0.8 (640 ms)");
        }

        /// <summary>
        /// T011, US1-2, FR-004: a retry policy the client set is kept
        /// </summary>
        [Fact]
        public async Task Create_WhenOptionsSetARetryPolicy_ItShould_KeepIt()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(503));
            options.RetryPolicy = new ClientRetryPolicy(maxRetries: 0);
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(1, handler.Sends);
        }

        /// <summary>
        /// T012, R3, FR-004: Forestry works on a copy and never changes the client's options
        /// </summary>
        [Fact]
        public void Create_ItShould_LeaveTheClientsOptionsUnchanged()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));

            // Act
            ForestryClientPipeline.Create(options, ClientAssembly);

            // Assert
            Assert.Null(options.RetryPolicy);
            Assert.False(options.IsReadOnly);
        }

        /// <summary>
        /// T012, edge case: options already frozen by System.ClientModel still create a Forestry pipeline
        /// </summary>
        [Fact]
        public async Task Create_WhenOptionsAreFrozen_ItShould_StillCreateAPipelineThatRetries()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(
                ScriptStep.Answer(503), ScriptStep.Answer(201));
            ClientPipeline.Create(options);
            Assert.True(options.IsReadOnly);

            // Act
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.Equal(201, message.Response!.Status);
        }

        /// <summary>
        /// T013, US1-3, FR-005: System.ClientModel's <c>UserAgentPolicy</c> with the client's assembly
        /// </summary>
        [Fact]
        public async Task Create_ItShould_SendAUserAgentNamingTheClientsAssembly()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            string userAgent = handler.Requests[0].Headers["User-Agent"];
            Assert.StartsWith("Forestry.Core.Tests/", userAgent);
            Assert.Contains("(", userAgent);
        }

        /// <summary>
        /// T013, US1-3, FR-005: the client's application id comes first
        /// </summary>
        [Fact]
        public async Task Create_WithAnApplicationId_ItShould_PutItFirstInTheUserAgent()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly, applicationId: "adx-poc");
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            Assert.StartsWith("adx-poc Forestry.Core.Tests/", handler.Requests[0].Headers["User-Agent"]);
        }

        /// <summary>
        /// T013: System.ClientModel's limit on the application id, at most 24 characters
        /// </summary>
        [Fact]
        public void Create_WithAnApplicationIdOf25Characters_ItShould_Throw()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            string applicationId = new('a', 25);

            // Act
            void Act() => ForestryClientPipeline.Create(options, ClientAssembly, applicationId);

            // Assert
            Assert.Throws<ArgumentOutOfRangeException>(Act);
        }

        /// <summary>
        /// T014, FR-001, US1-5, SC-001: only Forestry's three pieces remain public
        /// </summary>
        [Fact]
        public void Assembly_ItShould_ExportOnlyForestrysPieces()
        {
            // Arrange
            Assembly core = typeof(ForestryClientPipeline).Assembly;

            // Act
            string[] exported = [.. core.GetExportedTypes().Select(type => type.FullName!).Order(StringComparer.Ordinal)];

            // Assert
            Assert.Equal(
                ["Forestry.Core.ActionPipelinePolicy", "Forestry.Core.ForestryBearerTokenPolicy", "Forestry.Core.ForestryClientPipeline", "Forestry.Core.ForestryRetryPolicy"],
                exported);
        }
    }
}
