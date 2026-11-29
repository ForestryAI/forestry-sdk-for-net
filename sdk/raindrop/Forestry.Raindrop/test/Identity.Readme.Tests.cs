using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: the README's examples, so the README cannot drift from the code (US4, SC-006;
    /// tasks.md T045)
    /// </summary>
    /// <remarks>
    /// Each test holds one README example between <c>// README:</c> and <c>// END README</c>, copied into the
    /// README as it is (T047), and asserts what the README says it gives. Test shells written before the review
    /// gate (C5); they pass already, since US1-US3 built what they show.
    /// </remarks>
    public sealed partial class IdentityTests
    {
        // T045 - README "First identities": Crockford identities for 64 nodes
        [Fact]
        public void Readme_FirstIdentities_ItShould_GiveFOR8CrockfordCharacters()
        {
            // Arrange
            int nodeId = 5;

            // Act
            // README: first identities
            IdentityOptions options = new()
            {
                Prefix = "FOR",
                Length = 12,      // FOR, '-' and 8 characters
                Nodes = 64
            };

            IdentityFactory factory = new(options, nodeId);
            Identity identity = factory.NewIdentity();   // e.g. FOR-0K3M8Q2T
            // END README

            // Assert
            Assert.Matches("^FOR-[0-9A-HJKMNP-TV-Z]{8}$", identity.ToString());
        }

        // T045 - README "Reading identities back"
        [Fact]
        public void Readme_ReadingBack_ItShould_GiveTheIdentityAndItsNode()
        {
            // Arrange
            IdentityOptions options = new() { Prefix = "FOR", Length = 12, Nodes = 64 };
            string text = new IdentityFactory(options, 5).NewIdentity().ToString();

            // Act
            // README: reading back
            Identity identity = Identity.Parse(text, options);
            int node = identity.GetNode(options);         // 5

            bool read = Identity.TryParse("FOR-0K3M8Q2U", options, out _);   // false: U is not a Crockford character
            // END README

            // Assert
            Assert.Equal(text, identity.ToString());
            Assert.Equal(5, node);
            Assert.False(read);
        }

        // T045 - README "Masked contract numbers" (#155): 8 digits, no prefix, no separator
        [Fact]
        public void Readme_MaskedContractNumbers_ItShould_Give8Digits()
        {
            // Act
            // README: masked contract numbers
            IdentityOptions contracts = new()
            {
                Alphabet = IdentityAlphabet.Digits,
                Separator = null,
                Length = 8,
                Epoch = DateTimeOffset.UtcNow.AddHours(-1),   // 8 digits hold 12 hours at 1,000 per second
                Lifetime = TimeSpan.FromHours(12),
                CreationRate = 1000
            };

            IdentityFactory factory = new(contracts);
            string masked = factory.NewIdentity().ToString();   // e.g. 40719352
            // END README

            // Assert
            Assert.Matches("^[0-9]{8}$", masked);
        }

        // T045 - README "When options do not fit": the message, word for word
        [Fact]
        public void Readme_WhenOptionsDoNotFit_ItShould_ExplainTheArithmetic()
        {
            // Act
            // README: options that do not fit
            IdentityOptions options = new() { Prefix = "FOR", Length = 8, Nodes = 64 };
            // END README

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => new IdentityFactory(options));

            // Assert
            Assert.Equal(
                "The identity options cannot be used: Length 8: the prefix 'FOR' is 3 characters plus the separator '-', "
                + "so 4 of the identity's 8 characters are the suffix. 4 Crockford characters hold 20 bits; a lifetime of "
                + "17 years, a creation rate of 32 per second and 64 nodes need 40 bits. The shortest suffix holding them "
                + "is 8 characters (an identity of 12).",
                exception.Message);
        }

        // T045 - README "Configuration": two kinds of identity from appsettings
        [Fact]
        public void Readme_Configuration_ItShould_BindTwoKindsOfIdentity()
        {
            // Arrange: the README's appsettings.json, as configuration
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Identities:Stems:Prefix"] = "STM",
                    ["Identities:Stems:Length"] = "12",
                    ["Identities:Stems:Nodes"] = "4",
                    ["Identities:Contracts:Alphabet"] = "Digits",
                    ["Identities:Contracts:Separator"] = "",
                    ["Identities:Contracts:Length"] = "8",
                    ["Identities:Contracts:Lifetime"] = "12:00:00",
                    ["Identities:Contracts:CreationRate"] = "1000",
                    ["Identities:Contracts:Epoch"] = DateTimeOffset.UtcNow.AddHours(-1).ToString("O")
                })
                .Build();
            ServiceCollection services = new();

            // Act
            // README: configuration
            services.Configure<IdentityOptions>("Stems", configuration.GetSection("Identities:Stems"));
            services.Configure<IdentityOptions>("Contracts", configuration.GetSection("Identities:Contracts"));

            using ServiceProvider provider = services.BuildServiceProvider();
            IOptionsMonitor<IdentityOptions> identities = provider.GetRequiredService<IOptionsMonitor<IdentityOptions>>();

            IdentityFactory stems = new(identities.Get("Stems"), nodeId: 2);
            IdentityFactory contracts = new(identities.Get("Contracts"));
            // END README

            // Assert
            Assert.Matches("^STM-[0-9A-HJKMNP-TV-Z]{8}$", stems.NewIdentity().ToString());
            Assert.Matches("^[0-9]{8}$", contracts.NewIdentity().ToString());
        }
    }
}
