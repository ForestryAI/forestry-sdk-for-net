using System.Text;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// A machine's name in the characters a blob's name can hold
    /// </summary>
    /// <remarks>
    /// A fixed table rather than Unicode normalization, which does nothing where .NET runs without language data
    /// (invariant globalization, common in containers): the same document would get different names there. Changing the
    /// table changes names too, and documents sent again would be stored twice.
    /// </remarks>
    internal static class MachineName
    {
        private const string Marked = "ÅÄÁÀÂÃÖÓÒÔÕØÉÈÊËÜÚÙÛÍÌÎÏÇÑÝåäáàâãöóòôõøéèêëüúùûíìîïçñýÿ";
        private const string Plain = "AAAAAAOOOOOOEEEEUUUUIIIICNYaaaaaaooooooeeeeuuuuiiiicnyy";

        public static string ToBlobName(string machine)
        {
            StringBuilder name = new(machine.Length);

            foreach (char character in machine)
            {
                if (char.IsAsciiLetterOrDigit(character) || character is '-' or '.')
                {
                    name.Append(character);
                }
                else if (Marked.IndexOf(character, StringComparison.Ordinal) is >= 0 and int index)
                {
                    name.Append(Plain[index]);
                }
                else if (character is 'Æ' or 'æ')
                {
                    name.Append(character is 'Æ' ? "AE" : "ae");
                }
                else if (character is < '̀' or > 'ͯ')
                {
                    name.Append('-');
                }

                // the rest are marks written after their letter, e.g. 'o' and two dots: the letter is kept
            }

            return name.ToString();
        }
    }
}
