using System.Numerics;

namespace Forestry.Raindrop
{
    /// <summary>
    /// The layout computed from locked options (research R8): characters for the prefix, separator and suffix,
    /// the suffix's bits, and how they split into time, node, counter and filler, most significant first
    /// </summary>
    internal sealed class IdentityLayout
    {
        private IdentityLayout(IdentityOptions options, IdentityCodec codec, string prefix, uint packedPrefix, char? separator, int suffixCharacters,
            int suffixBits, bool milliseconds, int timeBits, int nodeBits, int counterBits, long lifetimeUnits, long ratePerUnit)
        {
            Codec = codec;
            Prefix = prefix;
            PackedPrefix = packedPrefix;
            Separator = separator;
            Length = options.Length;
            SuffixCharacters = suffixCharacters;
            SuffixBits = suffixBits;
            Milliseconds = milliseconds;
            TimeBits = timeBits;
            NodeBits = nodeBits;
            CounterBits = counterBits;
            FillerBits = suffixBits - timeBits - nodeBits - counterBits;
            Nodes = options.Nodes;
            Epoch = options.Epoch;
            Lifetime = options.Lifetime;
            LifetimeUnits = lifetimeUnits;
            RatePerUnit = ratePerUnit;
        }

        public IdentityCodec Codec { get; }

        /// <summary>
        /// The prefix as written, upper case
        /// </summary>
        public string Prefix { get; }

        public uint PackedPrefix { get; }

        /// <summary>
        /// The separator written between prefix and suffix; null without a prefix or without a separator
        /// </summary>
        public char? Separator { get; }

        public int Length { get; }

        public int SuffixCharacters { get; }

        public int SuffixBits { get; }

        /// <summary>
        /// Time in milliseconds rather than seconds, when seconds do not fit
        /// </summary>
        public bool Milliseconds { get; }

        public int TimeBits { get; }

        public int NodeBits { get; }

        public int CounterBits { get; }

        public int FillerBits { get; }

        public int Nodes { get; }

        public DateTimeOffset Epoch { get; }

        public TimeSpan Lifetime { get; }

        /// <summary>
        /// The lifetime in time units; a later unit is past the lifetime's end
        /// </summary>
        public long LifetimeUnits { get; }

        /// <summary>
        /// Identities per time unit and node
        /// </summary>
        public long RatePerUnit { get; }

        public long TicksPerUnit => Milliseconds ? TimeSpan.TicksPerMillisecond : TimeSpan.TicksPerSecond;

        /// <summary>
        /// The layout of <paramref name="options"/>, or every problem in one message
        /// </summary>
        public static IdentityLayout Create(IdentityOptions options)
        {
            List<string> problems = [];
            IdentityCodec codec = IdentityCodec.For(options.Alphabet);
            string prefix = (options.Prefix ?? "").ToUpperInvariant();
            uint packedPrefix = 0;

            if (prefix.Length > 5)
            {
                problems.Add(Messages.Format(Messages.PrefixTooLong, options.Prefix, prefix.Length));
            }
            else if (!TryPackPrefix(prefix, out packedPrefix, out char invalid))
            {
                problems.Add(Messages.Format(Messages.PrefixCharacter, options.Prefix, invalid));
            }

            char? separator = prefix.Length > 0 ? options.Separator : null;

            if (options.Separator is { } candidate && (char.IsAsciiLetterOrDigit(candidate) || codec.Contains(candidate) || char.IsControl(candidate)))
            {
                problems.Add(Messages.Format(Messages.SeparatorCharacter, candidate, codec.Name));
            }

            if (options.Lifetime <= TimeSpan.Zero)
            {
                problems.Add(Messages.Format(Messages.Lifetime, options.Lifetime));
            }

            if (options.CreationRate < 1)
            {
                problems.Add(Messages.Format(Messages.CreationRate, options.CreationRate));
            }

            if (options.Nodes < 1)
            {
                problems.Add(Messages.Format(Messages.Nodes, options.Nodes));
            }

            int separatorCharacters = separator is null ? 0 : 1;
            int suffixCharacters = options.Length - prefix.Length - separatorCharacters;
            string taken = prefix.Length == 0 ? Messages.NoPrefix
                : separator is { } s ? Messages.Format(Messages.PrefixAndSeparator, prefix, prefix.Length, s)
                : Messages.Format(Messages.PrefixOnly, prefix, prefix.Length);

            if (suffixCharacters <= 0)
            {
                problems.Add(Messages.Format(Messages.NoSuffix, options.Length, taken));
            }
            else if (suffixCharacters > codec.LongestSuffix)
            {
                problems.Add(Messages.Format(Messages.SuffixTooLong, options.Length, taken, suffixCharacters, codec.Name, codec.LongestSuffix));
            }

            if (problems.Count > 0)
            {
                throw new InvalidOperationException(Messages.Format(Messages.NotFit, string.Join(" ", problems)));
            }

            int suffixBits = codec.SuffixBits(suffixCharacters);
            int nodeBits = BitLength(options.Nodes - 1);
            long secondUnits = Units(options.Lifetime, TimeSpan.TicksPerSecond);
            long millisecondUnits = Units(options.Lifetime, TimeSpan.TicksPerMillisecond);
            long ratePerMillisecond = (options.CreationRate + 999L) / 1000;
            int secondsNeed = BitLength(secondUnits) + nodeBits + BitLength(options.CreationRate - 1L);
            int millisecondsNeed = BitLength(millisecondUnits) + nodeBits + BitLength(ratePerMillisecond - 1);

            if (secondsNeed <= suffixBits)
            {
                return new(options, codec, prefix, packedPrefix, separator, suffixCharacters, suffixBits, false,
                    BitLength(secondUnits), nodeBits, BitLength(options.CreationRate - 1L), secondUnits, options.CreationRate);
            }

            if (millisecondsNeed <= suffixBits)
            {
                return new(options, codec, prefix, packedPrefix, separator, suffixCharacters, suffixBits, true,
                    BitLength(millisecondUnits), nodeBits, BitLength(ratePerMillisecond - 1), millisecondUnits, ratePerMillisecond);
            }

            int need = Math.Min(secondsNeed, millisecondsNeed);
            int shortest = Enumerable.Range(1, codec.LongestSuffix).FirstOrDefault(length => codec.SuffixBits(length) >= need);
            string advice = shortest > 0
                ? Messages.Format(Messages.Shortest, shortest, options.Length - suffixCharacters + shortest)
                : Messages.Format(Messages.NoneLongEnough, codec.Name, codec.LongestSuffix, codec.SuffixBits(codec.LongestSuffix));

            throw new InvalidOperationException(Messages.Format(Messages.NotFit, Messages.Format(Messages.TooSmall,
                options.Length, taken, suffixCharacters, codec.Name, suffixBits, Messages.Duration(options.Lifetime), options.CreationRate,
                options.Nodes, options.Nodes == 1 ? "node" : "nodes", Messages.Plural(need, "bit"), advice)));
        }

        /// <summary>
        /// The prefix packed 6 bits per character, the first character most significant, codes 1-36 (0 for no
        /// character), so packed prefixes compare like their text
        /// </summary>
        public static bool TryPackPrefix(ReadOnlySpan<char> prefix, out uint packed, out char invalid)
        {
            packed = 0;
            invalid = default;

            for (int i = 0; i < 5; i++)
            {
                uint code = 0;

                if (i < prefix.Length)
                {
                    char character = char.ToUpperInvariant(prefix[i]);
                    code = character is >= '0' and <= '9' ? (uint)(character - '0' + 1)
                        : character is >= 'A' and <= 'Z' ? (uint)(character - 'A' + 11)
                        : 0;

                    if (code == 0)
                    {
                        invalid = prefix[i];
                        return false;
                    }
                }

                packed = (packed << 6) | code;
            }

            return true;
        }

        /// <summary>
        /// Whole time units in <paramref name="lifetime"/>
        /// </summary>
        private static long Units(TimeSpan lifetime, long ticksPerUnit) => Math.Max(1, lifetime.Ticks / ticksPerUnit);

        /// <summary>
        /// Bits needed for values 0 to <paramref name="value"/>: 0 for 0
        /// </summary>
        public static int BitLength(long value) => value <= 0 ? 0 : 64 - BitOperations.LeadingZeroCount((ulong)value);
    }
}
