namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// Moves a coordinate with its forest object's transform (StanForD spec 002, research R14): metres east and
    /// north of the pivot, turned by the angle, placed around the target in the open North Atlantic
    /// </summary>
    /// <remarks>
    /// The flat projection uses the same sphere as a haversine distance, so over a harvest's few kilometres the
    /// distances between stems stay within centimetres.
    /// </remarks>
    internal static class Geography
    {
        /// <summary>
        /// Metres per degree of latitude on a sphere of the mean earth radius
        /// </summary>
        private const double MetresPerDegree = Math.PI * 6_371_008.8 / 180;

        /// <summary>
        /// A new transform for an object first met at (<paramref name="latitude"/>, <paramref name="longitude"/>):
        /// turned by 30-330 degrees, placed in 46-54°N, 21-34°W, altitude shifted by 50-300 m up or down
        /// </summary>
        public static ObjectTransform NewTransform(double latitude, double longitude, Random random)
        {
            double angle = 30 + random.NextDouble() * 300;
            double targetLatitude = 46 + random.NextDouble() * 8;
            double targetLongitude = -(21 + random.NextDouble() * 13);
            double altitude = (50 + random.NextDouble() * 250) * (random.Next(2) == 0 ? -1 : 1);
            return new(latitude, longitude, angle, targetLatitude, targetLongitude, altitude);
        }

        /// <summary>
        /// (<paramref name="latitude"/>, <paramref name="longitude"/>), signed degrees, moved by <paramref name="transform"/>
        /// </summary>
        public static (double Latitude, double Longitude) Move(ObjectTransform transform, double latitude, double longitude)
        {
            double east = (longitude - transform.PivotLongitude) * MetresPerDegree * Math.Cos(double.DegreesToRadians(transform.PivotLatitude));
            double north = (latitude - transform.PivotLatitude) * MetresPerDegree;

            double angle = double.DegreesToRadians(transform.Angle);
            double turnedEast = east * Math.Cos(angle) - north * Math.Sin(angle);
            double turnedNorth = east * Math.Sin(angle) + north * Math.Cos(angle);

            double movedLatitude = transform.TargetLatitude + turnedNorth / MetresPerDegree;
            double movedLongitude = transform.TargetLongitude + turnedEast / (MetresPerDegree * Math.Cos(double.DegreesToRadians(movedLatitude)));
            return (movedLatitude, movedLongitude);
        }
    }
}
