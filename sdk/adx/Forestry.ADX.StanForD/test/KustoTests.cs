using System.Text.Json;
using System.Text.RegularExpressions;
using Forestry.ADX.Tests.Fixtures;
using Forestry.ADX.StanForD.Tests.Fixtures;
using Forestry.StanForD;
using Xunit;

namespace Forestry.ADX.StanForD.Tests
{
    /// <summary>
    /// The ADX script's external tables have the columns of what is uploaded (#189). The script itself needs an ADX cluster
    /// </summary>
    public partial class KustoTests
    {
        [Theory]
        [InlineData("Stems", "stem/", typeof(Stem))]
        [InlineData("Logs", "log/", typeof(Log))]
        public async Task ExternalTable_ItShould_HaveTheUploadedColumns(string table, string folder, Type telemetry)
        {
            // Arrange
            FakeBlobStorage storage = new();
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, new FakeTokenProvider(), storage.CreateOptions());
            using FileStream document = File.OpenRead(MaskedSamples.Harvesting.First());
            await client.UploadHarvestingAsync(document);
            string line = storage.Blobs.First(blob => blob.Key.StartsWith(folder, StringComparison.Ordinal)).Value.ReadLines()[0];
            using JsonDocument uploaded = JsonDocument.Parse(line);

            // Act
            string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kusto", "Harvesting.kql"));
            string columns = Regex.Match(script, $@"external table {table} \((.*?)\)", RegexOptions.Singleline).Groups[1].Value;

            // Assert
            Assert.Equal(
                uploaded.RootElement.EnumerateObject().Select(member => $"{member.Name}:{KustoType(telemetry.GetProperty(member.Name)!.PropertyType)}"),
                Column().Matches(columns).Select(column => column.Value));
        }

        private static string KustoType(Type type) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            Type t when t == typeof(int) => "int",
            Type t when t == typeof(decimal) => "real",
            Type t when t == typeof(bool) => "bool",
            Type t when t == typeof(DateTimeOffset) => "datetime",
            _ => "string"
        };

        [GeneratedRegex(@"\w+:\w+")]
        private static partial Regex Column();
    }
}
