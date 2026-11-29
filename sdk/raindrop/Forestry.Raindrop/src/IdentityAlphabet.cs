namespace Forestry.Raindrop
{
    /// <summary>
    /// The characters an identity's suffix is written in, and so how many bits each character holds
    /// </summary>
    /// <remarks>
    /// Every alphabet's characters are in ASCII order, so an identity's text sorts like its value.
    /// </remarks>
    public enum IdentityAlphabet
    {
        /// <summary>
        /// Crockford's base 32 (the default): digits and capital letters without I, L, O and U, 5 bits per
        /// character. Compact, since 5 bits pack without waste, and safe for people: no I, L or O to mistake
        /// for 1 and 0 (read as 1, 1 and 0 when typed), no U so no accidental words. At most 25 characters.
        /// </summary>
        Crockford = 0,

        /// <summary>
        /// Digits and all 26 capital letters (base 36), about 5.17 bits per character: the densest, when no
        /// person reads the identity. At most 24 characters.
        /// </summary>
        Full,

        /// <summary>
        /// Digits only (base 10), about 3.32 bits per character: identities that must look like an existing
        /// number, e.g. a contract number. At most 38 characters.
        /// </summary>
        Digits,

        /// <summary>
        /// All 26 capital letters (base 26), about 4.70 bits per character: codes that must not look like
        /// numbers. At most 27 characters.
        /// </summary>
        Letters
    }
}
