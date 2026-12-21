using System.ClientModel;
using System.Text.RegularExpressions;
using Azure.Identity;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// Forestry.ADX.StanForD's README examples, so the README cannot drift from the code (ADX spec 001, User Story 6,
    /// T057). Forestry.ADX's README starts with the first two
    /// </summary>
    public class ReadmeTests
    {
        private readonly FakeBlobStorage _storage = new();

        // T057 (1) - README "Quick start". The credential is created but never asked for a token (research R17)
        [Fact]
        public void Readme_Client_ItShould_CreateTheClient()
        {
            // Act
            // README: client
            AzureDataExplorerClient client = new(
                new Uri("https://account.blob.core.windows.net/telemetries"),   // the container
                new DefaultAzureCredential());
            // END README

            // Assert
            Assert.Equal("/telemetries", client.Container.AbsolutePath);
        }

        // T057 (1) - README "Quick start"
        [Fact]
        public async Task Readme_Upload_ItShould_UploadTheDocument()
        {
            // Arrange
            string path = MaskedSamples.Harvesting.Single(sample => sample.EndsWith("2026-02-18-1212.hpr.xml", StringComparison.Ordinal));
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

            // Act
            // README: upload
            using FileStream document = File.OpenRead(path);
            ClientResult<UploadResult> result = await client.UploadHarvestingAsync(document);

            foreach (UploadedBlob blob in result.Value.Blobs)
            {
                Console.WriteLine($"{blob.ResponseType}: {blob.Name}, {blob.Count} telemetries");
            }
            // END README

            // Assert
            Assert.Equal([108L, 255L], result.Value.Blobs.Select(blob => blob.Count).Order());
        }

        // T057 (2) - README "Adjusting the preset"
        [Fact]
        public void Readme_Adjust_ItShould_AdjustThePreset()
        {
            // Act
            // README: adjust
            AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddHarvesting(harvesting =>
            {
                harvesting.TargetSize = 500L * 1024 * 1024;   // bytes of JSON Lines, before compression
            });
            // END README

            // Assert
            Assert.Equal(500L * 1024 * 1024, options.Uploads[HarvestingUpload.Name].TargetSize);
        }

        // ADX spec 003, T050 - README "Identifications"
        [Fact]
        public void Readme_UseIdentification_ItShould_ChooseBothSides()
        {
            // Act
            // README: identification
            AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddHarvesting(harvesting =>
            {
                harvesting.UseIdentification(HarvestingIdentification.PapiNet);
            });
            // END README

            // Assert
            Assert.Equal("papinet", options.Uploads[HarvestingUpload.Name].CreateIdentification!().Name);
        }

        // ADX spec 005, T017 - README "Forwarding"
        [Fact]
        public async Task Readme_UploadForwarding_ItShould_UploadTheDocument()
        {
            // Arrange
            string path = MaskedSamples.Forwarding.Single(sample => sample.EndsWith("2026-01-28-1001.fpr.xml", StringComparison.Ordinal));
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions());

            // Act
            // README: forwarding
            using FileStream document = File.OpenRead(path);
            ClientResult<UploadResult> result = await client.UploadForwardingAsync(document);
            // END README

            // Assert
            Assert.Equal([1L, 1L], result.Value.Blobs.Select(blob => blob.Count));
        }

        // ADX spec 005, T017 - README "Forwarding": Harvesting keeps its own identification
        [Fact]
        public void Readme_UseForwardingIdentification_ItShould_ChooseBothSides()
        {
            // Act
            // README: forwarding identification
            AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddForwarding(forwarding =>
            {
                forwarding.UseIdentification(ForwardingIdentification.StanForD);
            });
            // END README

            // Assert
            Assert.Equal("stanford-forwarding", options.Uploads[ForwardingUpload.Name].CreateIdentification!().Name);
        }

        // T057 - every example above is in the README word for word, and the quick start in Forestry.ADX's too
        [Fact]
        public void Readme_ItShould_ShowEveryExampleAsItIsTested()
        {
            // Act
            IReadOnlyDictionary<string, string> examples = ReadmeExamples.Read("ReadmeTests.cs");

            // Assert
            Assert.Equal(["adjust", "client", "forwarding", "forwarding identification", "identification", "upload"], examples.Keys.Order(StringComparer.Ordinal));
            Assert.All(examples, example => Assert.Contains(example.Value, ReadmeExamples.ReadText("README.md"), StringComparison.Ordinal));
            Assert.All(["client", "upload"], name => Assert.Contains(examples[name], ReadmeExamples.ReadText("Forestry.ADX.md"), StringComparison.Ordinal));
        }

        // StanForD spec 003, T057 - FR-024: the README says why the contract is held to digits: StanForD gives it no
        // form, the Swedish market writes digits, and path, partition column and telemetry stay equal
        [Fact]
        public void Readme_ItShould_SayWhyTheContractIsDigits()
        {
            // Arrange
            string readme = ReadmeExamples.ReadText("README.md");

            // Act
            string section = Regex.Match(readme, @"^## Contract numbers\r?\n(.*?)(?=^## )", RegexOptions.Singleline | RegexOptions.Multiline).Groups[1].Value;

            // Assert
            Assert.NotEmpty(section);
            Assert.All(
                ["StanForD", "digits", "Swedish", "partition", "encod"],
                said => Assert.Contains(said, section, StringComparison.OrdinalIgnoreCase));
        }

        // ADX spec 005, T017 - FR-010: what a reader would otherwise get wrong about Forwarding is said
        [Theory]
        [InlineData("an object end can be lost with StanForD's identification", "stanford-forwarding", "same object key", "not stored")]
        [InlineData("a finished object can still get loads", "EndDate", "still be unloaded")]
        [InlineData("each document gives small blobs", "small blobs")]
        [InlineData("what the fingerprint is", "ObjectKey", "LocationKey", "DeliveryKey", "UnloadingTime")]
        [InlineData("what to query in ADX", "Forwarding.kql", "UniquePartialLoads()", "UniqueObjectEnds()")]
        public void Readme_Forwarding_ItShould_SayTheLimits(string subject, params string[] said)
        {
            // Arrange
            string readme = ReadmeExamples.ReadText("README.md");

            // Act
            string section = Regex.Match(readme, @"^## Forwarding\n(.*?)(?=^## )", RegexOptions.Singleline | RegexOptions.Multiline).Groups[1].Value;

            // Assert
            Assert.All(said, text => Assert.True(section.Contains(text, StringComparison.OrdinalIgnoreCase), $"{subject}: '{text}' is missing"));
        }
    }
}
