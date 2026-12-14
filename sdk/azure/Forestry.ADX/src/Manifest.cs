using System.Text.Json;

namespace Forestry.ADX
{
    /// <summary>
    /// A manifest: the keys of one scope stored so far, each with its fingerprints (ADX spec 003, research R4). Schema
    /// version 1, JSON:
    /// <code>
    /// {"version":1,"identification":"forestry-ai","scope":["03687424","14136"],"keys":{"139323":["15:322:430"]}}
    /// </code>
    /// A key without fingerprints holds <c>[]</c>. Keys, fingerprints and the scope are compared as written (FR-009)
    /// </summary>
    internal sealed class Manifest
    {
        /// <summary>
        /// The schema version this client writes, and the newest it reads
        /// </summary>
        public const int CurrentVersion = 1;

        private readonly Dictionary<string, List<string>> _keys;

        /// <summary>
        /// An empty manifest of a scope
        /// </summary>
        public Manifest(string identification, IReadOnlyList<string> scope)
            : this(identification, scope, new Dictionary<string, List<string>>(StringComparer.Ordinal))
        {
        }

        private Manifest(string identification, IReadOnlyList<string> scope, Dictionary<string, List<string>> keys)
        {
            Identification = identification;
            Scope = scope;
            _keys = keys;
        }

        /// <summary>
        /// The identification's name
        /// </summary>
        public string Identification { get; }

        /// <summary>
        /// The scope, as written
        /// </summary>
        public IReadOnlyList<string> Scope { get; }

        /// <summary>
        /// How many keys it holds
        /// </summary>
        public int Count => _keys.Count;

        /// <summary>
        /// The keys and their fingerprints, in the order they were added
        /// </summary>
        public IEnumerable<KeyValuePair<string, IReadOnlyList<string>>> Keys =>
            _keys.Select(pair => KeyValuePair.Create(pair.Key, (IReadOnlyList<string>)pair.Value));

        /// <summary>
        /// A key's fingerprints, or null when the key is not listed
        /// </summary>
        public IReadOnlyList<string>? Find(string key) => _keys.TryGetValue(key, out List<string>? fingerprints) ? fingerprints : null;

        /// <summary>
        /// Lists a key, with its fingerprint when given; a fingerprint already listed is not added again
        /// </summary>
        /// <returns>Whether the key was new</returns>
        public bool Add(string key, string? fingerprint)
        {
            bool added = false;

            if (!_keys.TryGetValue(key, out List<string>? fingerprints))
            {
                _keys[key] = fingerprints = [];
                added = true;
            }

            if (fingerprint is not null && !fingerprints.Contains(fingerprint, StringComparer.Ordinal))
            {
                fingerprints.Add(fingerprint);
            }

            return added;
        }

        /// <summary>
        /// The manifest as JSON, UTF-8, schema version <see cref="CurrentVersion"/>
        /// </summary>
        public byte[] Write()
        {
            using MemoryStream stream = new();

            using (Utf8JsonWriter writer = new(stream))
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", CurrentVersion);
                writer.WriteString("identification", Identification);
                writer.WriteStartArray("scope");

                foreach (string part in Scope)
                {
                    writer.WriteStringValue(part);
                }

                writer.WriteEndArray();
                writer.WriteStartObject("keys");

                foreach ((string key, List<string> fingerprints) in _keys)
                {
                    writer.WriteStartArray(key);

                    foreach (string fingerprint in fingerprints)
                    {
                        writer.WriteStringValue(fingerprint);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            return stream.ToArray();
        }

        /// <summary>
        /// Reads a manifest
        /// </summary>
        /// <param name="json">The blob's content, UTF-8</param>
        /// <param name="name">The blob's name, for errors</param>
        /// <exception cref="InvalidDataException">Not a manifest, or of a version newer than <see cref="CurrentVersion"/></exception>
        public static Manifest Read(ReadOnlyMemory<byte> json, string name)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                JsonElement root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("version", out JsonElement version)
                    || !version.TryGetInt32(out int number))
                {
                    throw new InvalidDataException($"Manifest {name} has no version.");
                }

                if (number > CurrentVersion)
                {
                    throw new InvalidDataException(
                        $"Manifest {name} is of version {number}; this client reads version {CurrentVersion} and earlier. Update Forestry.ADX.");
                }

                string identification = root.GetProperty("identification").GetString() ?? throw new InvalidDataException($"Manifest {name} has no identification.");
                List<string> scope = [.. root.GetProperty("scope").EnumerateArray().Select(part => part.GetString() ?? string.Empty)];
                Dictionary<string, List<string>> keys = new(StringComparer.Ordinal);

                foreach (JsonProperty key in root.GetProperty("keys").EnumerateObject())
                {
                    keys[key.Name] = [.. key.Value.EnumerateArray().Select(fingerprint => fingerprint.GetString() ?? string.Empty)];
                }

                return new Manifest(identification, scope, keys);
            }
            catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new InvalidDataException($"Manifest {name} is not readable: {error.Message}", error);
            }
        }
    }
}
