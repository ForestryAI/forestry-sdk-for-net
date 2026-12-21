using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// Sets a partial load's volume, weight or number of items on the member its category matches (R46)
    /// </summary>
    internal static class LoadAmount
    {
        /// <summary>
        /// Sets the amount on the partial load open around it. An empty amount says nothing, so its member stays
        /// <c>null</c> (FR-011)
        /// </summary>
        /// <param name="amount">The volume, weight or number of items, which never comes out</param>
        /// <param name="context"></param>
        /// <param name="members">The partial load's members by category, from their <see cref="StanForDCategoryAttribute"/></param>
        /// <param name="attribute">The attribute holding the category, named in an error</param>
        /// <param name="category">The category, as written</param>
        /// <param name="value">The amount, or <c>null</c> when its element is empty</param>
        /// <param name="unmatched">What happens to a category matching no member (FR-014)</param>
        /// <exception cref="InvalidDataException">Not inside a partial load, an unknown category when configured to fail,
        /// or a category the partial load has already</exception>
        public static void Set<TValue>(
            ContextTelemetry amount,
            DeserializeContext context,
            IReadOnlyDictionary<string, string> members,
            string attribute,
            string? category,
            TValue? value,
            UnmatchedOccurrence unmatched) where TValue : struct
        {
            amount.Enumerate(false);

            string element = amount.Telemetry.GetType().Name;
            string occurrence = string.IsNullOrEmpty(category) ? $"{element} (no {attribute})" : $"{element} ({attribute} \"{category}\")";
            ContextTelemetry partialLoad = ForwardingContext.Enclosing<PartialLoad>(amount, context)
                ?? throw new InvalidDataException($"A {occurrence} is not inside a {nameof(PartialLoad)}.");

            if (!members.TryGetValue(category ?? string.Empty, out string? member))
            {
                if (unmatched == UnmatchedOccurrence.Fail)
                {
                    throw new InvalidDataException($"{occurrence} in {ForwardingContext.Describe(partialLoad, context)} matches no {nameof(PartialLoad)} member.");
                }

                return;
            }

            if (value is null)
            {
                return;
            }

            if (partialLoad.IsSet(member))
            {
                throw new InvalidDataException($"{occurrence} in {ForwardingContext.Describe(partialLoad, context)} sets {member} a second time.");
            }

            partialLoad.Set(member, value);
        }
    }

    /// <summary>
    /// A volume never comes out; its value lands in the partial load member its <c>loadVolumeCategory</c> matches
    /// </summary>
    /// <param name="unmatched">What happens to a volume matching no member (FR-014)</param>
    internal sealed class LoadVolumePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<PartialLoad>(nameof(LoadVolume));

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            LoadVolume volume = telemetry.Telemetry.AsType<LoadVolume>();
            LoadAmount.Set(telemetry, context, s_members, "loadVolumeCategory", volume.LoadVolumeCategory, volume.Value, unmatched);
            next(telemetry);
        }
    }

    /// <summary>
    /// A weight never comes out; its value lands in the partial load member its <c>loadGreenMassMethod</c> matches.
    /// StanForD makes the method optional, but without it nobody knows which weight it is, so it matches none
    /// </summary>
    /// <param name="unmatched">What happens to a weight matching no member (FR-014)</param>
    internal sealed class LoadGreenMassPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<PartialLoad>(nameof(LoadGreenMass));

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            LoadGreenMass weight = telemetry.Telemetry.AsType<LoadGreenMass>();
            LoadAmount.Set(telemetry, context, s_members, "loadGreenMassMethod", weight.LoadGreenMassMethod, weight.Value, unmatched);
            next(telemetry);
        }
    }

    /// <summary>
    /// A number of items never comes out; its value lands in the partial load member its <c>loadNumberOfCategory</c>
    /// matches
    /// </summary>
    /// <param name="unmatched">What happens to a number matching no member (FR-014)</param>
    internal sealed class LoadNumberOfItemsPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        private static readonly IReadOnlyDictionary<string, string> s_members = StanForDCategoryAttribute.Members<PartialLoad>(nameof(LoadNumberOfItems));

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            LoadNumberOfItems items = telemetry.Telemetry.AsType<LoadNumberOfItems>();
            LoadAmount.Set(telemetry, context, s_members, "loadNumberOfCategory", items.LoadNumberOfCategory, items.Value, unmatched);
            next(telemetry);
        }
    }
}
