using Forestry.Serialization;
using Forestry.Serialization.Definitions;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A boom positioning never comes out; its angle and extension are copied onto the stem members of its
    /// category
    /// </summary>
    /// <param name="unmatched">What happens to a category other than "Felling" or "Last log cut"</param>
    internal sealed class BoomPositioningPolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        private static readonly Dictionary<string, (string Angle, string Extension)> s_members = new(StringComparer.Ordinal)
        {
            ["Felling"] = (nameof(Harvesting.Stem.BoomAngleFelling), nameof(Harvesting.Stem.BoomExtensionFelling)),
            ["Last log cut"] = (nameof(Harvesting.Stem.BoomAngleLastLogCut), nameof(Harvesting.Stem.BoomExtensionLastLogCut)),
        };

        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            BoomPositioning positioning = telemetry.Telemetry.AsType<BoomPositioning>();
            ContextTelemetry stem = StemMetrics.Stem(telemetry, context, nameof(BoomPositioning));
            bool found = s_members.TryGetValue(positioning.BoomPositioningCategory, out (string Angle, string Extension) members);
            string occurrence = $"{nameof(BoomPositioning)} (boomPositioningCategory \"{positioning.BoomPositioningCategory}\")";

            if (!found)
            {
                StemMetrics.Set<int>(stem, null, 0, occurrence, unmatched);
            }
            else
            {
                if (telemetry.IsSet(nameof(BoomPositioning.BoomAngle)))
                {
                    StemMetrics.Set(stem, members.Angle, positioning.BoomAngle, occurrence, unmatched);
                }

                if (telemetry.IsSet(nameof(BoomPositioning.BoomExtension)))
                {
                    StemMetrics.Set(stem, members.Extension, positioning.BoomExtension, occurrence, unmatched);
                }
            }

            next(telemetry);
        }
    }
}
