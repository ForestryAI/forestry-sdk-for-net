namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// A document masking will not write (StanForD spec 002, FR-014): an element or attribute without a rule,
    /// named with its path; the message never holds a value
    /// </summary>
    public sealed class MaskingRefusedException : Exception
    {
        /// <summary>
        /// A refusal of <paramref name="element"/> at <paramref name="path"/>
        /// </summary>
        public MaskingRefusedException(string element, string path, string message)
            : base(message)
        {
            Element = element;
            Path = path;
        }

        /// <summary>
        /// The element's local name (<c>@name</c> for an attribute)
        /// </summary>
        public string Element { get; }

        /// <summary>
        /// Its path from the root, by local names
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// A refusal for an element or attribute without a rule in <c>rules.json</c>
        /// </summary>
        internal static MaskingRefusedException ForElement(string element, string path, string? message = null) =>
            new(element, path, message ?? $"No masking rule for '{element}' at '{path}': the document is refused. Add a rule to rules.json.");
    }
}
