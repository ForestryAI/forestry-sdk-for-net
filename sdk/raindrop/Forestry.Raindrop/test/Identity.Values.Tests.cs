using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: identities as values: equality, ordering, hashing (FR-018, FR-019, R11; tasks.md T016)
    /// </summary>
    public sealed partial class IdentityTests
    {
        // T016 - FR-019: equal identities are equal and hash equally
        [Fact]
        public void Values_ForTheSameText_ItShould_BeEqualWithEqualHashes()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            Identity identity = new IdentityFactory(options, 0, IdentityFixtures.Clock()).NewIdentity();

            // Act
            Identity read = Identity.Parse(identity.ToString(), options);

            // Assert
            Assert.True(identity == read);
            Assert.False(identity != read);
            Assert.True(identity.Equals((object)read));
            Assert.Equal(identity.GetHashCode(), read.GetHashCode());
            Assert.Equal(0, identity.CompareTo(read));
        }

        // T016 - FR-019 / R11: a different prefix or suffix is a different identity (a different alphabet: US3, T040)
        [Fact]
        public void Values_ForADifferentPrefixOrSuffix_ItShould_NotBeEqual()
        {
            // Arrange
            IdentityOptions crockford = IdentityFixtures.Sample();
            IdentityOptions other = IdentityFixtures.Sample();
            other.Prefix = "BAR";

            // Act
            Identity identity = Identity.Parse("FOR-00000001", crockford);
            Identity otherPrefix = Identity.Parse("BAR-00000001", other);
            Identity otherSuffix = Identity.Parse("FOR-00000002", crockford);

            // Assert
            Assert.NotEqual(identity, otherPrefix);
            Assert.NotEqual(identity, otherSuffix);
        }

        // T016 - R11: ordered by prefix, then suffix
        [Fact]
        public void Values_ForTwoIdentities_ItShould_OrderByPrefixThenSuffix()
        {
            // Arrange
            IdentityOptions bar = IdentityFixtures.Sample();
            bar.Prefix = "BAR";
            IdentityOptions foo = IdentityFixtures.Sample();

            // Act
            Identity bar9 = Identity.Parse("BAR-0000000Z", bar);
            Identity for1 = Identity.Parse("FOR-00000001", foo);
            Identity for2 = Identity.Parse("FOR-00000002", foo);

            // Assert
            Assert.True(bar9 < for1);
            Assert.True(for1 < for2);
            Assert.True(for2 > for1);
            Assert.True(for1 <= Identity.Parse("FOR-00000001", foo));
            Assert.True(for2 >= for1);
            Assert.True(for1.CompareTo(for2) < 0);
        }

        // T016 - R11: the separator is formatting, not identity
        [Fact]
        public void Values_ForTheSameIdentityWithAnotherSeparator_ItShould_BeEqual()
        {
            // Arrange
            IdentityOptions dash = IdentityFixtures.Sample();
            IdentityOptions none = IdentityFixtures.Sample();
            none.Separator = null;
            none.Length = 11;

            // Act
            Identity withDash = Identity.Parse("FOR-00000001", dash);
            Identity withoutSeparator = Identity.Parse("FOR00000001", none);

            // Assert
            Assert.Equal(withDash, withoutSeparator);
            Assert.Equal("FOR-00000001", withDash.ToString());
            Assert.Equal("FOR00000001", withoutSeparator.ToString());
        }

        // T016: the default identity compares and hashes without throwing
        [Fact]
        public void Values_ForTheDefaultIdentity_ItShould_CompareAndHash()
        {
            // Arrange
            Identity empty = default;

            // Act
            int hash = empty.GetHashCode();

            // Assert
            Assert.Equal(empty, default(Identity));
            Assert.Equal(hash, default(Identity).GetHashCode());
            Assert.Equal(0, empty.CompareTo(default));
        }
    }
}
