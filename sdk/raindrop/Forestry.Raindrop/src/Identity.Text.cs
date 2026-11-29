using System.Diagnostics.CodeAnalysis;

namespace Forestry.Raindrop
{
    /// <summary>
    /// Writing and reading an identity's text (research R3, R10, R11)
    /// </summary>
    public readonly partial struct Identity
    {
        /// <summary>
        /// The identity's text: its prefix, its separator (only with a prefix) and its suffix, most significant
        /// character first; empty for <see langword="default"/>
        /// </summary>
        public override string ToString()
        {
            if (_suffixLength == 0)
            {
                return "";
            }

            int separator = _prefixLength > 0 && _separator != '\0' ? 1 : 0;

            return string.Create(_prefixLength + separator + _suffixLength, this, static (destination, identity) =>
            {
                for (int i = 0; i < identity._prefixLength; i++)
                {
                    uint code = (identity._prefix >> (6 * (4 - i))) & 63;
                    destination[i] = code <= 10 ? (char)('0' + code - 1) : (char)('A' + code - 11);
                }

                int at = identity._prefixLength;

                if (at > 0 && identity._separator != '\0')
                {
                    destination[at++] = identity._separator;
                }

                IdentityCodec.For(identity._alphabet).Write(identity._suffix, destination[at..]);
            });
        }

        /// <summary>
        /// Read <paramref name="text"/> written with <paramref name="options"/> (locking them): surrounding
        /// whitespace ignored, lower case accepted, and for Crockford I and L read as 1 and O as 0
        /// </summary>
        /// <exception cref="FormatException">The text is not an identity of these options; the message names the
        /// character and its position, or what was expected</exception>
        /// <exception cref="InvalidOperationException">The options cannot hold what they ask for</exception>
        public static Identity Parse(string text, IdentityOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            if (!TryParse(text, options.Layout, out Identity identity, out string? error))
            {
                throw new FormatException(error);
            }

            return identity;
        }

        /// <summary>
        /// Read <paramref name="text"/> written with <paramref name="options"/> (locking them), or false
        /// </summary>
        public static bool TryParse([NotNullWhen(true)] string? text, IdentityOptions options, out Identity identity)
        {
            ArgumentNullException.ThrowIfNull(options);

            return TryParse(text, options.Layout, out identity, out _);
        }

        /// <summary>
        /// The node that made this identity, read with the <paramref name="options"/> it was made with
        /// </summary>
        public int GetNode(IdentityOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            IdentityLayout layout = options.Layout;
            UInt128 mask = (UInt128.One << layout.NodeBits) - 1;
            return (int)((_suffix >> (layout.CounterBits + layout.FillerBits)) & mask);
        }

        private static bool TryParse(string? text, IdentityLayout layout, out Identity identity, [NotNullWhen(false)] out string? error)
        {
            identity = default;
            ReadOnlySpan<char> span = text.AsSpan().Trim();

            if (span.IsEmpty)
            {
                error = Messages.Format(Messages.Empty, layout.Length);
                return false;
            }

            if (span.Length != layout.Length)
            {
                error = Messages.Format(Messages.WrongLength, text, span.Length, layout.Length, Expected(layout));
                return false;
            }

            int prefixLength = layout.Prefix.Length;

            if (!span[..prefixLength].Equals(layout.Prefix, StringComparison.OrdinalIgnoreCase))
            {
                error = Messages.Format(Messages.WrongPrefix, text, layout.Prefix);
                return false;
            }

            int at = prefixLength;

            if (layout.Separator is { } separator)
            {
                if (span[at] != separator)
                {
                    error = Messages.Format(Messages.WrongSeparator, text, span[at], at + 1, separator);
                    return false;
                }

                at++;
            }

            if (!layout.Codec.TryRead(span[at..], layout.SuffixBits, out UInt128 value, out int invalidIndex))
            {
                error = invalidIndex >= 0
                    ? Messages.Format(Messages.WrongCharacter, text, span[at + invalidIndex], OriginalPosition(text!, span, at + invalidIndex), layout.Codec.Name)
                    : Messages.Format(Messages.TooLarge, text, layout.SuffixBits);
                return false;
            }

            identity = new Identity(layout, value);
            error = null;
            return true;
        }

        /// <summary>
        /// A 1-based position in the text as given, before trimming
        /// </summary>
        private static int OriginalPosition(string text, ReadOnlySpan<char> trimmed, int index) =>
            text.AsSpan().IndexOf(trimmed) + index + 1;

        private static string Expected(IdentityLayout layout) => layout.Prefix.Length == 0
            ? Messages.Plural(layout.SuffixCharacters, "suffix character")
            : layout.Separator is { } separator
                ? Messages.Format("prefix '{0}', separator '{1}', {2}", layout.Prefix, separator, Messages.Plural(layout.SuffixCharacters, "suffix character"))
                : Messages.Format("prefix '{0}', {1}", layout.Prefix, Messages.Plural(layout.SuffixCharacters, "suffix character"));
    }
}
