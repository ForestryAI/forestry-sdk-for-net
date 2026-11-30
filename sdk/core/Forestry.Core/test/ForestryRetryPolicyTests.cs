using System.ClientModel.Primitives;
using System.Globalization;
using System.Net.Http;
using Forestry.Core.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// Forestry's retry policy: System.ClientModel's, with jitter, a maximum delay and a
    /// <see cref="TimeProvider"/> (Core spec 001, User Story 1, #172; research R6; constitution C3)
    /// </summary>
    public class ForestryRetryPolicyTests
    {
        private static (ClientPipeline Pipeline, ScriptedHandler Handler) CreatePipeline(
            ForestryRetryPolicy retryPolicy,
            params ScriptStep[] steps)
        {
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(steps);
            options.RetryPolicy = retryPolicy;
            return (ClientPipeline.Create(options), handler);
        }

        /// <summary>
        /// T015, FR-004: delays grow and vary by a factor in [0.8, 1.2)
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenTheResourceFailsTwice_ItShould_WaitGrowingVariedDelays()
        {
            // Arrange
            FakeTimeProvider clock = new();
            RecordingRetryPolicy retryPolicy = new(timeProvider: clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                retryPolicy, ScriptStep.Answer(503), ScriptStep.Answer(503), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(3, handler.Sends);
            Assert.Equal(201, message.Response!.Status);
            Assert.Equal(2, retryPolicy.Delays.Count);
            Assert.InRange(retryPolicy.Delays[0], TimeSpan.FromSeconds(0.64), TimeSpan.FromSeconds(0.96) - TimeSpan.FromTicks(1));
            Assert.InRange(retryPolicy.Delays[1], TimeSpan.FromSeconds(1.28), TimeSpan.FromSeconds(1.92) - TimeSpan.FromTicks(1));
        }

        /// <summary>
        /// T016: three retries by default, then the last response is returned
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenTheResourceKeepsFailing_ItShould_StopAfterThreeRetries()
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                new ForestryRetryPolicy(timeProvider: clock), ScriptStep.Answer(503));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(4, handler.Sends);
            Assert.Equal(503, message.Response!.Status);
        }

        /// <summary>
        /// T016: client errors are not retried
        /// </summary>
        [Theory]
        [InlineData(400)]
        [InlineData(404)]
        public async Task SendAsync_WhenTheResourceAnswersAClientError_ItShould_NotRetry(int status)
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                new ForestryRetryPolicy(timeProvider: clock), ScriptStep.Answer(status));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(1, handler.Sends);
            Assert.Equal(status, message.Response!.Status);
        }

        /// <summary>
        /// T016: a network failure is retried
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenTheNetworkFailsOnce_ItShould_RetryAndSucceed()
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                new ForestryRetryPolicy(timeProvider: clock),
                ScriptStep.Throw(new HttpRequestException("connection reset")), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.Equal(201, message.Response!.Status);
        }

        /// <summary>
        /// T017, C3: no delay is above the maximum delay
        /// </summary>
        [Fact]
        public async Task SendAsync_WithAMaximumDelay_ItShould_NeverWaitLonger()
        {
            // Arrange
            FakeTimeProvider clock = new();
            RecordingRetryPolicy retryPolicy = new(maxRetries: 5, maxDelay: TimeSpan.FromSeconds(1), timeProvider: clock);
            (ClientPipeline pipeline, ScriptedHandler _) = CreatePipeline(retryPolicy, ScriptStep.Answer(503));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(5, retryPolicy.Delays.Count);
            Assert.All(retryPolicy.Delays, delay => Assert.True(delay <= TimeSpan.FromSeconds(1), $"Waited {delay}"));
        }

        /// <summary>
        /// T018: a <c>Retry-After</c> within the maximum delay is waited exactly, without jitter
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenRetryAfterIsWithinTheMaximum_ItShould_WaitIt()
        {
            // Arrange
            FakeTimeProvider clock = new();
            RecordingRetryPolicy retryPolicy = new(timeProvider: clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                retryPolicy, ScriptStep.Answer(429, ("Retry-After", "2")), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.Equal([TimeSpan.FromSeconds(2)], retryPolicy.Delays);
        }

        /// <summary>
        /// T018, R6 (agreed 2026-11-30): a <c>Retry-After</c> above the maximum delay ends the call
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenRetryAfterIsAboveTheMaximum_ItShould_NotRetry()
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                new ForestryRetryPolicy(timeProvider: clock), ScriptStep.Answer(429, ("Retry-After", "120")));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(1, handler.Sends);
            Assert.Equal(429, message.Response!.Status);
        }

        /// <summary>
        /// T018, edge case: a <c>Retry-After</c> date in the past, or one that cannot be read, is ignored
        /// </summary>
        [Theory]
        [InlineData("past date")]
        [InlineData("soon")]
        public async Task SendAsync_WhenRetryAfterIsPastOrUnreadable_ItShould_WaitTheComputedDelay(string retryAfter)
        {
            // Arrange
            FakeTimeProvider clock = new();
            string value = retryAfter == "past date"
                ? clock.GetUtcNow().AddMinutes(-1).ToString("r", CultureInfo.InvariantCulture)
                : retryAfter;
            RecordingRetryPolicy retryPolicy = new(timeProvider: clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                retryPolicy, ScriptStep.Answer(503, ("Retry-After", value)), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () => pipeline.SendAsync(message).AsTask());

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.InRange(retryPolicy.Delays.Single(), TimeSpan.FromSeconds(0.64), TimeSpan.FromSeconds(0.96) - TimeSpan.FromTicks(1));
        }

        /// <summary>
        /// T019, C3: cancelling while the policy waits ends the call, with no further try
        /// </summary>
        [Fact]
        public async Task SendAsync_WhenCancelledWhileWaiting_ItShould_StopWithoutAnotherTry()
        {
            // Arrange
            FakeTimeProvider clock = new();
            RecordingRetryPolicy retryPolicy = new(timeProvider: clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                retryPolicy, ScriptStep.Answer(503), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            using CancellationTokenSource cancellation = new();
            Task send = Task.Run(() => pipeline.SendAsync(message, cancellation.Token).AsTask());
            for (int i = 0; i < 500 && retryPolicy.Delays.Count == 0; i++)
            {
                await Task.Delay(10);
            }

            // Act
            cancellation.Cancel();

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send);
            Assert.Equal(1, handler.Sends);
        }

        /// <summary>
        /// T020: the synchronous send retries too, waiting through the <see cref="TimeProvider"/>
        /// </summary>
        [Fact]
        public async Task Send_WhenTheResourceFailsOnce_ItShould_RetryAndSucceed()
        {
            // Arrange
            FakeTimeProvider clock = new();
            (ClientPipeline pipeline, ScriptedHandler handler) = CreatePipeline(
                new ForestryRetryPolicy(timeProvider: clock), ScriptStep.Answer(503), ScriptStep.Answer(201));
            using PipelineMessage message = PipelineMessages.Put(pipeline);

            // Act
            await FakeClock.RunAsync(clock, () =>
            {
                pipeline.Send(message);
                return Task.CompletedTask;
            });

            // Assert
            Assert.Equal(2, handler.Sends);
            Assert.Equal(201, message.Response!.Status);
        }

        /// <summary>
        /// T021: arguments out of range are refused, naming the parameter
        /// </summary>
        [Fact]
        public void Constructor_WithNegativeMaximumRetries_ItShould_Throw()
        {
            // Arrange
            static void Act() => _ = new ForestryRetryPolicy(maxRetries: -1);

            // Act
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(Act);

            // Assert
            Assert.Equal("maxRetries", exception.ParamName);
        }

        /// <summary>
        /// T021: a maximum delay of zero is refused, naming the parameter
        /// </summary>
        [Fact]
        public void Constructor_WithAZeroMaximumDelay_ItShould_Throw()
        {
            // Arrange
            static void Act() => _ = new ForestryRetryPolicy(maxDelay: TimeSpan.Zero);

            // Act
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(Act);

            // Assert
            Assert.Equal("maxDelay", exception.ParamName);
        }

        /// <summary>
        /// T021: defaults are a 1-minute maximum delay and the system clock
        /// </summary>
        [Fact]
        public void Constructor_ByDefault_ItShould_UseOneMinuteAndTheSystemClock()
        {
            // Arrange
            // (nothing to arrange)

            // Act
            ForestryRetryPolicy retryPolicy = new();

            // Assert
            Assert.Equal(TimeSpan.FromMinutes(1), retryPolicy.MaxDelay);
            Assert.Same(TimeProvider.System, retryPolicy.TimeProvider);
        }
    }
}
