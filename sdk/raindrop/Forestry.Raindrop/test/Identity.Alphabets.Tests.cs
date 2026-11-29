using System.Diagnostics;
using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: the alphabets: their characters, the bits a suffix holds, and time order (US2, US3,
    /// FR-011 to FR-013, R2; tasks.md T032, T034)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C5). The digits shells build, and fail until US2 writes and
    /// reads digits (T037).
    /// </remarks>
    public sealed partial class IdentityTests
    {
        /// <summary>
        /// #155's masked contract numbers: 8 digits, no prefix, no separator; 12 hours from an epoch an hour ago at
        /// 1,000 per second fill the 26 bits exactly (16 for time, 10 for the counter)
        /// </summary>
        private static IdentityOptions ContractNumbers(DateTimeOffset now) => new()
        {
            Prefix = "",
            Separator = null,
            Alphabet = IdentityAlphabet.Digits,
            Length = 8,
            Epoch = now.AddHours(-1),
            Lifetime = TimeSpan.FromHours(12),
            CreationRate = 1000
        };

        // T032 - US2-1 / SC-003 / quickstart 6: 1,000 contract numbers within one second, on the real clock
        [Fact]
        public void Alphabets_ForContractNumbers_ItShould_GiveAThousand8DigitIdentitiesWithinASecond()
        {
            // Arrange
            IdentityFactory factory = new(ContractNumbers(DateTimeOffset.UtcNow));
            Stopwatch watch = Stopwatch.StartNew();

            // Act
            string[] numbers = [.. Enumerable.Range(0, 1000).Select(_ => factory.NewIdentity().ToString())];
            watch.Stop();

            // Assert
            Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            Assert.All(numbers, number => Assert.Matches("^[0-9]{8}$", number));
            Assert.Equal(numbers.Length, numbers.Distinct().Count());
            Assert.Equal(numbers, numbers.Order(StringComparer.Ordinal));
        }

        // T032 - US2-3 / FR-003a: 17 years do not fit in 8 digits; the message names the shortest length
        [Fact]
        public void Alphabets_ForContractNumbersOver17Years_ItShould_NameTheShortestLength()
        {
            // Arrange
            IdentityOptions options = ContractNumbers(IdentityFixtures.Now);
            options.Lifetime = IdentityFixtures.SeventeenYears;

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            AssertInOrder(exception.Message,
                "there is no prefix",
                "8 of the identity's 8 characters",
                "8 digit characters hold 26 bits",
                "39 bits",
                "12 characters (an identity of 12)");
        }

        // T034 - FR-012 / R2: the whole bits a digit suffix holds, at most 38 digits
        [Theory]
        [InlineData(1, 3)]
        [InlineData(8, 26)]
        [InlineData(12, 39)]
        [InlineData(38, 126)]
        public void Alphabets_ForDigitSuffixes_ItShould_HoldTheWholeBitsOf10ToTheLength(int length, int bits)
        {
            // Act
            IdentityCodec digits = IdentityCodec.For(IdentityAlphabet.Digits);

            // Assert
            Assert.Equal(bits, digits.SuffixBits(length));
            Assert.Equal(38, digits.LongestSuffix);
        }

        // T034 - FR-012: 39 digits are more than 128 bits
        [Fact]
        public void Alphabets_ForA39DigitSuffix_ItShould_BeRefused()
        {
            // Arrange
            IdentityOptions options = new() { Alphabet = IdentityAlphabet.Digits, Length = 39 };

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            Assert.Contains("digit suffixes hold at most 38 characters", exception.Message);
        }
    }
}
