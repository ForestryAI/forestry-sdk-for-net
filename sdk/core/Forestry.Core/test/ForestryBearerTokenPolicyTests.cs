using System.ClientModel.Primitives;
using Forestry.Core.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// #222: a bearer token is reused until shortly before it expires
    /// </summary>
    public class ForestryBearerTokenPolicyTests
    {
        private const string Scope = "https://storage.azure.com/.default";
        private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

        [Fact]
        public async Task SendAsync_ForManyRequests_ItShould_AskForOneToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(201));

            // Act
            for (int i = 0; i < 10; i++)
            {
                await SendAsync(pipeline);
            }

            // Assert
            Assert.Equal(1, provider.Asked);
            Assert.All(handler.Requests, request => Assert.Equal("Bearer token-1", request.Headers["Authorization"]));
        }

        [Fact]
        public void Send_ForManyRequests_ItShould_AskForOneToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, _) = Create(provider, ScriptStep.Answer(201));

            // Act
            for (int i = 0; i < 10; i++)
            {
                using PipelineMessage message = PipelineMessages.Put(pipeline);
                pipeline.Send(message);
            }

            // Assert
            Assert.Equal(1, provider.Asked);
        }

        [Fact]
        public async Task SendAsync_WithinFiveMinutesOfExpiry_ItShould_AskForANewToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(201));
            await SendAsync(pipeline);

            // Act
            _clock.Advance(TimeSpan.FromMinutes(54));
            await SendAsync(pipeline);
            _clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
            await SendAsync(pipeline);

            // Assert
            Assert.Equal(2, provider.Asked);
            Assert.Equal(["Bearer token-1", "Bearer token-1", "Bearer token-2"], handler.Requests.Select(request => request.Headers["Authorization"]));
        }

        [Fact]
        public async Task SendAsync_AfterTheTokensRefreshTime_ItShould_AskForANewToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock) { RefreshAfter = TimeSpan.FromMinutes(30) };
            (ClientPipeline pipeline, _) = Create(provider, ScriptStep.Answer(201));
            await SendAsync(pipeline);

            // Act
            _clock.Advance(TimeSpan.FromMinutes(31));
            await SendAsync(pipeline);

            // Assert
            Assert.Equal(2, provider.Asked);
        }

        [Fact]
        public async Task SendAsync_WhenRenewingFailsBeforeExpiry_ItShould_UseTheTokenHeldAndAskAgainNextTime()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(201));
            await SendAsync(pipeline);
            _clock.Advance(TimeSpan.FromMinutes(56));
            provider.Failure = new InvalidOperationException("The sign-in is unavailable");

            // Act
            await SendAsync(pipeline);
            await SendAsync(pipeline);

            // Assert
            Assert.Equal(3, provider.Asked);
            Assert.Equal(3, handler.Sends);
            Assert.Equal("Bearer token-1", handler.Requests[2].Headers["Authorization"]);
        }

        [Fact]
        public async Task SendAsync_WhenRenewingFailsAfterExpiry_ItShould_Throw()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(201));
            await SendAsync(pipeline);
            _clock.Advance(TimeSpan.FromHours(1));
            provider.Failure = new InvalidOperationException("The sign-in is unavailable");

            // Act
            Exception exception = await Record.ExceptionAsync(() => SendAsync(pipeline));

            // Assert
            Assert.IsType<InvalidOperationException>(exception);
            Assert.DoesNotContain("token-1", exception.ToString(), StringComparison.Ordinal);
            Assert.Equal(1, handler.Sends);
        }

        [Fact]
        public async Task SendAsync_AfterA401_ItShould_AskForANewToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(401), ScriptStep.Answer(201));

            // Act
            await SendAsync(pipeline);
            await SendAsync(pipeline);
            await SendAsync(pipeline);

            // Assert
            Assert.Equal(2, provider.Asked);
            Assert.Equal(["Bearer token-1", "Bearer token-2", "Bearer token-2"], handler.Requests.Select(request => request.Headers["Authorization"]));
        }

        [Fact]
        public async Task SendAsync_ForRequestsAtTheSameTime_ItShould_AskForOneToken()
        {
            // Arrange
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            CountingTokenProvider provider = new(_clock) { Gate = gate.Task };
            (ClientPipeline pipeline, ScriptedHandler handler) = Create(provider, ScriptStep.Answer(201));

            // Act
            Task[] sends = [.. Enumerable.Range(0, 8).Select(_ => Task.Run(() => SendAsync(pipeline)))];
            await Task.Delay(50);
            gate.SetResult();
            await Task.WhenAll(sends);

            // Assert
            Assert.Equal(1, provider.Asked);
            Assert.Equal(8, handler.Sends);
        }

        [Fact]
        public async Task SendAsync_WhenARetryComesAfterExpiry_ItShould_SendItWithANewToken()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock) { Lifetime = TimeSpan.FromMinutes(6) };
            ScriptedHandler handler = new(ScriptStep.Answer(503), ScriptStep.Answer(201));
            ClientPipelineOptions options = new()
            {
                Transport = new HttpClientPipelineTransport(new HttpClient(handler)),
                RetryPolicy = new ForestryRetryPolicy(maxRetries: 1, timeProvider: _clock)
            };
            ClientPipeline pipeline = ClientPipeline.Create(options, [], [new ForestryBearerTokenPolicy(provider, Scope, _clock)], []);

            // Act
            await FakeClock.RunAsync(_clock, async () =>
            {
                await SendAsync(pipeline);
                _clock.Advance(TimeSpan.FromMinutes(2));
            });
            await SendAsync(pipeline);

            // Assert
            Assert.Equal(2, provider.Asked);
            Assert.Equal("Bearer token-2", handler.Requests[^1].Headers["Authorization"]);
        }

        [Fact]
        public void Constructor_WithoutAScope_ItShould_Throw()
        {
            // Arrange
            CountingTokenProvider provider = new(_clock);

            // Act
            Exception exception = Record.Exception(() => new ForestryBearerTokenPolicy(provider, ""));

            // Assert
            Assert.IsType<ArgumentException>(exception);
        }

        private (ClientPipeline Pipeline, ScriptedHandler Handler) Create(CountingTokenProvider provider, params ScriptStep[] steps)
        {
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(steps);
            options.RetryPolicy = new ForestryRetryPolicy(maxRetries: 0);
            return (ClientPipeline.Create(options, [], [new ForestryBearerTokenPolicy(provider, Scope, _clock)], []), handler);
        }

        private static async Task SendAsync(ClientPipeline pipeline)
        {
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            await pipeline.SendAsync(message);
        }
    }
}
