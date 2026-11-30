using System.Text.Json;
using System.Text.Json.Serialization;

namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// Every real value met and the mask it got, by kind, and each forest object's coordinate transform:
    /// <c>mapping.json</c> at the top of the staging folder (StanForD spec 002, research R11)
    /// </summary>
    /// <remarks>
    /// Masking reads it first and adds to it, so the same documents masked again give the same files, and a new
    /// document of a masked contract reuses its masks. It holds real values: it stays in the staging folder,
    /// outside the repository, and its real side is the deny list (R16).
    /// </remarks>
    public sealed class MaskingMap
    {
        private static readonly JsonSerializerOptions s_json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        /// <summary>
        /// Per kind (an element name, or <c>FileName</c>): real value → mask
        /// </summary>
        [JsonInclude]
        public Dictionary<string, Dictionary<string, string>> Values { get; private set; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Per label kind (<c>Business</c>, <c>Object</c> …): the last number given
        /// </summary>
        [JsonInclude]
        public Dictionary<string, int> Labels { get; private set; } = new(StringComparer.Ordinal);

        /// <summary>
        /// The next fictional phone number's index
        /// </summary>
        [JsonInclude]
        public int Phones { get; private set; }

        /// <summary>
        /// Per real forest object: its coordinate transform
        /// </summary>
        [JsonInclude]
        public Dictionary<string, ObjectTransform> Objects { get; private set; } = new(StringComparer.Ordinal);

        /// <summary>
        /// How many real values have a mask
        /// </summary>
        [JsonIgnore]
        public int Count => Values.Values.Sum(values => values.Count);

        /// <summary>
        /// Every real value with its kind: the deny list's source
        /// </summary>
        [JsonIgnore]
        public IEnumerable<(string Kind, string Value)> RealValues =>
            Values.SelectMany(kind => kind.Value.Keys.Select(real => (kind.Key, real)));

        /// <summary>
        /// The mapping at <paramref name="path"/>, or a new one when there is none
        /// </summary>
        public static MaskingMap Load(string path) =>
            File.Exists(path) ? JsonSerializer.Deserialize<MaskingMap>(File.ReadAllText(path), s_json) ?? new() : new();

        /// <summary>
        /// Save to <paramref name="path"/>
        /// </summary>
        public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, s_json));

        /// <summary>
        /// The mask of <paramref name="real"/> as a <paramref name="kind"/>, made by <paramref name="make"/> the first
        /// time; a new mask is never a real value or another mask of the same kind
        /// </summary>
        internal string MaskOf(string kind, string real, Func<string> make)
        {
            if (!Values.TryGetValue(kind, out Dictionary<string, string>? values))
            {
                Values[kind] = values = new(StringComparer.Ordinal);
            }

            if (values.TryGetValue(real, out string? mask))
            {
                return mask;
            }

            HashSet<string> taken = [.. values.Values, .. values.Keys];

            for (int attempt = 0; ; attempt++)
            {
                mask = make();

                if (!taken.Contains(mask))
                {
                    values[real] = mask;
                    return mask;
                }

                if (attempt > 1000)
                {
                    throw new InvalidOperationException($"No free mask for a {kind} after 1,000 attempts.");
                }
            }
        }

        /// <summary>
        /// Record <paramref name="mask"/> for <paramref name="real"/> as a <paramref name="kind"/>, replacing any
        /// earlier one: for names the run decides, such as file names
        /// </summary>
        internal void Record(string kind, string real, string mask)
        {
            if (!Values.TryGetValue(kind, out Dictionary<string, string>? values))
            {
                Values[kind] = values = new(StringComparer.Ordinal);
            }

            values[real] = mask;
        }

        /// <summary>
        /// The next number for a label kind
        /// </summary>
        internal int NextLabel(string kind) => Labels[kind] = Labels.GetValueOrDefault(kind) + 1;

        /// <summary>
        /// The next fictional phone number's index
        /// </summary>
        internal int NextPhone() => Phones++;
    }

    /// <summary>
    /// How one forest object's coordinates move (research R14): turned by <see cref="Angle"/> around the
    /// pivot, placed at the target, altitude shifted
    /// </summary>
    public sealed record ObjectTransform(double PivotLatitude, double PivotLongitude, double Angle, double TargetLatitude, double TargetLongitude, double AltitudeOffset);
}
