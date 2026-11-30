namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// An <see cref="HttpClient"/> handler that retries a server error once on its own, as a resilience
    /// handler or a Polly policy would: the layer under the pipeline that stacks retries (research R13)
    /// </summary>
    public sealed class RetryingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode < 500)
            {
                return response;
            }
            response.Dispose();
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = base.Send(request, cancellationToken);
            if ((int)response.StatusCode < 500)
            {
                return response;
            }
            response.Dispose();
            return base.Send(request, cancellationToken);
        }
    }
}
