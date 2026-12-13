using System.Text;
using System.Text.Json;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003: manifests' names and schema (T014, T015); the identity observer's tests follow with User Story 1
    /// </summary>
    public class ManifestTests
    {
        /// <summary>
        /// R4's example
        /// </summary>
        private const string Example = """
            {"version":1,"identification":"forestry-ai","scope":["03687424","14136"],"keys":{"139323":["15:322:430"],"139324":["16:288:550"]}}
            """;

        /// <summary>
        /// T014, R5: R5's example, every character outside a-z A-Z 0-9 . escaped as its UTF-8 bytes
        /// </summary>
        [Fact]
        public void Create_ItShould_EscapeEveryOtherCharacter()
        {
            // Act
            string name = ManifestNames.Create("forestry-ai", ["03687424", "Skördare 7/B"]);

            // Assert
            Assert.Equal("manifest/forestry-ai/03687424-Sk=C3=B6rdare=207=2FB.json", name);
        }

        /// <summary>
        /// T014, R5: the joiner and the escape character are escaped themselves, so two scopes never share a name
        /// </summary>
        [Theory]
        [InlineData("-", "=2D")]
        [InlineData("=", "=3D")]
        [InlineData("a.B9", "a.B9")]
        [InlineData("🌲", "=F0=9F=8C=B2")]
        public void EscapePart_ItShould_KeepOnlyLettersDigitsAndDots(string part, string escaped)
        {
            // Act
            string actual = ManifestNames.EscapePart(part);

            // Assert
            Assert.Equal(escaped, actual);
        }

        /// <summary>
        /// T014, R5: scopes spec 001's mapping would merge get names of their own
        /// </summary>
        [Fact]
        public void Create_ForScopesThatLookAlike_ItShould_GiveEachItsOwnName()
        {
            // Act
            string[] names =
            [
                ManifestNames.Create("forestry-ai", ["Skördare 7/B"]),
                ManifestNames.Create("forestry-ai", ["Skordare-7-B"]),
                ManifestNames.Create("forestry-ai", ["Skordare", "7", "B"]),
                ManifestNames.Create("forestry-ai", ["Skordare-7", "B"]),
            ];

            // Assert
            Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
        }

        /// <summary>
        /// T014: an identification's name is a folder of a-z, 0-9 and - only
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("Forestry")]
        [InlineData("forestry/ai")]
        [InlineData("forestry_ai")]
        public void Create_WithAnIdentificationNameNotAllowed_ItShould_Throw(string identification)
        {
            // Act
            void Create() => ManifestNames.Create(identification, ["A"]);

            // Assert
            Assert.Throws<InvalidOperationException>(Create);
        }

        /// <summary>
        /// T015, R4: R4's example reads and writes back as it was
        /// </summary>
        [Fact]
        public void ReadAndWrite_ItShould_RoundTripR4sExample()
        {
            // Act
            Manifest manifest = Manifest.Read(Encoding.UTF8.GetBytes(Example), "example");
            string written = Encoding.UTF8.GetString(manifest.Write());

            // Assert
            Assert.Equal("forestry-ai", manifest.Identification);
            Assert.Equal(["03687424", "14136"], manifest.Scope);
            Assert.Equal(["15:322:430"], manifest.Find("139323"));
            Assert.Null(manifest.Find("139325"));
            Assert.Equal(Example, written);
        }

        /// <summary>
        /// T015, R4: a key gains a fingerprint after a wipe, a listed one is not added twice, and a key without
        /// fingerprints is written as []
        /// </summary>
        [Fact]
        public void Add_ItShould_ListKeysAndFingerprints()
        {
            // Arrange
            Manifest manifest = Manifest.Read(Encoding.UTF8.GetBytes(Example), "example");

            // Act
            bool reused = manifest.Add("139323", "3:251:370");
            bool again = manifest.Add("139323", "15:322:430");
            bool added = manifest.Add("139325", null);
            using JsonDocument written = JsonDocument.Parse(manifest.Write());

            // Assert
            Assert.Equal((false, false, true), (reused, again, added));
            Assert.Equal(["15:322:430", "3:251:370"], manifest.Find("139323"));
            Assert.Equal(JsonValueKind.Array, written.RootElement.GetProperty("keys").GetProperty("139325").ValueKind);
            Assert.Equal(0, written.RootElement.GetProperty("keys").GetProperty("139325").GetArrayLength());
            Assert.Equal(3, manifest.Count);
        }

        /// <summary>
        /// T015, R4: a new manifest writes the scope as written, and keys compare as written
        /// </summary>
        [Fact]
        public void NewManifest_ItShould_KeepScopeAndKeysAsWritten()
        {
            // Arrange
            Manifest manifest = new("stanford", ["M-7", "1"]);

            // Act
            manifest.Add("0139323", null);
            Manifest read = Manifest.Read(manifest.Write(), "new");

            // Assert
            Assert.Equal(["M-7", "1"], read.Scope);
            Assert.NotNull(read.Find("0139323"));
            Assert.Null(read.Find("139323"));
        }

        /// <summary>
        /// T015, R4 edge case: a manifest of a newer version fails, naming the version and the manifest
        /// </summary>
        [Fact]
        public void Read_ANewerVersion_ItShould_ThrowNamingIt()
        {
            // Arrange
            byte[] json = Encoding.UTF8.GetBytes(Example.Replace("\"version\":1", "\"version\":2", StringComparison.Ordinal));

            // Act
            void Read() => Manifest.Read(json, "manifest/forestry-ai/A.json");

            // Assert
            InvalidDataException error = Assert.Throws<InvalidDataException>(Read);
            Assert.Contains("version 2", error.Message, StringComparison.Ordinal);
            Assert.Contains("manifest/forestry-ai/A.json", error.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T015: anything else than a manifest fails as unreadable, naming it
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("{\"version\":1}")]
        [InlineData("{\"version\":1,\"identification\":\"x\",\"scope\":[],\"keys\":[]}")]
        public void Read_SomethingElse_ItShould_ThrowInvalidData(string content)
        {
            // Act
            void Read() => Manifest.Read(Encoding.UTF8.GetBytes(content), "manifest/x/A.json");

            // Assert
            InvalidDataException error = Assert.Throws<InvalidDataException>(Read);
            Assert.Contains("manifest/x/A.json", error.Message, StringComparison.Ordinal);
        }
    }
}
