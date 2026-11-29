using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: options from configuration and dependency injection, node ids from a host
    /// (FR-005, R12, R13, quickstart 10; tasks.md T017)
    /// </summary>
    public sealed partial class IdentityTests
    {
        // T017 - FR-005 / R13: every setting binds from configuration
        [Fact]
        public void Services_FromConfiguration_ItShould_BindEverySetting()
        {
            // Arrange
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Identities:Prefix"] = "CTR",
                    ["Identities:Separator"] = "_",
                    ["Identities:Alphabet"] = "Digits",
                    ["Identities:Length"] = "12",
                    ["Identities:Lifetime"] = "1.00:00:00",
                    ["Identities:CreationRate"] = "1000",
                    ["Identities:Nodes"] = "4",
                    ["Identities:Epoch"] = "2026-11-29T00:00:00Z"
                })
                .Build();

            // Act
            IdentityOptions options = configuration.GetSection("Identities").Get<IdentityOptions>()!;

            // Assert
            Assert.Equal("CTR", options.Prefix);
            Assert.Equal('_', options.Separator);
            Assert.Equal(IdentityAlphabet.Digits, options.Alphabet);
            Assert.Equal(12, options.Length);
            Assert.Equal(TimeSpan.FromDays(1), options.Lifetime);
            Assert.Equal(1000, options.CreationRate);
            Assert.Equal(4, options.Nodes);
            Assert.Equal(new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero), options.Epoch);
        }

        // T017 - FR-005 / R13: two kinds of identity side by side through named options
        [Fact]
        public void Services_ForTwoNamedOptions_ItShould_GiveTwoKindsOfIdentity()
        {
            // Arrange
            ServiceCollection services = new();
            services.Configure<IdentityOptions>("Stems", options => { options.Prefix = "STM"; options.Length = 12; });
            services.Configure<IdentityOptions>("Logs", options => { options.Prefix = "LOG"; options.Length = 14; });
            using ServiceProvider provider = services.BuildServiceProvider();
            IOptionsMonitor<IdentityOptions> monitor = provider.GetRequiredService<IOptionsMonitor<IdentityOptions>>();

            // Act
            Identity stem = new IdentityFactory(monitor.Get("Stems"), 0, IdentityFixtures.Clock()).NewIdentity();
            Identity log = new IdentityFactory(monitor.Get("Logs"), 0, IdentityFixtures.Clock()).NewIdentity();

            // Assert
            Assert.Matches("^STM-[0-9A-HJKMNP-TV-Z]{8}$", stem.ToString());
            Assert.Matches("^LOG-[0-9A-HJKMNP-TV-Z]{10}$", log.ToString());
        }

        // T017 - R12: a node id resolved from the host, as the Service Fabric example does
        [Fact]
        public void Services_ForANodeIdFromOptions_ItShould_BeTheIdentitysNode()
        {
            // Arrange
            IOptionsMonitor<NodeId> monitor = FakeOptionsFactory.OptionsMonitor(5);
            int nodeId = monitor.Get(NodeId.Name).Value;
            IdentityOptions options = IdentityFixtures.Sample();

            // Act
            Identity identity = new IdentityFactory(options, nodeId, IdentityFixtures.Clock()).NewIdentity();

            // Assert
            Assert.Equal(5, identity.GetNode(options));
        }
    }
}
