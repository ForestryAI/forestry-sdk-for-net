using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.RegularExpressions;
using Forestry.Core.Tests.Fixtures;
using Xunit;

namespace Forestry.Core.Tests
{
    /// <summary>
    /// Forestry.Core's README examples, so the README cannot drift from the code (Core spec 001, User Story 3,
    /// #174; tasks T036-T037; constitution D0)
    /// </summary>
    /// <remarks>
    /// Each test holds one README example between <c>// README:</c> and <c>// END README</c>, shown in the README
    /// as it is (T039), and asserts what the README says it gives. Requests go to the scripted transport, set up
    /// outside the examples.
    /// </remarks>
    public partial class ReadmeTests
    {
        /// <summary>
        /// Stands for a Forestry client in the examples (e.g. the ADX client)
        /// </summary>
        private sealed class MyClient;

        // T036 (1) - README "Quick start"
        [Fact]
        public async Task Readme_QuickStart_ItShould_SendARequestAndReadTheStatus()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));

            // Act
            // README: quick start
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);

            using PipelineMessage message = pipeline.CreateMessage(new Uri("https://example.test/container/blob"), "PUT");
            message.Request.Content = BinaryContent.Create(BinaryData.FromString("telemetries"));

            await pipeline.SendAsync(message);
            int status = message.Response!.Status;   // 201
            // END README

            // Assert
            Assert.Equal(201, status);
            Assert.Equal("telemetries", System.Text.Encoding.UTF8.GetString(handler.Requests[0].Body));
        }

        // T036 (2) - README "Pipeline policies at each position"
        [Fact]
        public async Task Readme_Positions_ItShould_SetAHeaderPerCallPerTryAndBeforeTheTransport()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));

            // Act
            // README: positions
            options.AddPolicy(
                new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-version", "2025-01-05")),
                PipelinePosition.PerCall);          // once per call
            options.AddPolicy(
                new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-date", DateTimeOffset.UtcNow.ToString("r"))),
                PipelinePosition.PerTry);           // on every try, so each retry has a fresh date
            options.AddPolicy(
                new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-client-request-id", Guid.NewGuid().ToString())),
                PipelinePosition.BeforeTransport);  // right before the request leaves, on every try

            ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
            // END README
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            await pipeline.SendAsync(message);

            // Assert
            IReadOnlyDictionary<string, string> headers = handler.Requests[0].Headers;
            Assert.Equal("2025-01-05", headers["x-ms-version"]);
            Assert.True(headers.ContainsKey("x-ms-date"));
            Assert.True(Guid.TryParse(headers["x-ms-client-request-id"], out _));
        }

        // T036 (3) - README "A pipeline policy for one call"
        [Fact]
        public async Task Readme_OneCall_ItShould_SetTheHeaderOnThatCallOnly()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            using PipelineMessage other = PipelineMessages.Put(pipeline);

            // Act
            // README: one call
            RequestOptions oneCall = new();
            oneCall.AddPolicy(
                new ActionPipelinePolicy(blob => blob.Request.Headers.Set("x-ms-blob-type", "BlockBlob")),
                PipelinePosition.PerCall);

            message.Apply(oneCall);
            await pipeline.SendAsync(message);
            // END README
            await pipeline.SendAsync(other);

            // Assert
            Assert.Equal("BlockBlob", handler.Requests[0].Headers["x-ms-blob-type"]);
            Assert.False(handler.Requests[1].Headers.ContainsKey("x-ms-blob-type"));
        }

        // T036 (4) - README "A pipeline policy from a delegate"
        [Fact]
        public async Task Readme_Delegate_ItShould_SetTheHeader()
        {
            // Arrange
            (ClientPipelineOptions options, ScriptedHandler handler) = ScriptedHandler.CreateOptions(ScriptStep.Answer(201));
            string contract = "03686400";

            // Act
            // README: delegate
            ActionPipelinePolicy contractHeader = new(message =>
                message.Request.Headers.Set("x-ms-meta-contract", contract));

            options.AddPolicy(contractHeader, PipelinePosition.PerCall);
            // END README
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal("03686400", handler.Requests[0].Headers["x-ms-meta-contract"]);
        }

        // T036 (5) - README "Retries stack": the HttpClient owns retries, the pipeline does not retry
        [Fact]
        public async Task Readme_StackedRetries_ItShould_LetOneLayerRetry()
        {
            // Arrange
            ScriptedHandler handler = new(ScriptStep.Answer(503));
            HttpClient retryingClient = new(new RetryingHandler(handler));   // retries once on its own

            // Act
            // README: stacked retries
            ClientPipelineOptions options = new()
            {
                Transport = new HttpClientPipelineTransport(retryingClient),
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0)   // the HttpClient owns retries
            };
            ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
            // END README
            using PipelineMessage message = PipelineMessages.Put(pipeline);
            await pipeline.SendAsync(message);

            // Assert
            Assert.Equal(2, handler.Sends);   // the HttpClient's try and its one retry; not 2 × 4
        }

        // T036 (6) - README "Forestry's retry policy"
        [Fact]
        public void Readme_RetryPolicy_ItShould_UseTheGivenMaximumDelay()
        {
            // Arrange
            // (nothing to arrange)

            // Act
            // README: retry policy
            ClientPipelineOptions options = new()
            {
                RetryPolicy = new ForestryRetryPolicy(maxRetries: 5, maxDelay: TimeSpan.FromSeconds(10))
            };
            // END README

            // Assert
            ForestryRetryPolicy retryPolicy = Assert.IsType<ForestryRetryPolicy>(options.RetryPolicy);
            Assert.Equal(TimeSpan.FromSeconds(10), retryPolicy.MaxDelay);
        }

        // T037 - every example above is in the README word for word
        [Fact]
        public void Readme_ItShould_ShowEveryExampleAsItIsTested()
        {
            // Arrange
            string testSource = File.ReadAllText(Copied("ReadmeTests.cs"));
            string readme = Normalize(File.ReadAllText(Copied("README.md")));

            // Act
            Dictionary<string, string> examples = ExtractExamples(testSource);

            // Assert
            Assert.Equal(6, examples.Count);
            Assert.All(examples, example => Assert.True(
                readme.Contains(example.Value, StringComparison.Ordinal),
                $"The README does not show the example \"{example.Key}\" as tested:\n{example.Value}"));
        }

        /// <summary>
        /// A file the test project copies to <c>Readme/</c> in the output: source paths are not usable in CI,
        /// where deterministic builds map them to <c>/_/</c>
        /// </summary>
        private static string Copied(string name) => Path.Combine(AppContext.BaseDirectory, "Readme", name);

        /// <summary>
        /// The text between each <c>// README: name</c> and <c>// END README</c>, without its common indentation
        /// </summary>
        private static Dictionary<string, string> ExtractExamples(string source)
        {
            Dictionary<string, string> examples = [];
            MatchCollection matches = Regex.Matches(
                Normalize(source),
                @"^[ \t]*// README: (?<name>[^\n]+)\n(?<body>.*?)^[ \t]*// END README",
                RegexOptions.Multiline | RegexOptions.Singleline);
            foreach (Match match in matches)
            {
                string[] lines = match.Groups["body"].Value.TrimEnd('\n').Split('\n');
                int indent = lines.Where(line => line.Trim().Length > 0).Min(line => line.Length - line.TrimStart().Length);
                examples[match.Groups["name"].Value.Trim()] = string.Join(
                    "\n", lines.Select(line => line.Length >= indent ? line[indent..].TrimEnd() : line.TrimEnd()));
            }
            return examples;
        }

        private static string Normalize(string text) => text.Replace("\r\n", "\n");
    }
}
