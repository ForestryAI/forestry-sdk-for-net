using System.Numerics;

namespace Forestry.Raindrop
{
    /// <summary>
    /// How one alphabet writes and reads a suffix's value (research R2, R3): its characters in ASCII order,
    /// its base, and how many whole bits a suffix of a given length holds
    /// </summary>
    /// <remarks>
    /// A value is written most significant character first and padded with the alphabet's first character,
    /// so text compares like the value. Crockford base 32 writes and reads by 5-bit shifts; the other
    /// alphabets divide and multiply by their base.
    /// </remarks>
    internal sealed class IdentityCodec
    {
        private static readonly IdentityCodec s_crockford = new(IdentityAlphabet.Crockford, "Crockford", "0123456789ABCDEFGHJKMNPQRSTVWXYZ");

        private static readonly IdentityCodec s_full = new(IdentityAlphabet.Full, "full-alphabet", "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ");

        private static readonly IdentityCodec s_digits = new(IdentityAlphabet.Digits, "digit", "0123456789");

        private static readonly IdentityCodec s_letters = new(IdentityAlphabet.Letters, "letter", "ABCDEFGHIJKLMNOPQRSTUVWXYZ");

        /// <summary>
        /// Bits a suffix of each length holds, from 0 to <see cref="LongestSuffix"/>
        /// </summary>
        private readonly int[] _bits;

        /// <summary>
        /// Each ASCII character's digit in this alphabet, or -1
        /// </summary>
        private readonly sbyte[] _digits = new sbyte[128];

        private IdentityCodec(IdentityAlphabet alphabet, string name, string characters)
        {
            Alphabet = alphabet;
            Name = name;
            Characters = characters;
            Base = characters.Length;

            List<int> bits = [0];

            for (int length = 1; ; length++)
            {
                int held = (int)(BigInteger.Pow(Base, length).GetBitLength() - 1);

                if (held > 128)
                {
                    break;
                }

                bits.Add(held);
            }

            _bits = [.. bits];
            LongestSuffix = _bits.Length - 1;

            Array.Fill(_digits, (sbyte)-1);

            for (int i = 0; i < characters.Length; i++)
            {
                _digits[characters[i]] = (sbyte)i;
                _digits[char.ToLowerInvariant(characters[i])] = (sbyte)i;
            }

            if (alphabet == IdentityAlphabet.Crockford)
            {
                // Crockford's forgiving read (clarification 2): I and L as 1, O as 0; U stays refused
                _digits['I'] = _digits['i'] = _digits['L'] = _digits['l'] = 1;
                _digits['O'] = _digits['o'] = 0;
            }
        }

        public IdentityAlphabet Alphabet { get; }

        /// <summary>
        /// The alphabet's name in messages, e.g. "4 Crockford characters"
        /// </summary>
        public string Name { get; }

        public string Characters { get; }

        public int Base { get; }

        /// <summary>
        /// The longest suffix whose values fit in 128 bits
        /// </summary>
        public int LongestSuffix { get; }

        public static IdentityCodec For(IdentityAlphabet alphabet) => alphabet switch
        {
            IdentityAlphabet.Crockford => s_crockford,
            IdentityAlphabet.Full => s_full,
            IdentityAlphabet.Digits => s_digits,
            IdentityAlphabet.Letters => s_letters,
            _ => throw new ArgumentOutOfRangeException(nameof(alphabet), alphabet, null)
        };

        /// <summary>
        /// The whole bits a suffix of <paramref name="length"/> characters holds: floor(log2(base^length))
        /// </summary>
        public int SuffixBits(int length) => _bits[length];

        /// <summary>
        /// Whether <paramref name="character"/>, in either case, is one of this alphabet's characters
        /// </summary>
        public bool Contains(char character) => character < 128 && _digits[character] >= 0;

        /// <summary>
        /// Write <paramref name="value"/> into <paramref name="destination"/>, most significant character first
        /// </summary>
        public void Write(UInt128 value, Span<char> destination)
        {
            if (Alphabet == IdentityAlphabet.Crockford)
            {
                for (int i = destination.Length - 1; i >= 0; i--)
                {
                    destination[i] = Characters[(int)(value & 31)];
                    value >>= 5;
                }

                return;
            }

            RefuseUntilImplemented();
            UInt128 divisor = (uint)Base;

            for (int i = destination.Length - 1; i >= 0; i--)
            {
                (value, UInt128 remainder) = UInt128.DivRem(value, divisor);
                destination[i] = Characters[(int)remainder];
            }
        }

        /// <summary>
        /// The full alphabet and letters only come with spec 001's US3
        /// </summary>
        private void RefuseUntilImplemented()
        {
            if (Alphabet is IdentityAlphabet.Full or IdentityAlphabet.Letters)
            {
                throw new NotImplementedException($"The {Name} alphabet is written and read from spec 001's US3 on.");
            }
        }

        /// <summary>
        /// Read <paramref name="text"/> into <paramref name="value"/>; false with the position of the first
        /// character outside the alphabet, or with -1 when the value needs more than <paramref name="bits"/>
        /// </summary>
        public bool TryRead(ReadOnlySpan<char> text, int bits, out UInt128 value, out int invalidIndex)
        {
            value = 0;
            invalidIndex = -1;

            bool shifts = Alphabet == IdentityAlphabet.Crockford;

            if (!shifts)
            {
                RefuseUntilImplemented();
            }

            for (int i = 0; i < text.Length; i++)
            {
                char character = text[i];
                int digit = character < 128 ? _digits[character] : -1;

                if (digit < 0)
                {
                    invalidIndex = i;
                    return false;
                }

                value = shifts ? (value << 5) | (uint)digit : value * (uint)Base + (uint)digit;
            }

            return bits >= 128 || value >> bits == 0;
        }
    }
}
