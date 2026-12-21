using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, the tools (#199): <see cref="Identification.Create"/> joins a machine reference and its keys
    /// with <c>_</c> (tasks.md T019, FR-014, R25)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); fails until T027 builds <c>Create</c>. The values are
    /// handwritten, not taken from a document.
    /// </remarks>
    public sealed class IdentificationCreateTests
    {
        // T019 - FR-014: a stem is the machine reference and its stem key
        [Fact]
        public void Create_WithOneKey_ItShould_JoinTheMachineReferenceAndTheKey()
        {
            // Arrange
            const string machine = "M";

            // Act
            string id = Identification.Create(machine, 619254);

            // Assert
            Assert.Equal("M_619254", id);
        }

        // T019 - FR-014: a log adds its log key after the stem key, in the order given
        [Fact]
        public void Create_WithTwoKeys_ItShould_JoinTheKeysInOrder()
        {
            // Arrange
            const string machine = "M";

            // Act
            string id = Identification.Create(machine, 619254, 3);

            // Assert
            Assert.Equal("M_619254_3", id);
        }

        // T019 - R25: keys are written in the invariant culture, whatever the thread's culture
        [Fact]
        public void Create_UnderAnotherCulture_ItShould_WriteTheKeysInvariantly()
        {
            // Arrange
            System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ar-SA");

            try
            {
                // Act
                string id = Identification.Create("M", 1234567, 0);

                // Assert
                Assert.Equal("M_1234567_0", id);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previous;
            }
        }

        // T019 - S0, spec edge case: a machine reference holding the delimiter is used as written, never reformatted
        [Fact]
        public void Create_WithTheDelimiterInTheMachineReference_ItShould_KeepItAsWritten()
        {
            // Arrange
            const string machine = "M_1";

            // Act
            string id = Identification.Create(machine, 2);

            // Assert
            Assert.Equal("M_1_2", id);
        }

        // Spec 004 T004 - FR-003, R41: a load key of 18 digits, which an int cannot hold, keeps every digit
        [Fact]
        public void Create_WithAnEighteenDigitKey_ItShould_KeepEveryDigit()
        {
            // Arrange
            const long loadKey = 202601020304050607;

            // Act
            string id = Identification.Create("M", loadKey, 2);

            // Assert
            Assert.Equal("M_202601020304050607_2", id);
        }

        // Spec 004 T004 - R41: the longest key a long can hold fits too
        [Theory]
        [InlineData(long.MaxValue, "M_9223372036854775807_9223372036854775807")]
        [InlineData(long.MinValue, "M_-9223372036854775808_-9223372036854775808")]
        public void Create_WithTheLongestKeys_ItShould_WriteThemWhole(long key, string expected)
        {
            // Arrange, Act
            string id = Identification.Create("M", key, key);

            // Assert
            Assert.Equal(expected, id);
        }

        // Spec 004 T004 - SC-006, R41: a key gives the same text as an int and as a long, so no Id changes
        [Theory]
        [InlineData(0)]
        [InlineData(619254)]
        [InlineData(int.MaxValue)]
        public void Create_WithTheSameKeyAsIntAndLong_ItShould_GiveTheSameText(int key)
        {
            // Arrange
            string asInt = Identification.Create("M", key, 3);

            // Act
            string asLong = Identification.Create("M", (long)key, 3L);

            // Assert
            Assert.Equal(asInt, asLong);
        }

        // Spec 004 T004 - FR-014 of spec 003: long keys need a machine reference too
        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Create_WithLongKeysAndNoMachineReference_ItShould_Throw(string? machine)
        {
            // Arrange, Act
            Exception thrown = Record.Exception(() => Identification.Create(machine!, 1L));

            // Assert
            Assert.IsAssignableFrom<ArgumentException>(thrown);
        }

        // T019 - R25: the delimiter is the underscore
        [Fact]
        public void Delimiter_ItShould_BeTheUnderscore()
        {
            // Arrange, Act
            char delimiter = Identification.Delimiter;

            // Assert
            Assert.Equal('_', delimiter);
        }

        // T019 - FR-014: without a machine reference there is no identification
        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Create_WithoutAMachineReference_ItShould_Throw(string? machine)
        {
            // Arrange, Act
            Exception thrown = Record.Exception(() => Identification.Create(machine!, 1));

            // Assert
            Assert.IsAssignableFrom<ArgumentException>(thrown);
        }
    }
}
