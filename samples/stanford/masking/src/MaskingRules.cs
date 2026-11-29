using System.Text.Json;

namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// The allow-list of element and attribute rules in <c>rules.json</c> (StanForD spec 002, research R12): every
    /// element and attribute a document holds needs one, or the document is refused (FR-014)
    /// </summary>
    /// <remarks>
    /// A rule matches an element by <c>Name</c> or <c>Parent/Name</c> (the more specific wins), an attribute by
    /// <c>@name</c> or <c>Element/@name</c>; names are local (no namespace). A rule is <c>keep</c>, <c>remove</c>,
    /// <c>coordinates</c>, or a masking kind: <c>contract</c>, <c>label:&lt;Kind&gt;</c>, <c>code</c>, <c>guid</c>,
    /// <c>email</c>, <c>phone</c>.
    /// </remarks>
    public sealed class MaskingRules
    {
        private readonly Dictionary<string, string> _rules;

        private MaskingRules(Dictionary<string, string> rules) => _rules = rules;

        /// <summary>
        /// The rules beside the tool: <c>rules.json</c> copied next to its assembly
        /// </summary>
        public static MaskingRules FromTool() => Load(Path.Combine(AppContext.BaseDirectory, "rules.json"));

        /// <summary>
        /// The rules in <paramref name="path"/>
        /// </summary>
        public static MaskingRules Load(string path)
        {
            using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, string> rules = new(StringComparer.Ordinal);

            foreach (JsonElement rule in json.RootElement.GetProperty("rules").EnumerateArray())
            {
                string match = rule.GetProperty("match").GetString()!;
                string kind = rule.GetProperty("rule").GetString()!;

                if (!rules.TryAdd(match, kind))
                {
                    throw new InvalidOperationException($"rules.json has two rules for '{match}'.");
                }
            }

            return new MaskingRules(rules);
        }

        /// <summary>
        /// The rule for an element named <paramref name="name"/> under <paramref name="parent"/>, or null
        /// </summary>
        public string? ForElement(string? parent, string name) =>
            (parent is not null && _rules.TryGetValue($"{parent}/{name}", out string? specific) ? specific : null)
            ?? (_rules.TryGetValue(name, out string? general) ? general : null);

        /// <summary>
        /// The rule for an attribute named <paramref name="name"/> on <paramref name="element"/>, or null
        /// </summary>
        public string? ForAttribute(string element, string name) =>
            (_rules.TryGetValue($"{element}/@{name}", out string? specific) ? specific : null)
            ?? (_rules.TryGetValue($"@{name}", out string? general) ? general : null);
    }
}
