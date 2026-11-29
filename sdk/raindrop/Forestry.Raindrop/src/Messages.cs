using System.Globalization;

namespace Forestry.Raindrop
{
    /// <summary>
    /// Refusal and format messages (research R9): they say what was asked for and what does not fit, the
    /// prefix and separator first (FR-003a)
    /// </summary>
    internal static class Messages
    {
        public const string Locked = "The identity options are locked: a factory or a parse has used them, and identities depend on them not changing. Create new options instead.";

        public const string NotFit = "The identity options cannot be used: {0}";

        public const string PrefixTooLong = "Prefix '{0}' has {1} characters; a prefix has at most 5.";

        public const string PrefixCharacter = "Prefix '{0}' has '{1}'; a prefix has only digits and the letters A-Z.";

        public const string SeparatorCharacter = "Separator '{0}' is one of the prefix's or the {1} alphabet's characters, so it could not be told apart from them; choose a character that is neither, or none.";

        public const string NoSuffix = "Length {0}: {1}, so no character is left for the suffix.";

        public const string SuffixTooLong = "Length {0}: {1}, so {2} of the identity's {0} characters are the suffix; {3} suffixes hold at most {4} characters (128 bits).";

        public const string TooSmall = "Length {0}: {1}, so {2} of the identity's {0} characters are the suffix. {2} {3} characters hold {4} bits; a lifetime of {5}, a creation rate of {6} per second and {7} {8} need {9}. {10}";

        public const string Shortest = "The shortest suffix holding them is {0} characters (an identity of {1}).";

        public const string NoneLongEnough = "No {0} suffix holds them; even {1} characters hold only {2} bits: shorten the lifetime, or lower the creation rate or the nodes.";

        public const string PrefixAndSeparator = "the prefix '{0}' is {1} characters plus the separator '{2}'";

        public const string PrefixOnly = "the prefix '{0}' is {1} characters and there is no separator";

        public const string NoPrefix = "there is no prefix";

        public const string Lifetime = "Lifetime must be longer than zero; it is {0}.";

        public const string CreationRate = "CreationRate must be at least 1 identity per second; it is {0}.";

        public const string Nodes = "Nodes must be at least 1; it is {0}.";

        public const string LifetimeEnded = "The lifetime of {0} from the epoch {1} ended at {2}, and the clock is at {3}; set a later epoch, or a longer lifetime.";

        public const string BeforeEpoch = "The clock ({0}) is before the epoch ({1}); identities count time from the epoch.";

        public const string NodeId = "Node id {0} is outside the options' nodes: 0 to {1}.";

        public const string Empty = "The text is empty; an identity's text is {0} characters.";

        public const string WrongLength = "'{0}' is {1} characters; the options' identities are {2} ({3}).";

        public const string WrongPrefix = "'{0}' does not start with the prefix '{1}'.";

        public const string WrongSeparator = "'{0}' has '{1}' at position {2} where the separator '{3}' is expected.";

        public const string WrongCharacter = "'{0}' has '{1}' at position {2}, which is not a {3} character.";

        public const string TooLarge = "'{0}' is larger than its {1} bits hold; it was not made with these options.";

        public static string Format(string format, params object?[] arguments) => string.Format(CultureInfo.InvariantCulture, format, arguments);

        /// <summary>
        /// A time in messages: <c>2026-01-01T12:00:00Z</c>
        /// </summary>
        public static string Time(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        /// <summary>
        /// A duration in messages, in its largest whole unit: <c>17 years</c>, <c>12 hours</c>
        /// </summary>
        public static string Duration(TimeSpan value)
        {
            double years = value.TotalDays / 365.25;

            return years >= 1 && Math.Abs(years - Math.Round(years, 1)) < 0.05
                ? Plural(Math.Round(years, 1), "year")
                : value.TotalDays >= 1 && value.TotalDays % 1 == 0 ? Plural(value.TotalDays, "day")
                : value.TotalHours >= 1 && value.TotalHours % 1 == 0 ? Plural(value.TotalHours, "hour")
                : value.TotalMinutes >= 1 && value.TotalMinutes % 1 == 0 ? Plural(value.TotalMinutes, "minute")
                : Plural(value.TotalSeconds, "second");
        }

        public static string Plural(double count, string unit) => Format("{0} {1}{2}", count, unit, count == 1 ? "" : "s");
    }
}
