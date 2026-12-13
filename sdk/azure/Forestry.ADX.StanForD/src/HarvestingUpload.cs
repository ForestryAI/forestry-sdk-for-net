using System.ClientModel;
using System.IO.Pipelines;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Xml;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// Uploads StanForD Harvesting documents in one call, with a preset that can be adjusted
    /// </summary>
    public static class HarvestingUpload
    {
        /// <summary>
        /// The preset's name in <see cref="AzureDataExplorerClientOptions.Uploads"/>
        /// </summary>
        public const string Name = "Harvesting";

        /// <summary>
        /// For clients whose options have no preset of their own
        /// </summary>
        private static readonly UploadOptions Default = CreateOptions();

        /// <summary>
        /// Creates the preset: stems and logs, placed by <see cref="HarvestingBlobDefinition"/>, with the default sizes,
        /// and <see cref="HarvestingIdentification.ForestryAI"/>, so a copy of a stem is not stored again (ADX spec 003)
        /// </summary>
        /// <returns>New upload options</returns>
        public static UploadOptions CreateOptions() =>
            new UploadOptions(static () => new DeserializeXmlOptions().AddHarvesting(), new SerializeJsonLinesOptions().AddHarvesting())
            {
                CreateBlobDefinition = static () => new HarvestingBlobDefinition()
            }.UseIdentification(HarvestingIdentification.ForestryAI);

        /// <summary>
        /// Adds the preset to a client's options, or adjusts the one already there. Only needed to adjust it
        /// </summary>
        /// <param name="options">The client's options, before the client is used</param>
        /// <param name="configure">Adjusts the preset, e.g. its target size</param>
        /// <returns>The same options</returns>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> is null</exception>
        public static AzureDataExplorerClientOptions AddHarvesting(
            this AzureDataExplorerClientOptions options, Action<UploadOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            if (!options.Uploads.TryGetValue(Name, out UploadOptions? harvesting))
            {
                harvesting = CreateOptions();
                options.Uploads.Add(Name, harvesting);
            }

            configure?.Invoke(harvesting);
            return options;
        }

        /// <summary>
        /// Sets both sides of Harvesting's identity from one choice (ADX spec 003, R15): the deserialization's
        /// <c>MetricIdentification</c> and the upload's <see cref="UploadOptions.CreateIdentification"/>, so a stem's
        /// <c>Id</c> and its manifest agree
        /// </summary>
        /// <param name="options">Harvesting's upload options, e.g. in <see cref="AddHarvesting"/></param>
        /// <param name="identification">The choice</param>
        /// <returns>The options</returns>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="identification"/> is null</exception>
        public static UploadOptions UseIdentification(this UploadOptions options, HarvestingIdentification identification)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(identification);

            MetricIdentification metricIdentification = identification.MetricIdentification;
            options.CreateDeserializeOptions = () => new DeserializeXmlOptions().AddHarvesting(harvesting => harvesting.MetricIdentification = metricIdentification);
            options.CreateIdentification = identification.CreateIdentification;
            return options;
        }

        /// <summary>
        /// Uploads the stems and logs of a Harvesting document
        /// </summary>
        /// <param name="client">The client</param>
        /// <param name="document">The document; left open</param>
        /// <param name="cancellationToken">Cancels reading and sending; once the document is read, its commits run to their end</param>
        /// <returns>What was done with each blob</returns>
        /// <exception cref="ArgumentNullException"><paramref name="client"/> or <paramref name="document"/> is null</exception>
        /// <seealso cref="AzureDataExplorerClient.UploadAsync(Stream, UploadOptions, CancellationToken)"/>
        public static Task<ClientResult<UploadResult>> UploadHarvestingAsync(
            this AzureDataExplorerClient client, Stream document, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client.UploadAsync(document, GetOptions(client), cancellationToken);
        }

        /// <inheritdoc cref="UploadHarvestingAsync(AzureDataExplorerClient, Stream, CancellationToken)"/>
        public static Task<ClientResult<UploadResult>> UploadHarvestingAsync(
            this AzureDataExplorerClient client, PipeReader document, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client.UploadAsync(document, GetOptions(client), cancellationToken);
        }

        private static UploadOptions GetOptions(AzureDataExplorerClient client) =>
            client.Options.Uploads.TryGetValue(Name, out UploadOptions? harvesting) ? harvesting : Default;
    }
}
