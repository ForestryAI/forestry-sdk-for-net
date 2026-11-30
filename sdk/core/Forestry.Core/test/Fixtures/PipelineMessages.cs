using System.ClientModel;
using System.ClientModel.Primitives;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// Messages the tests send: an upload of a small body to a blob-like URI that never leaves the
    /// scripted transport (Core spec 001, research R8)
    /// </summary>
    public static class PipelineMessages
    {
        /// <summary>
        /// The URI every test message is sent to; the scripted transport answers it
        /// </summary>
        public static readonly Uri Uri = new("https://example.test/container/blob");

        /// <summary>
        /// A <c>PUT</c> of a small body, as a client uploading a collection would send
        /// </summary>
        public static PipelineMessage Put(ClientPipeline pipeline)
        {
            PipelineMessage message = pipeline.CreateMessage(Uri, "PUT");
            message.Request.Content = BinaryContent.Create(BinaryData.FromString("telemetries"));
            return message;
        }
    }
}
