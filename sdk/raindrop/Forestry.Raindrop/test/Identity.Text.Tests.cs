using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: writing and reading identities (FR-014 to FR-017, clarification 2; tasks.md T015)
    /// </summary>
    public sealed partial class IdentityTests
    {
        // T015 - FR-014 / FR-015: round trips with prefix and separator, prefix only, neither
        [Theory]
        [InlineData("FOR", '-', 12)]
        [InlineData("FOR", null, 11)]
        [InlineData("", null, 8)]
        [InlineData("", '-', 8)]
        public void Text_ForCrockfordIdentities_ItShould_ReadBackEqual(string prefix, char? separator, int length)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Prefix = prefix;
            options.Separator = separator;
            options.Length = length;
            IdentityFactory factory = new(options, 3, IdentityFixtures.Clock());
            Identity identity = factory.NewIdentity();

            // Act
            string text = identity.ToString();
            Identity read = Identity.Parse(text, options);

            // Assert
            Assert.Equal(length, text.Length);
            Assert.StartsWith(prefix.Length > 0 && separator is { } s ? $"{prefix}{s}" : prefix, text);   // the separator only with a prefix (R10)
            Assert.Equal(identity, read);
            Assert.Equal(3, read.GetNode(options));
        }

        // T015 - FR-016: surrounding whitespace ignored, lower case read
        [Fact]
        public void Text_WithWhitespaceAndLowerCase_ItShould_ReadBackEqual()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            Identity identity = new IdentityFactory(options, 0, IdentityFixtures.Clock()).NewIdentity();

            // Act
            Identity read = Identity.Parse($"  {identity.ToString().ToLowerInvariant()}\t", options);

            // Assert
            Assert.Equal(identity, read);
        }

        // T015 - clarification 2 / FR-016: I and L read as 1, O as 0
        [Theory]
        [InlineData("FOR-0000001I", "FOR-00000011")]
        [InlineData("FOR-0000001l", "FOR-00000011")]
        [InlineData("FOR-L0000000", "FOR-10000000")]
        [InlineData("FOR-0000000O", "FOR-00000000")]
        [InlineData("FOR-o0000000", "FOR-00000000")]
        public void Text_ForCrockfordsForgivenLetters_ItShould_ReadThemAsDigits(string forgiven, string exact)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            _ = new IdentityFactory(options, 0, IdentityFixtures.Clock());

            // Act
            Identity read = Identity.Parse(forgiven, options);

            // Assert
            Assert.Equal(Identity.Parse(exact, options), read);
            Assert.Equal(exact, read.ToString());
        }

        // T015 - clarification 2 / FR-016: U is refused, naming it and its position
        [Theory]
        [InlineData("FOR-000U0000", 'U', 8)]
        [InlineData("FOR-0000000u", 'u', 12)]
        [InlineData("FOR-0000#000", '#', 9)]
        public void Text_ForACharacterOutsideCrockford_ItShould_FailNamingIt(string text, char character, int position)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();

            // Act
            FormatException exception = Assert.Throws<FormatException>(() => Identity.Parse(text, options));

            // Assert
            Assert.Contains($"'{character}'", exception.Message);
            Assert.Contains(position.ToString(), exception.Message);
            Assert.False(Identity.TryParse(text, options, out _));
        }

        // T015 - FR-015: a wrong length or prefix fails
        [Theory]
        [InlineData("FOR-0000000", "12")]
        [InlineData("FOR-000000000", "12")]
        [InlineData("BAR-00000000", "FOR")]
        [InlineData("FOR_00000000", "-")]
        public void Text_ForAWrongLengthPrefixOrSeparator_ItShould_FailSayingWhatWasExpected(string text, string expected)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();

            // Act
            FormatException exception = Assert.Throws<FormatException>(() => Identity.Parse(text, options));

            // Assert
            Assert.Contains(expected, exception.Message);
            Assert.False(Identity.TryParse(text, options, out _));
        }

        // T015 - FR-015: TryParse never throws for text that cannot be read
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Text_ForNoText_ItShould_NotBeRead(string? text)
        {
            // Act
            bool read = Identity.TryParse(text, IdentityFixtures.Sample(), out Identity identity);

            // Assert
            Assert.False(read);
            Assert.Equal(default, identity);
        }

        // T033 - US2-2: digit identities round trip, without prefix and separator, and with a prefix and no separator
        [Theory]
        [InlineData("", 8)]
        [InlineData("CTR", 11)]
        public void Text_ForDigitIdentities_ItShould_ReadBackEqual(string prefix, int length)
        {
            // Arrange
            IdentityOptions options = ContractNumbers(IdentityFixtures.Now);
            options.Prefix = prefix;
            options.Length = length;
            Identity identity = new IdentityFactory(options, 0, IdentityFixtures.Clock()).NewIdentity();

            // Act
            string text = identity.ToString();
            Identity read = Identity.Parse(text, options);

            // Assert
            Assert.Matches($"^{prefix}[0-9]{{8}}$", text);
            Assert.Equal(identity, read);
        }

        // T033 - US2-4 / FR-016: a character that is not a digit fails, naming it and its position
        [Fact]
        public void Text_ForALetterInADigitIdentity_ItShould_FailNamingIt()
        {
            // Arrange
            IdentityOptions options = ContractNumbers(IdentityFixtures.Now);

            // Act
            FormatException exception = Assert.Throws<FormatException>(() => Identity.Parse("1234567A", options));

            // Assert
            Assert.Contains("'A' at position 8", exception.Message);
            Assert.Contains("digit", exception.Message);
        }

        // T033 - R3: 8 digits above 2^26 were not made with these options
        [Fact]
        public void Text_ForDigitsAboveTheSuffixsBits_ItShould_Fail()
        {
            // Arrange
            IdentityOptions options = ContractNumbers(IdentityFixtures.Now);

            // Act
            FormatException exception = Assert.Throws<FormatException>(() => Identity.Parse("99999999", options));

            // Assert
            Assert.Contains("26 bits", exception.Message);
            Assert.True(Identity.TryParse("67108863", options, out _), "2^26 - 1 is the largest");
            Assert.False(Identity.TryParse("67108864", options, out _));
        }

        // T040 - US3-1 / US3-2: full-alphabet and letter identities round trip
        [Theory]
        [InlineData(IdentityAlphabet.Full, 12)]
        [InlineData(IdentityAlphabet.Letters, 13)]
        public void Text_ForFullAndLetterIdentities_ItShould_ReadBackEqual(IdentityAlphabet alphabet, int length)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Alphabet = alphabet;
            options.Length = length;
            Identity identity = new IdentityFactory(options, 9, IdentityFixtures.Clock()).NewIdentity();

            // Act
            Identity read = Identity.Parse(identity.ToString().ToLowerInvariant(), options);

            // Assert
            Assert.Equal(identity, read);
            Assert.Equal(9, read.GetNode(options));
        }

        // T040 - US3-3 / FR-016: text in one alphabet read with another's fails, unless every character belongs to
        // both; then it is another identity (moved from T016)
        [Fact]
        public void Text_InOneAlphabetReadWithAnothers_ItShould_FailOrBeAnotherIdentity()
        {
            // Arrange
            IdentityOptions crockford = IdentityFixtures.Sample();
            IdentityOptions full = IdentityFixtures.Sample();
            full.Alphabet = IdentityAlphabet.Full;
            IdentityOptions letters = IdentityFixtures.Sample();
            letters.Alphabet = IdentityAlphabet.Letters;
            letters.Length = 13;

            // Act
            Identity asCrockford = Identity.Parse("FOR-0000000Z", crockford);
            Identity asFull = Identity.Parse("FOR-0000000Z", full);

            // Assert
            Assert.NotEqual(asCrockford, asFull);
            Assert.Equal("FOR-0000000Z", asFull.ToString());
            Assert.False(Identity.TryParse("FOR-0000000ZA", letters, out _), "a digit is not a letter");
            Assert.False(Identity.TryParse("FOR-0000000U", crockford, out _), "U is not one of Crockford's");
            Assert.True(Identity.TryParse("FOR-0000000U", full, out _), "U is one of the full alphabet's");
        }

        // T040 - clarification 2: only Crockford forgives; in the full alphabet I, L and O are their own letters
        [Fact]
        public void Text_ForILAndOInTheFullAlphabet_ItShould_ReadThemAsLetters()
        {
            // Arrange
            IdentityOptions full = IdentityFixtures.Sample();
            full.Alphabet = IdentityAlphabet.Full;

            // Act
            Identity letters = Identity.Parse("FOR-0000ILOU", full);
            Identity digits = Identity.Parse("FOR-00001100", full);

            // Assert
            Assert.NotEqual(digits, letters);
            Assert.Equal("FOR-0000ILOU", letters.ToString());
        }
    }
}
