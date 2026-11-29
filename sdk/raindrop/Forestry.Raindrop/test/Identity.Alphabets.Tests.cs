using System.Diagnostics;
using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: the alphabets: their characters, the bits a suffix holds, and time order (US2, US3,
    /// FR-011 to FR-013, R2; tasks.md T032, T034, T039)
    /// </summary>
    /// <remarks>
    /// Test shells written before each story's review gate (C5): digits for US2 (T037), the full alphabet and
    /// letters only for US3 (T043).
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

        // T039 - US3-1 / US3-2 / quickstart 7: each alphabet's identities use only its characters
        [Theory]
        [InlineData(IdentityAlphabet.Full, 12, "^FOR-[0-9A-Z]{8}$")]
        [InlineData(IdentityAlphabet.Letters, 13, "^FOR-[A-Z]{9}$")]
        public void Alphabets_ForTheFullAlphabetAndLetters_ItShould_UseOnlyTheirCharacters(IdentityAlphabet alphabet, int length, string pattern)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Alphabet = alphabet;
            options.Length = length;
            ManualTimeProvider clock = new(IdentityFixtures.Now) { AutoAdvance = TimeSpan.FromSeconds(1) };
            IdentityFactory factory = new(options, 63, clock);

            // Act
            string[] texts = [.. Enumerable.Range(0, 1000).Select(_ => factory.NewIdentity().ToString())];

            // Assert
            Assert.All(texts, text => Assert.Matches(pattern, text));
            Assert.Equal(texts, texts.Order(StringComparer.Ordinal));
            Assert.Contains(texts, text => text[4..].Any(character => character is >= 'A' and <= 'Z'));
        }

        // T039 - US3-1: the full alphabet holds in 8 characters what needs 9 in Crockford's
        [Fact]
        public void Alphabets_ForFortyOneBits_ItShould_FitIn8FullCharactersButNot8Crockford()
        {
            // Arrange: 17 years (29 bits), 64 per second (6) and 64 nodes (6)
            IdentityOptions crockford = IdentityFixtures.Sample();
            crockford.CreationRate = 64;
            IdentityOptions full = IdentityFixtures.Sample();
            full.CreationRate = 64;
            full.Alphabet = IdentityAlphabet.Full;

            // Act
            InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(crockford, 0, IdentityFixtures.Clock()));
            IdentityFactory fits = new(full, 0, IdentityFixtures.Clock());

            // Assert
            Assert.Contains("8 Crockford characters hold 40 bits", refused.Message);
            Assert.Contains("9 characters (an identity of 13)", refused.Message);
            Assert.True(fits.Options.IsReadOnly);
        }

        // T039 - FR-012 / R2: the whole bits the full alphabet and letters hold, and their longest suffixes
        [Theory]
        [InlineData(IdentityAlphabet.Full, 8, 41, 24, 124)]
        [InlineData(IdentityAlphabet.Letters, 8, 37, 27, 126)]
        [InlineData(IdentityAlphabet.Crockford, 8, 40, 25, 125)]
        public void Alphabets_ForEachAlphabet_ItShould_HoldItsWholeBits(IdentityAlphabet alphabet, int length, int bits, int longest, int longestBits)
        {
            // Act
            IdentityCodec codec = IdentityCodec.For(alphabet);

            // Assert
            Assert.Equal(bits, codec.SuffixBits(length));
            Assert.Equal(longest, codec.LongestSuffix);
            Assert.Equal(longestBits, codec.SuffixBits(longest));
        }

        // T039 - FR-012: a suffix one longer than the longest is refused
        [Theory]
        [InlineData(IdentityAlphabet.Full, 25, "full-alphabet suffixes hold at most 24 characters")]
        [InlineData(IdentityAlphabet.Letters, 28, "letter suffixes hold at most 27 characters")]
        public void Alphabets_ForASuffixLongerThanTheLongest_ItShould_BeRefused(IdentityAlphabet alphabet, int length, string expected)
        {
            // Arrange
            IdentityOptions options = new() { Alphabet = alphabet, Length = length };

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => new IdentityFactory(options, 0, IdentityFixtures.Clock()));

            // Assert
            Assert.Contains(expected, exception.Message);
        }
    }
}
