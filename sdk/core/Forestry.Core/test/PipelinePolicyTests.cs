using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http;
using System.Reflection;
using Forestry.Core.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// Pipeline policies at each position, for one call, and from a delegate (Core spec 001, User Story 2,
    /// #173; research R7; constitution S0)
    /// </summary>
    public class PipelinePolicyTests
    {
        private static readonly Assembly ClientAssembly = typeof(PipelinePolicyTests).Assembly;

        private const string SecretToken = "secret-token-123";
        private const string SecretSignature = "secret-sig-456";

        /// <summary>
        /// T027, US2-1, FR-008: per call once, per try and before the transport on every try
        /// </summary>
        [Fact]
        public async Task Send_WhenACallIsRetried_ItShould_RunEachPositionAsOftenAsItsPlaceSays()
        {
            // Arrange
            FakeTimeProvider clock = new();
            List<string> record = [];
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(
                ScriptStep.Answer(503), ScriptStep.Answer(201));
            options.RetryPolicy = new ForestryRetryPolicy(timeProvider: clock);
            options.AddPolicy(new RecordingPolicy("call", record), PipelinePosition.PerCall);
            options.AddPolicy(new RecordingPolicy("try", record), PipelinePosition.PerTry);
            options.AddPolicy(new RecordingPolicy("before", record), PipelinePosition.BeforeTransport);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(["call", "try", "before", "try", "before"], record);
        }

        /// <summary>
        /// T027: two policies at one position run in the order added
        /// </summary>
        [Fact]
        public async Task Send_WithTwoPoliciesAtOnePosition_ItShould_RunThemInTheOrderAdded()
        {
            // Arrange
            List<string> record = [];
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            options.AddPolicy(new RecordingPolicy("first", record), PipelinePosition.PerTry);
            options.AddPolicy(new RecordingPolicy("second", record), PipelinePosition.PerTry);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(["first", "second"], record);
        }

        /// <summary>
        /// T028, R4: a client's own per-call policies run after the <c>User-Agent</c> is set and before the
        /// user's options' per-call policies
        /// </summary>
        [Fact]
        public async Task Create_WithClientPolicies_ItShould_RunThemAfterTheUserAgentAndBeforeTheUsersPolicies()
        {
            // Arrange
            List<string> record = [];
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            options.AddPolicy(new RecordingPolicy("user", record), PipelinePosition.PerCall);
            ActionPipelinePolicy client = new(message =>
            {
                bool hasUserAgent = message.Request.Headers.TryGetValue("User-Agent", out _);
                lock (record)
                {
                    record.Add($"client, User-Agent set: {hasUserAgent}");
                }
            });
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, ClientAssembly, null, [client], [], []);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(["client, User-Agent set: True", "user"], record);
        }

        /// <summary>
        /// T029, US2-3, FR-008: a policy for one call through <see cref="RequestOptions"/>
        /// </summary>
        [Fact]
        public async Task Send_WithRequestOptions_ItShould_RunTheirPolicyForThatCallOnly()
        {
            // Arrange
            List<string> record = [];
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            ClientPipeline pipeline = ClientPipeline.Create(options);
            RequestOptions oneCall = new();
            oneCall.AddPolicy(new RecordingPolicy("one call", record), PipelinePosition.PerTry);
            using PipelineMessage first = PipelineMessages.Put(pipeline);
            first.Apply(oneCall);
            using PipelineMessage second = PipelineMessages.Put(pipeline);

            // Act
            await pipeline.SendAsync(first);
            await pipeline.SendAsync(second);

            // Assert
            Assert.Equal(["one call"], record);
        }

        /// <summary>
        /// T030, R7, US2-2: a delegate policy sets a header, on the synchronous and asynchronous paths alike
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ActionPipelinePolicy_WhenItSetsAHeader_ItShould_BeOnTheRequest(bool async)
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            options.AddPolicy(
                new ActionPipelinePolicy(message => message.Request.Headers.Set("x-forestry-test", "1")),
                PipelinePosition.PerCall);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            if (async)
            {
                await pipeline.SendAsync(message);
            }
            else
            {
                pipeline.Send(message);
            }

            // Assert
            Assert.Equal("1", handler.Requests[0].Headers["x-forestry-test"]);
        }

        /// <summary>
        /// T030: a delegate policy per try runs on every try
        /// </summary>
        [Fact]
        public async Task ActionPipelinePolicy_PerTry_ItShould_RunOnEveryTry()
        {
            // Arrange
            FakeTimeProvider clock = new();
            int runs = 0;
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(
                ScriptStep.Answer(503), ScriptStep.Answer(201));
            options.RetryPolicy = new ForestryRetryPolicy(timeProvider: clock);
            options.AddPolicy(new ActionPipelinePolicy(_ => Interlocked.Increment(ref runs)), PipelinePosition.PerTry);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(2, runs);
        }

        /// <summary>
        /// T030, data model: the action is required
        /// </summary>
        [Fact]
        public void ActionPipelinePolicy_WithoutAnAction_ItShould_Throw()
        {
            // Arrange
            static void Act() => _ = new ActionPipelinePolicy(null!);

            // Act
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(Act);

            // Assert
            Assert.Equal("action", exception.ParamName);
        }

        /// <summary>
        /// T031, R7, US2-4: an action's exception ends the call, unchanged, before anything is sent
        /// </summary>
        [Fact]
        public async Task ActionPipelinePolicy_WhenTheActionThrows_ItShould_EndTheCallWithThatException()
        {
            // Arrange
            InvalidOperationException boom = new("boom");
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            options.AddPolicy(new ActionPipelinePolicy(_ => throw boom), PipelinePosition.PerTry);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            Exception? thrown = await Record.ExceptionAsync(() => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Same(boom, thrown);
            Assert.Equal(0, handler.Sends);
        }

        /// <summary>
        /// T032, S0, FR-009: an action failing on a request with credentials
        /// </summary>
        [Fact]
        public async Task ActionPipelinePolicy_WhenItFailsOnARequestWithCredentials_ItShould_NotWriteThem()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            options.AddPolicy(new ActionPipelinePolicy(_ => throw new InvalidOperationException("boom")), PipelinePosition.PerTry);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = WithCredentials(pipeline);

            // Act
            Exception? thrown = await Record.ExceptionAsync(() => pipeline.SendAsync(message).AsTask());

            // Assert
            AssertNoCredentials(thrown);
        }

        /// <summary>
        /// T032, S0, FR-009: a call with credentials failing past Forestry's retries
        /// </summary>
        [Fact]
        public async Task ForestryRetryPolicy_WhenRetriesRunOutOnARequestWithCredentials_ItShould_NotWriteThem()
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipelineOptions options, ScriptedHandler _) = ScriptedHandler.CreateOptions(
                ScriptStep.Throw(new HttpRequestException("connection reset")));
            options.RetryPolicy = new ForestryRetryPolicy(timeProvider: clock);
            ClientPipeline pipeline = ClientPipeline.Create(options);
            using PipelineMessage message = WithCredentials(pipeline);

            // Act
            Exception? thrown = await Record.ExceptionAsync(
                () => FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask()));

            // Assert
            AssertNoCredentials(thrown);
        }

        /// <summary>
        /// T032, S0: Forestry's types refusing their arguments write no credentials either
        /// </summary>
        [Fact]
        public void ForestrysTypes_WhenRefusingArguments_ItShould_NotWriteCredentials()
        {
            // Arrange
            Action[] refusals =
            [
                () => _ = new ForestryRetryPolicy(maxRetries: -1),
                () => _ = new ForestryRetryPolicy(maxDelay: TimeSpan.Zero),
                () => _ = new ActionPipelinePolicy(null!),
            ];

            // Act
            Exception?[] thrown = [.. refusals.Select(Record.Exception)];

            // Assert
            Assert.All(thrown, AssertNoCredentials);
        }

        private static PipelineMessage WithCredentials(ClientPipeline pipeline)
        {
            PipelineMessage message = pipeline.CreateMessage(
                new Uri($"https://example.blob.core.windows.net/container/blob?sv=2025-01-05&sig={SecretSignature}"), "PUT");
            message.Request.Headers.Set("Authorization", $"Bearer {SecretToken}");
            message.Request.Content = BinaryContent.Create(BinaryData.FromString("telemetries"));
            return message;
        }

        private static void AssertNoCredentials(Exception? exception)
        {
            Assert.NotNull(exception);
            string written = exception.ToString();
            Assert.DoesNotContain(SecretToken, written);
            Assert.DoesNotContain(SecretSignature, written);
        }
    }
}
