using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Harvesting.Tests
{
    /// <summary>
    /// Spec 001, User Story 8: stem metrics (tasks.md T082; spec FR-024)
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C6), so they do not compile until the US8 implementation
    /// declares <c>Stem.DBH</c>. For the review gate (T083), the assumed behaviour: <c>StemCoordinates</c>,
    /// <c>Latitude</c>, <c>Longitude</c>, <c>BoomPositioning</c> and <c>SingleTreeProcessedStem</c> are telemetry
    /// types that never come out; when one completes, its policy sets the open <see cref="Stem"/>'s members.
    /// Coordinates are signed by their category (north and east positive, south and west negative). A boom
    /// positioning or coordinate category matching no member fails by default, as unmatched log measurements
    /// do (<c>HarvestingOptions.Unmatched</c>). The values are the fragments' made-up ones (tasks.md T087).
    /// </remarks>
    public sealed class StemMetricTests
    {
        private static List<Stem> Read(string xml, Action<HarvestingOptions>? configure = null) =>
            TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting(configure)).OfType<Stem>().ToList();

        private static Stem FirstStem(List<Stem> stems) => stems.Single(stem => stem.StemKey == 619254);

        /// <summary>
        /// T082, US8-1, FR-024: north and east coordinates are positive, with altitude and coordinate reference
        /// system
        /// </summary>
        [Fact]
        public void NorthEastCoordinates_ItShould_BePositive()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(56.6349311m, stem.BaseMachineLatitude);
            Assert.Equal(15.1924476m, stem.BaseMachineLongitude);
            Assert.Equal(139m, stem.BaseMachineAltitude);
            Assert.Equal(CoordinateReferenceSystem.WGS84, stem.CoordinateReferenceSystem);
        }

        /// <summary>
        /// The first stem's fragment with another <c>StemCoordinates</c> before or after the base machine's (South and
        /// West, so the signs show)
        /// </summary>
        private static string WithAnotherPosition(string receiverPosition, bool after)
        {
            const string BaseMachine = "      <StemCoordinates receiverPosition=\"Base machine position\" coordinateReferenceSystem=\"WGS84\">";
            const string End = "      </StemCoordinates>\n";
            string other =
                $"      <StemCoordinates receiverPosition=\"{receiverPosition}\" coordinateReferenceSystem=\"WGS84\">\n" +
                "        <Latitude latitudeCategory=\"South\">12.3456789</Latitude>\n" +
                "        <Longitude longitudeCategory=\"West\">98.7654321</Longitude>\n" +
                "        <Altitude>7</Altitude>\n" +
                End;
            string xml = Fragment.Read(Fragment.MinimalHarvesting);
            int at = after
                ? xml.IndexOf(End, xml.IndexOf(BaseMachine, StringComparison.Ordinal), StringComparison.Ordinal) + End.Length
                : xml.IndexOf(BaseMachine, StringComparison.Ordinal);

            return xml.Insert(at, other);
        }

        /// <summary>
        /// StanForD spec 003 (#200, FR-025, R37): the crane tip's position (version 3) or the attachment center's
        /// (version 4), before or after the base machine's, is the tree's position when felled: the stem carries it as
        /// the attachment center's, signed by category, and keeps the base machine's
        /// </summary>
        [Theory]
        [InlineData("Crane tip position when felling the tree", true)]
        [InlineData("Crane tip position when felling the tree", false)]
        [InlineData("Attachment center", true)]
        [InlineData("Attachment center", false)]
        public void AttachmentCenterPosition_ItShould_BeTheTreesPosition(string receiverPosition, bool after)
        {
            // Arrange
            string xml = WithAnotherPosition(receiverPosition, after);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(-12.3456789m, stem.AttachmentCenterLatitude);
            Assert.Equal(-98.7654321m, stem.AttachmentCenterLongitude);
            Assert.Equal(7m, stem.AttachmentCenterAltitude);
            Assert.Equal(56.6349311m, stem.BaseMachineLatitude);
            Assert.Equal(15.1924476m, stem.BaseMachineLongitude);
            Assert.Equal(139m, stem.BaseMachineAltitude);
        }

        /// <summary>
        /// StanForD spec 003 (#200, FR-025): a log's or an unstandardised position is not the tree's, so it stays
        /// ignored
        /// </summary>
        [Theory]
        [InlineData("Product position")]
        [InlineData("Other")]
        public void OtherReceiverPosition_ItShould_BeIgnored(string receiverPosition)
        {
            // Arrange
            string xml = WithAnotherPosition(receiverPosition, after: true);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(0m, stem.AttachmentCenterLatitude);
            Assert.Equal(0m, stem.AttachmentCenterLongitude);
            Assert.Equal(56.6349311m, stem.BaseMachineLatitude);
        }

        /// <summary>
        /// StanForD spec 003 (#200, FR-025): in the fragment, stem 619255 has the crane tip's position and stem 619254
        /// none, which leaves the members at their default
        /// </summary>
        [Fact]
        public void Fragment_ItShould_GiveTheCraneTipsPositionOnlyWhereWritten()
        {
            // Arrange, Act
            List<Stem> stems = [.. Read(Fragment.Read(Fragment.MinimalHarvesting)).OfType<Stem>()];

            // Assert
            Assert.Equal((0m, 0m, 0m), (stems[0].AttachmentCenterLatitude, stems[0].AttachmentCenterLongitude, stems[0].AttachmentCenterAltitude));
            Assert.Equal((56.6350102m, 15.1925034m, 141m), (stems[1].AttachmentCenterLatitude, stems[1].AttachmentCenterLongitude, stems[1].AttachmentCenterAltitude));
            Assert.Equal(56.6349453m, stems[1].BaseMachineLatitude);
        }

        /// <summary>
        /// StanForD spec 002 (#155): version 4 names the base machine's position "Base machine"
        /// </summary>
        [Fact]
        public void BaseMachineOfVersion4_ItShould_BeTheStemsPosition()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("receiverPosition=\"Base machine position\"", "receiverPosition=\"Base machine\"", StringComparison.Ordinal);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(56.6349311m, stem.BaseMachineLatitude);
            Assert.Equal(15.1924476m, stem.BaseMachineLongitude);
        }

        /// <summary>
        /// T082, US8-1, FR-024: south and west coordinates are negative
        /// </summary>
        [Fact]
        public void SouthWestCoordinates_ItShould_BeNegative()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("latitudeCategory=\"North\"", "latitudeCategory=\"South\"", StringComparison.Ordinal)
                .Replace("longitudeCategory=\"East\"", "longitudeCategory=\"West\"", StringComparison.Ordinal);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(-56.6349311m, stem.BaseMachineLatitude);
            Assert.Equal(-15.1924476m, stem.BaseMachineLongitude);
        }

        /// <summary>
        /// T082, US8-2, FR-024: each boom positioning category sets its own angle and extension
        /// </summary>
        [Fact]
        public void BoomPositions_ItShould_SetTheirOwnMembers()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Equal(36, stem.BoomAngleFelling);
            Assert.Equal(820, stem.BoomExtensionFelling);
            Assert.Equal(55, stem.BoomAngleLastLogCut);
            Assert.Equal(610, stem.BoomExtensionLastLogCut);
        }

        /// <summary>
        /// T082, US8-3, FR-024: a single-tree processed stem carries its DBH
        /// </summary>
        [Fact]
        public void SingleTreeProcessedStem_ItShould_CarryDbh()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Stem> stems = Read(xml);

            // Assert
            Assert.Equal([399, 352], stems.Select(stem => stem.DBH));
        }

        /// <summary>
        /// T082, FR-012: by default, an unknown boom positioning category fails, naming the element and the
        /// category
        /// </summary>
        [Fact]
        public void UnknownBoomPositioningCategory_ItShould_ThrowByDefault()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("boomPositioningCategory=\"Felling\"", "boomPositioningCategory=\"Other\"", StringComparison.Ordinal);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("BoomPositioning", exception.Message, StringComparison.Ordinal);
            Assert.Contains("Other", exception.Message, StringComparison.Ordinal);
            Assert.Contains("619254", exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T082, FR-012: with <c>Ignore</c>, an unknown boom positioning category is ignored and the other
        /// metrics are set
        /// </summary>
        [Fact]
        public void UnknownBoomPositioningCategoryWithIgnore_ItShould_SetTheOtherMetrics()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("boomPositioningCategory=\"Felling\"", "boomPositioningCategory=\"Other\"", StringComparison.Ordinal);

            // Act
            Stem stem = FirstStem(Read(xml, options => options.Unmatched = UnmatchedOccurrence.Ignore));

            // Assert
            Assert.Equal(0, stem.BoomAngleFelling);
            Assert.Equal(55, stem.BoomAngleLastLogCut);
            Assert.Equal(399, stem.DBH);
        }

        /// <summary>
        /// T082, FR-012: by default, an unknown latitude category fails, naming the element and the category
        /// </summary>
        [Fact]
        public void UnknownLatitudeCategory_ItShould_ThrowByDefault()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting)
                .Replace("latitudeCategory=\"North\"", "latitudeCategory=\"Up\"", StringComparison.Ordinal);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Read(xml));

            // Assert
            Assert.Contains("Latitude", exception.Message, StringComparison.Ordinal);
            Assert.Contains("Up", exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T088 (found by T057, 2026-11-14): a latitude outside a stem's coordinates, e.g. in a species group's
        /// bark function, is not a stem metric and is ignored
        /// </summary>
        [Fact]
        public void LatitudeOutsideStemCoordinates_ItShould_BeIgnored()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting).Replace(
                "      <SpeciesGroupKey>221</SpeciesGroupKey>\n    </SpeciesGroupDefinition>",
                "      <BarkFunction barkFunctionCategory=\"Skogforsk 2004, Scots pine\">\n" +
                "        <Skogforsk2004ScotsPine>\n" +
                "          <Latitude>56.6421937</Latitude>\n" +
                "        </Skogforsk2004ScotsPine>\n" +
                "      </BarkFunction>\n" +
                "      <SpeciesGroupKey>221</SpeciesGroupKey>\n    </SpeciesGroupDefinition>",
                StringComparison.Ordinal);

            // Act
            Stem stem = FirstStem(Read(xml));

            // Assert
            Assert.Contains("<BarkFunction", xml, StringComparison.Ordinal);
            Assert.Equal(56.6349311m, stem.BaseMachineLatitude);
        }

        /// <summary>
        /// T082, R2: the wrapper elements never come out; only stems and logs do
        /// </summary>
        [Fact]
        public void HarvestingDocument_ItShould_GiveNoMetricTelemetries()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Telemetry> telemetries = TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting()).ToList();

            // Assert
            Assert.Equal(5, telemetries.Count);
            Assert.All(telemetries, telemetry => Assert.True(telemetry is Stem or Log, telemetry.GetType().Name));
        }

        /// <summary>
        /// ADX spec 003, T008, R3: a stem's butt log length is its first log's machine length
        /// </summary>
        [Fact]
        public void Stem_ItShould_TakeItsFirstLogsMachineLengthAsButtLogLength()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Stem> stems = Read(xml);

            // Assert
            Assert.Equal([491, 490], stems.Select(stem => stem.ButtLogLength));
        }

        /// <summary>
        /// ADX spec 003, T008, R3: a stem without logs has a butt log length of 0
        /// </summary>
        [Fact]
        public void StemWithoutLogs_ItShould_HaveNoButtLogLength()
        {
            // Arrange
            string xml = WithoutLogs(Fragment.Read(Fragment.MinimalHarvesting));

            // Act
            List<Stem> stems = Read(xml);

            // Assert
            Assert.Equal([0, 0], stems.Select(stem => stem.ButtLogLength));
        }

        /// <summary>
        /// ADX spec 003, T008, R2, FR-015: every log carries its stem's DBH, so the butt log gives the stem's
        /// fingerprint before the stem completes
        /// </summary>
        [Fact]
        public void Log_ItShould_CarryItsStemsDbh()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalHarvesting);

            // Act
            List<Log> logs = [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting()).OfType<Log>()];

            // Assert
            Assert.Equal([399, 399, 352], logs.Select(log => log.DBH));
        }

        /// <summary>
        /// ADX spec 003, T008, R2, R3: over every committed masked sample, each stem's butt log length is its first
        /// log's machine length, and each log's DBH its stem's
        /// </summary>
        [Fact]
        public void MaskedSamples_ItShould_GiveButtLogLengthAndLogDbhFromTheirStems()
        {
            // Arrange: one document in memory at a time; the local samples are about 500 MB of XML
            int documents = 0;
            int stems = 0;

            foreach ((string name, string xml) in RealDocuments.Read(null, RealDocuments.SamplesFolder))
            {
                documents++;

                // Act
                List<Telemetry> telemetries = [.. TelemetrySerialization.Deserialize(xml, new DeserializeXmlOptions().AddHarvesting())];
                ILookup<int, Log> logs = telemetries.OfType<Log>().ToLookup(log => log.StemKey);

                // Assert
                foreach (Stem stem in telemetries.OfType<Stem>())
                {
                    stems++;
                    Log[] own = [.. logs[stem.StemKey]];
                    int expected = own.Length == 0 ? 0 : own.MinBy(log => log.LogKey)!.MachineLength;
                    Assert.True(expected == stem.ButtLogLength, $"{name}: Stem {stem.StemKey} has ButtLogLength {stem.ButtLogLength}, its first log {expected}.");
                    Assert.All(own, log => Assert.True(log.DBH == stem.DBH, $"{name}: Log {log.LogKey} of Stem {stem.StemKey} has DBH {log.DBH}, its stem {stem.DBH}."));
                }
            }

            Assert.True(documents > 0, "There are no masked samples.");
            Assert.True(stems > 0, "The masked samples hold no stems.");
        }

        private static string WithoutLogs(string xml) =>
            System.Text.RegularExpressions.Regex.Replace(xml, @"<Log>.*?</Log>", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline);
    }
}
