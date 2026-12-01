namespace Forestry.Serialization
{
    /// <summary>
    /// A named, typed key for a value kept in a <see cref="TelemetryEnumeration"/>, as .NET's
    /// <c>HttpRequestOptionsKey&lt;TValue&gt;</c>: the value comes back typed, and two features can keep values of
    /// one type under different names (spec 006 research R68)
    /// </summary>
    /// <typeparam name="T">The value's type</typeparam>
    public readonly struct EnumerationPropertyKey<T>
    {
        /// <summary>
        /// A key named <paramref name="name"/>
        /// </summary>
        /// <param name="name">The key's name; keys with the same name and type are the same key</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty</exception>
        public EnumerationPropertyKey(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            Name = name;
        }

        /// <summary>
        /// The key's name
        /// </summary>
        public string Name { get; }
    }
}
