namespace Forestry.Raindrop
{
    /// <summary>
    /// A developer's choices for one kind of identity: prefix, separator, alphabet, length, lifetime,
    /// creation rate, nodes and epoch
    /// </summary>
    /// <remarks>
    /// <para>
    /// Settable until first used, then locked: the first <see cref="IdentityFactory"/> created from them, or the
    /// first <see cref="Identity.Parse(string, IdentityOptions)"/> with them, checks them and computes how the
    /// identity's characters and bits are laid out. Options that cannot hold what they ask for are refused
    /// with an <see cref="InvalidOperationException"/> that explains the arithmetic, the prefix and separator
    /// first (they take their characters out of <see cref="Length"/> before the suffix).
    /// </para>
    /// <para>
    /// A plain class, so configuration binding and named options (Microsoft.Extensions.Options) can fill it.
    /// </para>
    /// </remarks>
    public sealed class IdentityOptions
    {
        private IdentityLayout? _layout;

        private string _prefix = "";

        private char? _separator = '-';

        private IdentityAlphabet _alphabet = IdentityAlphabet.Crockford;

        private int _length = 12;

        private TimeSpan _lifetime = TimeSpan.FromDays(6209);

        private int _creationRate = 32;

        private int _nodes = 1;

        private DateTimeOffset _epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        /// <summary>
        /// Characters before the suffix, naming the kind of identity, e.g. <c>FOR</c>: 0 to 5 digits or letters
        /// A-Z, upper-cased; default none
        /// </summary>
        public string Prefix { get => _prefix; set => Set(ref _prefix, value ?? ""); }

        /// <summary>
        /// The character between prefix and suffix, written (and counted in <see cref="Length"/>) only when there
        /// is a prefix; null for none; not a character of the prefix or the alphabet; default <c>-</c>
        /// </summary>
        public char? Separator { get => _separator; set => Set(ref _separator, value); }

        /// <summary>
        /// The characters the suffix is written in; default <see cref="IdentityAlphabet.Crockford"/>
        /// </summary>
        public IdentityAlphabet Alphabet { get => _alphabet; set => Set(ref _alphabet, value); }

        /// <summary>
        /// The whole identity's length in characters: prefix, separator and suffix; the suffix gets what is
        /// left after the prefix and separator; default 12
        /// </summary>
        public int Length { get => _length; set => Set(ref _length, value); }

        /// <summary>
        /// How long after <see cref="Epoch"/> identities can be generated; past it a factory refuses rather than
        /// repeat earlier identities; default 17 years (6,209 days)
        /// </summary>
        public TimeSpan Lifetime { get => _lifetime; set => Set(ref _lifetime, value); }

        /// <summary>
        /// Identities per second and node; a factory reaching it within one time unit waits for the next;
        /// default 32
        /// </summary>
        public int CreationRate { get => _creationRate; set => Set(ref _creationRate, value); }

        /// <summary>
        /// How many nodes generate these identities at once, each with its own node id from 0; default 1
        /// </summary>
        public int Nodes { get => _nodes; set => Set(ref _nodes, value); }

        /// <summary>
        /// When the lifetime starts; identities count time from it; default 2026-01-01T00:00:00Z
        /// </summary>
        public DateTimeOffset Epoch { get => _epoch; set => Set(ref _epoch, value); }

        /// <summary>
        /// Whether the options are locked, once a factory or a parse has used them
        /// </summary>
        public bool IsReadOnly => Volatile.Read(ref _layout) is not null;

        /// <summary>
        /// The layout, locking the options on first use
        /// </summary>
        internal IdentityLayout Layout
        {
            get
            {
                IdentityLayout? layout = Volatile.Read(ref _layout);

                if (layout is null)
                {
                    IdentityLayout created = IdentityLayout.Create(this);
                    layout = Interlocked.CompareExchange(ref _layout, created, null) ?? created;
                }

                return layout;
            }
        }

        private void Set<T>(ref T field, T value)
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException(Messages.Locked);
            }

            field = value;
        }
    }
}
