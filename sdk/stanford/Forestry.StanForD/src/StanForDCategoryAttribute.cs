using System.Reflection;

namespace Forestry.StanForD
{
    /// <summary>
    /// The StanForD element a metric member's value comes from (e.g. of Forestry.StanForD.Harvesting's <c>Stem</c> or
    /// <c>Log</c>), and the values of the attribute that select it:
    /// <c>[StanForDCategory("LogVolume", "logVolumeCategory", "m3sob")]</c> on <c>Log.MachineVolumeOverBark</c> takes
    /// each log's <c>&lt;LogVolume logVolumeCategory="m3sob"&gt;</c>
    /// </summary>
    /// <remarks>
    /// <para>
    /// StanForD writes several values of one element, told apart by an attribute: a log's volumes by
    /// <c>logVolumeCategory</c>, its diameters by <c>logDiameterCategory</c>, a stem's coordinates by the
    /// <c>receiverPosition</c> of their <c>StemCoordinates</c>. The attribute fixes each member to the values
    /// it takes, so the member says where it comes from (StanForD spec 002, #155).
    /// </para>
    /// <para>
    /// A log's members are the machine's measurements (<c>logMeasurementCategory</c> "Machine") on top of this;
    /// operator measurements are ignored. A value whose attribute matches no member fails by default
    /// (Forestry.StanForD.Harvesting's <c>HarvestingOptions.Unmatched</c>), except a stem's coordinates of another receiver position,
    /// which are ignored: a stem takes the base machine's.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    public sealed class StanForDCategoryAttribute : Attribute
    {
        /// <summary>
        /// The member takes <paramref name="element"/>'s value when its <paramref name="attribute"/> is one of
        /// <paramref name="values"/>
        /// </summary>
        /// <param name="element">The element, e.g. <c>LogVolume</c>, or <c>StemCoordinates/Latitude</c> when the
        /// attribute is on the parent</param>
        /// <param name="attribute">The attribute telling the values apart, e.g. <c>logVolumeCategory</c></param>
        /// <param name="values">The attribute's values the member takes, as StanForD writes them</param>
        public StanForDCategoryAttribute(string element, string attribute, params string[] values)
        {
            ArgumentException.ThrowIfNullOrEmpty(element);
            ArgumentException.ThrowIfNullOrEmpty(attribute);
            ArgumentOutOfRangeException.ThrowIfZero(values.Length);
            Element = element;
            Attribute = attribute;
            Values = values;
        }

        /// <summary>
        /// The element, e.g. <c>LogVolume</c> or <c>StemCoordinates/Latitude</c>
        /// </summary>
        public string Element { get; }

        /// <summary>
        /// The attribute telling the element's values apart
        /// </summary>
        public string Attribute { get; }

        /// <summary>
        /// The attribute's values the member takes
        /// </summary>
        public IReadOnlyList<string> Values { get; }

        /// <summary>
        /// The members of <typeparamref name="TTelemetry"/> taking <paramref name="element"/>, by the attribute's
        /// value: a value naming two members fails. A message package's conditional mapping policies read it
        /// </summary>
        /// <typeparam name="TTelemetry">The telemetry type whose members carry the attribute</typeparam>
        /// <param name="element">The StanForD element, e.g. <c>LogVolume</c></param>
        /// <returns>Each attribute value with the member taking it</returns>
        /// <exception cref="InvalidOperationException">Two members take one value</exception>
        public static IReadOnlyDictionary<string, string> Members<TTelemetry>(string element)
        {
            Dictionary<string, string> members = new(StringComparer.Ordinal);

            foreach (PropertyInfo property in typeof(TTelemetry).GetProperties())
            {
                if (property.GetCustomAttribute<StanForDCategoryAttribute>() is { } category && category.Element == element)
                {
                    foreach (string value in category.Values)
                    {
                        if (!members.TryAdd(value, property.Name))
                        {
                            throw new InvalidOperationException($"{typeof(TTelemetry).Name}.{property.Name} and {members[value]} both take {element} \"{value}\".");
                        }
                    }
                }
            }

            return members;
        }
    }
}
