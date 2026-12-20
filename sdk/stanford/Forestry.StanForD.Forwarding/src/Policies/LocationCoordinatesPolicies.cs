using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// A latitude never comes out; a landing's is copied, signed, onto its <see cref="LocationCoordinates"/>
    /// </summary>
    /// <param name="unmatched">What happens to a latitude category other than "North" or "South" (FR-014)</param>
    internal sealed class LatitudePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">An unknown category, when configured to fail</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (ForwardingContext.Enclosing<LocationCoordinates>(telemetry, context) is { } coordinates)
            {
                Latitude latitude = telemetry.Telemetry.AsType<Latitude>();

                if (latitude.TryGetSigned(out decimal degrees))
                {
                    coordinates.Set<decimal?>(nameof(LocationCoordinates.SignedLatitude), latitude.Value is null ? null : degrees);
                }
                else if (unmatched == UnmatchedOccurrence.Fail)
                {
                    throw new InvalidDataException(
                        $"{nameof(Latitude)} (latitudeCategory \"{latitude.LatitudeCategory}\") of {LocationCoordinatesPolicy.Landing(telemetry, context)} is neither North nor South.");
                }
            }

            next(telemetry);
        }
    }

    /// <summary>
    /// A longitude never comes out; a landing's is copied, signed, onto its <see cref="LocationCoordinates"/>
    /// </summary>
    /// <param name="unmatched">What happens to a longitude category other than "East" or "West" (FR-014)</param>
    internal sealed class LongitudePolicy(UnmatchedOccurrence unmatched) : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">An unknown category, when configured to fail</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            if (ForwardingContext.Enclosing<LocationCoordinates>(telemetry, context) is { } coordinates)
            {
                Longitude longitude = telemetry.Telemetry.AsType<Longitude>();

                if (longitude.TryGetSigned(out decimal degrees))
                {
                    coordinates.Set<decimal?>(nameof(LocationCoordinates.SignedLongitude), longitude.Value is null ? null : degrees);
                }
                else if (unmatched == UnmatchedOccurrence.Fail)
                {
                    throw new InvalidDataException(
                        $"{nameof(Longitude)} (longitudeCategory \"{longitude.LongitudeCategory}\") of {LocationCoordinatesPolicy.Landing(telemetry, context)} is neither East nor West.");
                }
            }

            next(telemetry);
        }
    }

    /// <summary>
    /// A landing's coordinates never come out; they are copied onto the <see cref="LocationDefinition"/> when both are
    /// known. Half a coordinate would be a wrong place, so then the landing has none (S0)
    /// </summary>
    internal sealed class LocationCoordinatesPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);

            LocationCoordinates coordinates = telemetry.Telemetry.AsType<LocationCoordinates>();

            if (coordinates is { SignedLatitude: not null, SignedLongitude: not null }
                && ForwardingContext.Enclosing<LocationDefinition>(telemetry, context) is { } landing)
            {
                // Version 4.1 writes the reference system once, on the root element
                CoordinateReferenceSystem? system = coordinates.CoordinateReferenceSystem
                    ?? ForwardingContext.Enclosing<ForwardedProduction>(telemetry, context)?.Telemetry.AsType<ForwardedProduction>().CoordinateReferenceSystem;

                landing.Set(nameof(LocationDefinition.LocationLatitude), coordinates.SignedLatitude);
                landing.Set(nameof(LocationDefinition.LocationLongitude), coordinates.SignedLongitude);
                landing.Set(nameof(LocationDefinition.CoordinateReferenceSystem), system);
            }

            next(telemetry);
        }

        /// <summary>
        /// The landing open around a coordinate, as named in an error. Its key comes after the coordinates in the document,
        /// so it is named by its user id
        /// </summary>
        public static string Landing(ContextTelemetry coordinate, DeserializeContext context)
        {
            string? userID = ForwardingContext.Enclosing<LocationDefinition>(coordinate, context)?.Telemetry.AsType<LocationDefinition>().LocationUserID;
            return string.IsNullOrEmpty(userID) ? $"a {nameof(LocationDefinition)}" : $"{nameof(LocationDefinition)} \"{userID}\"";
        }
    }
}
