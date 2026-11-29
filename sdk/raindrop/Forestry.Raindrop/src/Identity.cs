using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Forestry.Raindrop.Tests")]

namespace Forestry.Raindrop
{
    /// <summary>
    /// A structured identity, unique without external resources: a prefix naming its kind, and a suffix packing
    /// the time since its options' epoch, the node that made it, a counter and random filler
    /// </summary>
    /// <remarks>
    /// <para>
    /// Made by an <see cref="IdentityFactory"/>, or read from text with <see cref="Parse(string, IdentityOptions)"/>.
    /// A value type: comparing and hashing allocate nothing, and writing allocates only the text.
    /// </para>
    /// <para>
    /// Equal when prefix, suffix and alphabet are equal; the separator is how the text is written, not part of
    /// the identity. Ordered by prefix, then suffix, so identities from one factory sort by creation.
    /// </para>
    /// </remarks>
    public readonly partial struct Identity : IEquatable<Identity>, IComparable<Identity>
    {
        /// <summary>
        /// Prefix codes, 6 bits per character, the first most significant (see <see cref="IdentityLayout.TryPackPrefix"/>)
        /// </summary>
        private readonly uint _prefix;

        private readonly UInt128 _suffix;

        /// <summary>
        /// Prefix length (bits 0-7), suffix length (8-15) and alphabet (16-23) in one field, so equality and
        /// hashing compare three values, not five
        /// </summary>
        private readonly uint _shape;

        /// <summary>
        /// The separator written between prefix and suffix, or <c>'\0'</c> for none
        /// </summary>
        private readonly char _separator;

        internal Identity(IdentityLayout layout, UInt128 suffix)
        {
            _prefix = layout.PackedPrefix;
            _suffix = suffix;
            _shape = (uint)layout.Prefix.Length | (uint)layout.SuffixCharacters << 8 | (uint)layout.Codec.Alphabet << 16;
            _separator = layout.Separator ?? '\0';
        }

        private int _prefixLength => (int)(_shape & 0xFF);

        private int _suffixLength => (int)((_shape >> 8) & 0xFF);

        private IdentityAlphabet _alphabet => (IdentityAlphabet)(_shape >> 16);

        /// <summary>
        /// Whether <paramref name="other"/> has the same prefix, suffix and alphabet
        /// </summary>
        public bool Equals(Identity other) =>
            _suffix == other._suffix && _prefix == other._prefix && _shape == other._shape;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Identity other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            // The suffix's low bits carry the filler and counter, its high bits the time: fold both halves in
            ulong hash = ((ulong)_suffix ^ ((ulong)(_suffix >> 64) * 0x9E3779B97F4A7C15UL)) ^ (((ulong)_prefix << 32) | _shape);
            return (int)(hash ^ (hash >> 32));
        }

        /// <summary>
        /// Order by prefix, then suffix (then length and alphabet, so different identities never compare equal)
        /// </summary>
        public int CompareTo(Identity other)
        {
            int compared = _prefix.CompareTo(other._prefix);

            if (compared == 0)
            {
                compared = _suffix.CompareTo(other._suffix);
            }

            if (compared == 0)
            {
                compared = _shape.CompareTo(other._shape);
            }

            return compared;
        }

        /// <summary>
        /// Whether the identities are equal
        /// </summary>
        public static bool operator ==(Identity left, Identity right) => left.Equals(right);

        /// <summary>
        /// Whether the identities differ
        /// </summary>
        public static bool operator !=(Identity left, Identity right) => !left.Equals(right);

        /// <summary>
        /// Whether <paramref name="left"/> sorts before <paramref name="right"/>
        /// </summary>
        public static bool operator <(Identity left, Identity right) => left.CompareTo(right) < 0;

        /// <summary>
        /// Whether <paramref name="left"/> sorts after <paramref name="right"/>
        /// </summary>
        public static bool operator >(Identity left, Identity right) => left.CompareTo(right) > 0;

        /// <summary>
        /// Whether <paramref name="left"/> sorts before or equals <paramref name="right"/>
        /// </summary>
        public static bool operator <=(Identity left, Identity right) => left.CompareTo(right) <= 0;

        /// <summary>
        /// Whether <paramref name="left"/> sorts after or equals <paramref name="right"/>
        /// </summary>
        public static bool operator >=(Identity left, Identity right) => left.CompareTo(right) >= 0;
    }
}
