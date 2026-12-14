using System.Buffers;
using System.Text;

namespace Forestry.ADX
{
    /// <summary>
    /// The blob names of manifests, <c>manifest/{identification}/{scope}.json</c> (ADX spec 003, research R5). Every
    /// scope gets its own name: each part is escaped, never merged, then the parts are joined with <c>-</c>
    /// </summary>
    internal static class ManifestNames
    {
        /// <summary>
        /// The folder under the container holding every manifest
        /// </summary>
        public const string Folder = "manifest";

        private const char Joiner = '-';
        private const char Escape = '=';

        private static readonly SearchValues<char> s_kept =
            SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.");

        private static readonly SearchValues<char> s_identification =
            SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789-");

        /// <summary>
        /// The manifest's blob name
        /// </summary>
        /// <param name="identification">The identification's name: <c>a-z</c>, <c>0-9</c> and <c>-</c></param>
        /// <param name="scope">The scope's parts, as written</param>
        /// <exception cref="InvalidOperationException">The identification's name is empty or holds another character</exception>
        public static string Create(string identification, IReadOnlyList<string> scope)
        {
            if (string.IsNullOrEmpty(identification) || identification.AsSpan().ContainsAnyExcept(s_identification))
            {
                throw new InvalidOperationException(
                    $"The identification's name '{identification}' is not a manifest folder: only a-z, 0-9 and - are allowed.");
            }

            StringBuilder name = new($"{Folder}/{identification}/");

            for (int i = 0; i < scope.Count; i++)
            {
                if (i > 0)
                {
                    name.Append(Joiner);
                }

                AppendEscaped(name, scope[i]);
            }

            return name.Append(".json").ToString();
        }

        /// <summary>
        /// One part of a scope, escaped: <c>a-z A-Z 0-9 .</c> kept, every other character <c>=</c> and its UTF-8 bytes
        /// in upper-case hex, e.g. <c>-</c> is <c>=2D</c> and <c>ö</c> is <c>=C3=B6</c>
        /// </summary>
        public static string EscapePart(string part)
        {
            StringBuilder escaped = new(part.Length);
            AppendEscaped(escaped, part);
            return escaped.ToString();
        }

        private static void AppendEscaped(StringBuilder name, string part)
        {
            Span<byte> bytes = stackalloc byte[4];

            foreach (Rune rune in part.EnumerateRunes())
            {
                if (rune.IsBmp && s_kept.Contains((char)rune.Value))
                {
                    name.Append((char)rune.Value);
                    continue;
                }

                int count = rune.EncodeToUtf8(bytes);

                foreach (byte value in bytes[..count])
                {
                    name.Append(Escape).Append(value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }
    }
}
