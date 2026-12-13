using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using System.Text;

namespace Forestry.ADX
{
    /// <summary>
    /// The two Blob Storage calls an upload makes, through the client's pipeline: Put Block, and Put Block List, which
    /// commits a blob and never overwrites one
    /// </summary>
    /// <remarks>
    /// Messages name the blob and the call, never the request's URL or headers: the container's URL may carry a
    /// signature (constitution S0)
    /// </remarks>
    internal sealed class TelemetryBlockOperations(ClientPipeline pipeline, Uri container)
    {
        private const string PermissionMismatch = "AuthorizationPermissionMismatch";

        private readonly string _container = container.GetLeftPart(UriPartial.Path).TrimEnd('/');

        /// <summary>
        /// A block's ID: every ID of a blob has the same length, as Blob Storage requires, and no two uploads share one,
        /// so uploads of the same blob name cannot replace each other's blocks
        /// </summary>
        /// <param name="upload">The upload's own identifier</param>
        /// <param name="index">The block's position in its blob</param>
        public static string CreateBlockId(Guid upload, int index) =>
            Convert.ToBase64String(Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{upload:N}{index:D6}")));

        /// <summary>
        /// Sends a block; it stays invisible until its blob is committed
        /// </summary>
        /// <exception cref="ClientResultException">The block was refused, after its retries</exception>
        public async Task<PipelineResponse> PutBlockAsync(
            string blob, string blockId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            PipelineResponse response = await SendAsync(
                blob, $"comp=block&blockid={Uri.EscapeDataString(blockId)}", new BinaryData(content), null, cancellationToken).ConfigureAwait(false);

            return response.Status == 201 ? response : throw Refused("Put Block", blob, response);
        }

        /// <summary>
        /// Commits a blob as these blocks, in order, unless a blob of that name exists; returns the response whatever it says
        /// </summary>
        public Task<PipelineResponse> PutBlockListAsync(
            string blob, IReadOnlyList<string> blockIds, long first, long last, long count, CancellationToken cancellationToken)
        {
            StringBuilder body = new("<?xml version=\"1.0\" encoding=\"utf-8\"?><BlockList>");
            foreach (string blockId in blockIds)
            {
                body.Append("<Latest>").Append(blockId).Append("</Latest>");
            }
            body.Append("</BlockList>");

            return SendAsync(blob, "comp=blocklist", BinaryData.FromString(body.ToString()), headers =>
            {
                headers.Set("If-None-Match", "*");
                headers.Set("x-ms-blob-content-type", "application/x-ndjson");
                headers.Set("x-ms-meta-first", first.ToString(CultureInfo.InvariantCulture));
                headers.Set("x-ms-meta-last", last.ToString(CultureInfo.InvariantCulture));
                headers.Set("x-ms-meta-count", count.ToString(CultureInfo.InvariantCulture));
            }, cancellationToken);
        }

        /// <summary>
        /// Blob Storage's error code of a response, if it has one
        /// </summary>
        public static string? GetErrorCode(PipelineResponse response) =>
            response.Headers.TryGetValue("x-ms-error-code", out string? errorCode) ? errorCode : null;

        private async Task<PipelineResponse> SendAsync(
            string blob, string query, BinaryData body, Action<PipelineRequestHeaders>? setHeaders, CancellationToken cancellationToken)
        {
            using PipelineMessage message = pipeline.CreateMessage(new Uri($"{_container}/{blob}?{query}"), "PUT");
            message.Request.Content = BinaryContent.Create(body);
            setHeaders?.Invoke(message.Request.Headers);

            await pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
            return message.ExtractResponse()!;
        }

        /// <summary>
        /// What to do about a refusal, for the ones a user can act on; empty otherwise
        /// </summary>
        public static string GetHint(string? errorCode) => errorCode == PermissionMismatch
            ? " The identity needs a role that can write blobs, such as Storage Blob Data Contributor, on the container or its account; Owner or Contributor is not enough."
            : string.Empty;

        private static ClientResultException Refused(string call, string blob, PipelineResponse response)
        {
            string? errorCode = GetErrorCode(response);
            string hint = GetHint(errorCode);

            return new ClientResultException(
                $"{call} was refused for blob '{blob}': {response.Status} {errorCode ?? response.ReasonPhrase}. Nothing of the document was committed.{hint}",
                response);
        }
    }
}
