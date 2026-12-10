using System.Text.RegularExpressions;
using System.Xml.Linq;
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;
using Xunit;

namespace Forestry.Samples.StanForD.Masking.Tests
{
    /// <summary>
    /// StanForD spec 002, User Story 1 (#155): masking kinds, kept values, trimming, consistency,
    /// repeatability and refusals (tasks.md T008-T010)
    /// </summary>
    /// <remarks>
    /// Test shells written before the review gate (C6). They compile once US1 adds <see cref="MaskingRules"/>,
    /// <see cref="MaskingMap"/>, <see cref="DocumentMasker"/>, <see cref="MaskingRefusedException"/> and
    /// <see cref="MaskingRun"/>.
    /// </remarks>
    public sealed class MaskingTests
    {
        /// <summary>
        /// Mask a fragment in memory (<see cref="Fragment.MaskInMemory"/>): a new map unless one is given
        /// </summary>
        private static (XDocument Original, XDocument Masked, MaskingMap Map) Mask(string fragment, MaskingMap? map = null)
        {
            map ??= new MaskingMap();
            (XDocument original, XDocument masked) = Fragment.MaskInMemory(fragment, map);
            return (original, masked, map);
        }

        // T008 - FR-004, R13: the contract number becomes an 8-digit Raindrop identity
        [Fact]
        public void Mask_ForAContractNumber_ItShould_Give8OtherDigits()
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.Matches("^[0-9]{8}$", Fragment.Value(masked, "ContractNumber"));
            Assert.NotEqual(Fragment.Value(original, "ContractNumber"), Fragment.Value(masked, "ContractNumber"));
        }

        // T008 - FR-005, FR-006, FR-008, clarification 2: names and other text become numbered labels by kind
        [Theory]
        [InlineData("ObjectName", "^Object [0-9]+$")]
        [InlineData("SubObjectName", "^SubObject [0-9]+$")]
        [InlineData("FirstName", "^FirstName [0-9]+$")]
        [InlineData("LastName", "^LastName [0-9]+$")]
        [InlineData("BusinessName", "^Business [0-9]+$")]
        [InlineData("Address", "^Address [0-9]+$")]
        [InlineData("RealEstateIDObject", "^RealEstate [0-9]+$")]
        public void Mask_ForANameOrText_ItShould_GiveANumberedLabel(string element, string pattern)
        {
            // Act
            (_, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.All(Fragment.Values(masked, element), value => Assert.Matches(pattern, value));
        }

        // T008 - FR-005 to FR-007, FR-012, R13: digits stay digits of the same length, GUIDs GUIDs
        [Theory]
        [InlineData("ObjectUserID")]
        [InlineData("MachineOwnerID")]
        [InlineData("BusinessID")]
        public void Mask_ForDigits_ItShould_GiveOtherDigitsOfTheSameLength(string element)
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            IReadOnlyList<string> before = Fragment.Values(original, element);
            IReadOnlyList<string> after = Fragment.Values(masked, element);
            Assert.Equal(before.Count, after.Count);

            for (int i = 0; i < before.Count; i++)
            {
                Assert.Matches("^[0-9]+$", after[i]);
                Assert.Equal(before[i].Length, after[i].Length);
                Assert.NotEqual(before[i], after[i]);
            }
        }

        // T008 - FR-007, FR-008: the machine key becomes another GUID; user ids are replaced
        [Fact]
        public void Mask_ForTheMachineAndUserIds_ItShould_ReplaceThem()
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.True(Guid.TryParse(Fragment.Value(masked, "MachineKey"), out _));
            Assert.NotEqual(Fragment.Value(original, "MachineKey"), Fragment.Value(masked, "MachineKey"));
            Assert.NotEqual(Fragment.Value(original, "MachineUserID"), Fragment.Value(masked, "MachineUserID"));
            Assert.NotEqual(Fragment.Value(original, "OperatorUserID"), Fragment.Value(masked, "OperatorUserID"));
            Assert.NotEqual(Fragment.Value(original, "SubObjectUserID"), Fragment.Value(masked, "SubObjectUserID"));
        }

        // T008 - FR-007 (#155): a machine key that is not a GUID (real machines write 18 digits) keeps its shape
        [Fact]
        public void Mask_ForAMachineKeyThatIsNoGuid_ItShould_GiveOtherDigitsOfTheSameLength()
        {
            // Arrange
            MaskingMap map = new();
            XDocument document = Fragment.Load("Harvesting.xml");
            document.Descendants(Fragment.StanForD + "MachineKey").First().Value = "123456789012345678";

            // Act
            XDocument masked = new DocumentMasker(MaskingRules.FromTool(), map).Mask(document);

            // Assert
            string mask = Fragment.Value(masked, "MachineKey");
            Assert.Matches("^[0-9]{18}$", mask);
            Assert.NotEqual("123456789012345678", mask);
        }

        // T008 - FR-007 (#155): a mapping made before shapes were kept, a GUID for 18 digits, is made again
        [Fact]
        public void Mask_ForAnOldGuidMaskOfDigits_ItShould_MaskTheDigitsAgain()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            string path = Path.Combine(folder.Path, "mapping.json");
            File.WriteAllText(path, """{ "Values": { "MachineKey": { "123456789012345678": "0a9b8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d" } } }""");
            MaskingMap map = MaskingMap.Load(path);
            XDocument document = Fragment.Load("Harvesting.xml");
            document.Descendants(Fragment.StanForD + "MachineKey").First().Value = "123456789012345678";

            // Act
            XDocument masked = new DocumentMasker(MaskingRules.FromTool(), map).Mask(document);

            // Assert
            Assert.Matches("^[0-9]{18}$", Fragment.Value(masked, "MachineKey"));
            Assert.Equal(Fragment.Value(masked, "MachineKey"), map.Values["MachineKey"]["123456789012345678"]);
        }

        // T008 - FR-006, clarification 2: e-mail at example.com, phone in the range Sweden reserves for fiction
        [Fact]
        public void Mask_ForEmailAndPhone_ItShould_GiveFictionalOnes()
        {
            // Act
            (_, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.EndsWith("@example.com", Fragment.Value(masked, "Email"));
            Assert.Matches(@"^\+46 70 174 06 (0[5-9]|[1-9][0-9])$", Fragment.Value(masked, "Phone"));
        }

        // T008 - FR-006 to FR-008: Forwarding's and quality control's own values
        [Theory]
        [InlineData("Forwarding.xml", "LocationName", "^Location [0-9]+$")]
        [InlineData("Forwarding.xml", "DeliveryName", "^Delivery [0-9]+$")]
        [InlineData("Forwarding.xml", "Street", "^Street [0-9]+$")]
        [InlineData("Forwarding.xml", "City", "^City [0-9]+$")]
        [InlineData("Forwarding.xml", "Province", "^Province [0-9]+$")]
        [InlineData("QualityControl.xml", "Measurer", "^Measurer [0-9]+$")]
        public void Mask_ForForwardingAndQualityControlNames_ItShould_GiveNumberedLabels(string fragment, string element, string pattern)
        {
            // Act
            (_, XDocument masked, _) = Mask(fragment);

            // Assert
            Assert.Matches(pattern, Fragment.Value(masked, element));
        }

        // T008 - FR-007, FR-008: session, caliper and head ids replaced, of their kind
        [Theory]
        [InlineData("Forwarding.xml", "SessionId")]
        [InlineData("QualityControl.xml", "CaliperID")]
        [InlineData("QualityControl.xml", "HeadUserID")]
        public void Mask_ForSessionAndDeviceIds_ItShould_ReplaceThem(string fragment, string element)
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask(fragment);

            // Assert
            Assert.NotEqual(Fragment.Value(original, element), Fragment.Value(masked, element));
            Assert.Equal(Fragment.Value(original, element).Length, Fragment.Value(masked, element).Length);
        }

        // T008 - FR-011: everything else is kept, byte for byte
        [Theory]
        [InlineData("StemKey")]
        [InlineData("LogKey")]
        [InlineData("ObjectKey")]
        [InlineData("OperatorKey")]
        [InlineData("SpeciesGroupKey")]
        [InlineData("ProductKey")]
        [InlineData("SpeciesGroupName")]
        [InlineData("ProductName")]
        [InlineData("ProductInfo")]
        [InlineData("LogVolume")]
        [InlineData("LogDiameter")]
        [InlineData("LogLength")]
        [InlineData("DBH")]
        [InlineData("CreationDate")]
        [InlineData("StartDate")]
        [InlineData("CuttingReason")]
        [InlineData("MachineBaseManufacturer")]
        public void Mask_ForAKeptElement_ItShould_KeepItsValue(string element)
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.Equal(Fragment.Values(original, element), Fragment.Values(masked, element));
        }

        // T008 - US1-7, FR-010, FR-022, R22: Sender's Extension and the five definitions are removed
        [Theory]
        [InlineData("Extension")]
        [InlineData("Grades")]
        [InlineData("ButtEndProfileExtrapolation")]
        [InlineData("DiameterDefinition")]
        [InlineData("LengthDefinition")]
        [InlineData("ProductMatrixes")]
        public void Mask_ForATrimmedElement_ItShould_RemoveIt(string element)
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");

            // Assert
            Assert.NotEmpty(Fragment.Values(original, element));
            Assert.Empty(Fragment.Values(masked, element));
        }

        // T008 - US1-7, SC-004: the masked, trimmed document gives the same stems and logs
        [Fact]
        public void Mask_ForAHarvestingDocument_ItShould_DeserializeToTheSameStemsAndLogs()
        {
            // Arrange
            (XDocument original, XDocument masked, _) = Mask("Harvesting.xml");
            DeserializeXmlOptions before = new DeserializeXmlOptions().AddHarvesting();
            DeserializeXmlOptions after = new DeserializeXmlOptions().AddHarvesting();

            // Act
            List<Telemetry> originals = [.. TelemetrySerialization.Deserialize(original.ToString(SaveOptions.DisableFormatting), before)];
            List<Telemetry> maskeds = [.. TelemetrySerialization.Deserialize(masked.ToString(SaveOptions.DisableFormatting), after)];

            // Assert
            Assert.Equal(originals.OfType<Stem>().Count(), maskeds.OfType<Stem>().Count());
            Assert.Equal(originals.OfType<Log>().Select(log => (log.MachineVolumeOverBark, log.MachineLength)), maskeds.OfType<Log>().Select(log => (log.MachineVolumeOverBark, log.MachineLength)));
            Assert.Equal(originals.OfType<Stem>().Select(stem => stem.DBH), maskeds.OfType<Stem>().Select(stem => stem.DBH));
        }

        // T009 - US1-3, FR-012: one real value masks to the same value in two documents
        [Theory]
        [InlineData("ContractNumber")]
        [InlineData("MachineKey")]
        [InlineData("OperatorUserID")]
        [InlineData("ObjectName")]
        [InlineData("LastName")]
        public void Mask_ForAValueInTwoDocuments_ItShould_GiveTheSameMask(string element)
        {
            // Arrange
            MaskingMap map = new();

            // Act
            (_, XDocument first, _) = Mask("Harvesting.xml", map);
            (_, XDocument next, _) = Mask("HarvestingNext.xml", map);

            // Assert: the last of each, the operator's for LastName (Harvesting.xml names the contractor first)
            Assert.Equal(Fragment.Values(first, element)[^1], Fragment.Values(next, element)[^1]);
        }

        // T009 - US1-3: the contract masks the same in a Harvesting and a Forwarding document
        [Fact]
        public void Mask_ForTheContractInTwoMessages_ItShould_GiveTheSameNumber()
        {
            // Arrange
            MaskingMap map = new();

            // Act
            (_, XDocument harvesting, _) = Mask("Harvesting.xml", map);
            (_, XDocument forwarding, _) = Mask("Forwarding.xml", map);

            // Assert
            Assert.Equal(Fragment.Value(harvesting, "ContractNumber"), Fragment.Value(forwarding, "ContractNumber"));
        }

        // T009 - US1-4, FR-013: masking again with the saved mapping gives the same bytes and adds nothing
        [Fact]
        public void Mask_AgainWithTheSavedMapping_ItShould_GiveTheSameBytes()
        {
            // Arrange
            using TemporaryFolder folder = TemporaryFolder.Create();   // deleted when the test ends
            string path = Path.Combine(folder.Path, "mapping.json");
            (_, XDocument first, MaskingMap map) = Mask("Harvesting.xml");
            map.Save(path);
            int count = map.Count;

            // Act
            MaskingMap loaded = MaskingMap.Load(path);
            (_, XDocument second, _) = Mask("Harvesting.xml", loaded);

            // Assert
            Assert.Equal(first.ToString(SaveOptions.DisableFormatting), second.ToString(SaveOptions.DisableFormatting));
            Assert.Equal(count, loaded.Count);
        }

        // T009 - R15: the formatting outside masked text is kept
        [Fact]
        public void Mask_ForADocument_ItShould_KeepItsLinesAndIndentation()
        {
            // Act
            (XDocument original, XDocument masked, _) = Mask("HarvestingNext.xml");

            // Assert
            string[] before = original.ToString(SaveOptions.DisableFormatting).Split('\n');
            string[] after = masked.ToString(SaveOptions.DisableFormatting).Split('\n');
            Assert.Equal(before.Length, after.Length);
            Assert.Equal(before.Select(line => line.Length - line.TrimStart().Length), after.Select(line => line.Length - line.TrimStart().Length));
        }

        // T010 - FR-014, clarification 3: an element without a rule refuses the whole document, naming it
        [Fact]
        public void Mask_ForAnElementWithoutARule_ItShould_RefuseTheDocumentNamingIt()
        {
            // Act
            MaskingRefusedException exception = Assert.Throws<MaskingRefusedException>(() => Mask("Unknown.xml"));

            // Assert
            Assert.Equal("OperatorsFavouriteCafe", exception.Element);
            Assert.Equal("HarvestedProduction/Machine/OperatorsFavouriteCafe", exception.Path);
            Assert.Contains("OperatorsFavouriteCafe", exception.Message);
            Assert.DoesNotContain("Café", exception.Message);   // never the value
        }

        // T010 - FR-015, S1: the output may not be inside the staging folder, nor the staging folder inside the repository
        [Fact]
        public void Run_ForAnOutputInsideTheStagingFolder_ItShould_BeRefused()
        {
            // Arrange
            using TemporaryFolder staging = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => MaskingRun.Run(staging.Path, ["A"], Path.Combine(staging.Path, "out")));

            // Assert
            Assert.Contains("staging", exception.Message);
        }

        [Fact]
        public void Run_ForAStagingFolderInsideTheRepository_ItShould_BeRefused()
        {
            // Arrange
            string repository = Fragment.RepositoryRoot();
            using TemporaryFolder output = TemporaryFolder.Create();   // deleted when the test ends

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => MaskingRun.Run(Path.Combine(repository, "samples"), ["A"], output.Path));

            // Assert
            Assert.Contains("repository", exception.Message);
        }

        // T008 - FR-006, FR-008: a business's name inside a product's name is replaced by its mask, the rest kept
        [Fact]
        public void Mask_ForABusinessNameInAProductName_ItShould_ReplaceJustTheName()
        {
            // Arrange: the product named after its buyer, whose name comes later in the document
            MaskingMap map = new();
            XDocument document = Fragment.Load("Harvesting.xml");
            document.Descendants(Fragment.StanForD + "ProductName").First().Value = "Example Sawmill spruce sawlog";
            document.Descendants(Fragment.StanForD + "ProductUserID").First().Value = "Example_Sawmill_Gran";

            // Act
            XDocument masked = new DocumentMasker(MaskingRules.FromTool(), map).Mask(document);

            // Assert
            string business = map.Values["Business"]["Example Sawmill"];
            Assert.Equal($"{business} spruce sawlog", Fragment.Value(masked, "ProductName"));
            Assert.Equal("Example_Sawmill_Gran", Fragment.Value(masked, "ProductUserID"));   // not a whole word here: '_' joins words
        }

        // T008 - a known name starting or ending a word takes the word; one inside a longer word is left
        [Theory]
        [InlineData("Testberg timber", "LastName 1 timber")]
        [InlineData("Testbergs timber", "LastName 1 timber")]
        [InlineData("Gran_Testbergsmassa", "Gran_LastName 1")]
        [InlineData("Storatestbergsvik", "Storatestbergsvik")]
        [InlineData("Spruce", "Spruce")]
        public void ReplaceWord_ForAWord_ItShould_ReplaceOnlyWholeWords(string text, string expected)
        {
            // Act
            string replaced = DocumentMasker.ReplaceWord(text, "Testberg", "LastName 1");

            // Assert
            Assert.Equal(expected, replaced);
        }

        // T008 - the map never holds a mask that is itself a real value
        [Fact]
        public void Mask_ForTheHarvestingFragment_ItShould_LeaveNoRealValueInTheText()
        {
            // Act
            (_, XDocument masked, MaskingMap map) = Mask("Harvesting.xml");

            // Assert
            string text = masked.ToString(SaveOptions.DisableFormatting);
            Assert.All(map.RealValues.Where(real => real.Value.Length >= 6), real => Assert.DoesNotContain(real.Value, text, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotMatch(new Regex("Testberg|Provsson|Exempelskog"), text);
        }
    }
}
