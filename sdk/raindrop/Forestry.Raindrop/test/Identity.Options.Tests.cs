using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: identity options, their defaults, locking and refusals (US1, FR-001 to FR-005,
    /// FR-003a; tasks.md T008-T011)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C5). They compile once US1 adds <see cref="IdentityOptions"/>
    /// and <see cref="IdentityFactory"/>.
    /// </remarks>
    public sealed partial class IdentityTests
    {
        // T008 - data model: the defaults
        [Fact]
        public void Options_ByDefault_ItShould_HaveTheDataModelsDefaults()
        {
            // Act
            IdentityOptions options = new();

            // Assert
            Assert.Equal("", options.Prefix);
            Assert.Equal('-', options.Separator);
            Assert.Equal(IdentityAlphabet.Crockford, options.Alphabet);
            Assert.Equal(12, options.Length);
            Assert.Equal(TimeSpan.FromDays(6209), options.Lifetime);
            Assert.Equal(32, options.CreationRate);
            Assert.Equal(1, options.Nodes);
            Assert.Equal(IdentityFixtures.Epoch, options.Epoch);
            Assert.False(options.IsReadOnly);
        }

        // T009 - US1-3 / FR-002: locked by the first factory
        [Fact]
        public void Options_AfterAFactory_ItShould_BeLocked()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();

            // Act
            _ = new IdentityFactory(options, 0, IdentityFixtures.Clock());

            // Assert
            Assert.True(options.IsReadOnly);
            AssertLocked(() => options.Prefix = "ABC");
            AssertLocked(() => options.Separator = null);
            AssertLocked(() => options.Alphabet = IdentityAlphabet.Digits);
            AssertLocked(() => options.Length = 16);
            AssertLocked(() => options.Lifetime = TimeSpan.FromDays(1));
            AssertLocked(() => options.CreationRate = 1);
            AssertLocked(() => options.Nodes = 2);
            AssertLocked(() => options.Epoch = IdentityFixtures.Now);
        }

        // T009 - FR-002: locked options still serve further factories
        [Fact]
        public void Options_WhenLocked_ItShould_ServeASecondFactory()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            _ = new IdentityFactory(options, 0, IdentityFixtures.Clock());

            // Act
            IdentityFactory second = new(options, 1, IdentityFixtures.Clock());

            // Assert
            Assert.Equal(1, second.NodeId);
            Assert.Same(options, second.Options);
        }

        // T010 - US1-2 / FR-003a / SC-004 / quickstart 2: the arithmetic, prefix and separator first
        [Fact]
        public void Options_ForASuffixTooSmall_ItShould_ExplainThePrefixAndSeparatorFirst()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Length = 8;

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            AssertInOrder(exception.Message,
                "prefix 'FOR' is 3 characters plus the separator '-'",
                "4 of the identity's 8 characters",
                "20 bits",
                "40",
                "8 characters (an identity of 12)");
            Assert.False(options.IsReadOnly);
        }

        // T010 - FR-001 / FR-003 / R10: each setting out of range is refused, naming it
        [Theory]
        [InlineData(nameof(IdentityOptions.Prefix), "PREFIX")]
        [InlineData(nameof(IdentityOptions.Prefix), "F_R")]
        [InlineData(nameof(IdentityOptions.Length), "4")]
        [InlineData(nameof(IdentityOptions.Length), "30")]
        [InlineData(nameof(IdentityOptions.Lifetime), "0")]
        [InlineData(nameof(IdentityOptions.CreationRate), "0")]
        [InlineData(nameof(IdentityOptions.Nodes), "0")]
        [InlineData(nameof(IdentityOptions.Separator), "A")]
        public void Options_ForASettingOutOfRange_ItShould_BeRefusedNamingIt(string setting, string value)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();

            switch (setting)
            {
                case nameof(IdentityOptions.Prefix): options.Prefix = value; break;
                case nameof(IdentityOptions.Length): options.Length = int.Parse(value); break;   // 4: the prefix and separator leave no suffix; 30: a suffix of 26 > 25 Crockford characters
                case nameof(IdentityOptions.Lifetime): options.Lifetime = TimeSpan.Zero; break;
                case nameof(IdentityOptions.CreationRate): options.CreationRate = int.Parse(value); break;
                case nameof(IdentityOptions.Nodes): options.Nodes = int.Parse(value); break;
                case nameof(IdentityOptions.Separator): options.Separator = value[0]; break;   // a Crockford character
            }

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            Assert.Contains(setting, exception.Message);
        }

        // T010: a prefix and separator that fill the length say so
        [Fact]
        public void Options_ForALengthFilledByThePrefix_ItShould_SayNoSuffixIsLeft()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Length = 4;

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            Assert.Contains("prefix 'FOR' is 3 characters plus the separator '-'", exception.Message);
            Assert.Contains("no character", exception.Message);
        }

        // T011 - clarification 1 / FR-003: a lifetime already ended at the epoch is refused when the options lock
        [Fact]
        public void Options_ForALifetimeAlreadyEnded_ItShould_SaySetALaterEpoch()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Lifetime = TimeSpan.FromHours(12);
            ManualTimeProvider clock = new(IdentityFixtures.Epoch.AddDays(2));

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, clock));

            // Assert
            Assert.Contains("2026-01-01", exception.Message);
            Assert.Contains("2026-01-01T12:00:00", exception.Message);
            Assert.Contains("set a later epoch", exception.Message);
        }

        // T011 - R5: a clock before the epoch is refused
        [Fact]
        public void Options_ForAClockBeforeTheEpoch_ItShould_BeRefused()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            ManualTimeProvider clock = new(IdentityFixtures.Epoch.AddSeconds(-1));

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, clock));

            // Assert
            Assert.Contains("epoch", exception.Message);
        }

        private static void AssertLocked(Action set)
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(set);
            Assert.Contains("locked", exception.Message);
        }

        private static void AssertInOrder(string message, params string[] parts)
        {
            int at = 0;

            foreach (string part in parts)
            {
                int found = message.IndexOf(part, at, StringComparison.Ordinal);
                Assert.True(found >= 0, $"'{part}' after position {at} in: {message}");
                at = found + part.Length;
            }
        }
    }
}
