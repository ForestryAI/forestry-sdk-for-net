using System.ClientModel;
using System.ClientModel.Primitives;

namespace Forestry.Core
{
    /// <summary>
    /// Authenticates each request with a bearer token from an <see cref="AuthenticationTokenProvider"/>, reusing the
    /// token until shortly before it expires.
    /// </summary>
    /// <remarks>
    /// <para>
    /// System.ClientModel's <see cref="BearerTokenPolicy"/> asks its provider for a token on every request and keeps
    /// none. With a provider that keeps none either, such as Azure.Identity's Azure CLI credential (about a second a
    /// token), every request pays for a new token (#222). This policy asks again only when the token's
    /// <see cref="AuthenticationToken.RefreshOn"/> has passed, or 5 minutes before <see cref="AuthenticationToken.ExpiresOn"/>.
    /// </para>
    /// <para>
    /// One request at a time asks for a token; the others wait for it. When asking again fails while the token held
    /// has not expired, the request goes on with it, and the next one asks again. A <c>401</c> response drops the token
    /// held, so the next request, a retry included, asks for a new one. A request retried after the token expired gets
    /// a new one, since the policy runs on every try. A token without an expiry is not reused.
    /// </para>
    /// <para>
    /// The token is never written into an exception or anything else the policy writes (constitution S0).
    /// </para>
    /// </remarks>
    public class ForestryBearerTokenPolicy : PipelinePolicy
    {
        /// <summary>
        /// How long before its expiry a token is replaced, when its provider gives no refresh time
        /// </summary>
        public static readonly TimeSpan RefreshBeforeExpiry = TimeSpan.FromMinutes(5);

        private readonly AuthenticationTokenProvider _provider;
        private readonly GetTokenOptions _options;
        private readonly SemaphoreSlim _asking = new(1, 1);
        private AuthenticationToken? _token;

        /// <summary>
        /// Creates a policy asking <paramref name="provider"/> for tokens of one scope
        /// </summary>
        /// <param name="provider">The provider, e.g. Azure.Identity's <c>DefaultAzureCredential</c></param>
        /// <param name="scope">The scope, e.g. <c>https://storage.azure.com/.default</c></param>
        /// <param name="timeProvider">The clock expiry is compared with; <see cref="TimeProvider.System"/> when not given</param>
        /// <exception cref="ArgumentNullException"><paramref name="provider"/> or <paramref name="scope"/> is null</exception>
        /// <exception cref="ArgumentException"><paramref name="scope"/> is empty</exception>
        public ForestryBearerTokenPolicy(AuthenticationTokenProvider provider, string scope, TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(provider);
            ArgumentException.ThrowIfNullOrEmpty(scope);

            _provider = provider;
            TimeProvider = timeProvider ?? TimeProvider.System;

            Dictionary<string, object> properties = new()
            {
                [GetTokenOptions.ScopesPropertyName] = new ReadOnlyMemory<string>([scope])
            };
            _options = provider.CreateTokenOptions(properties) ?? new GetTokenOptions(properties);
        }

        /// <summary>
        /// The clock expiry is compared with
        /// </summary>
        public TimeProvider TimeProvider { get; }

        /// <inheritdoc/>
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            ArgumentNullException.ThrowIfNull(message);

            AuthenticationToken token = _token is { } held && IsFresh(held) ? held : Renew(message.CancellationToken);
            Authorize(message, token);
            ProcessNext(message, pipeline, currentIndex);
            DropWhenRefused(message, token);
        }

        /// <inheritdoc/>
        public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            ArgumentNullException.ThrowIfNull(message);

            AuthenticationToken token = _token is { } held && IsFresh(held)
                ? held
                : await RenewAsync(message.CancellationToken).ConfigureAwait(false);
            Authorize(message, token);
            await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
            DropWhenRefused(message, token);
        }

        private AuthenticationToken Renew(CancellationToken cancellationToken)
        {
            _asking.Wait(cancellationToken);

            try
            {
                // another request may have renewed it while this one waited
                if (_token is { } held && IsFresh(held))
                {
                    return held;
                }

                return Keep(() => _provider.GetToken(_options, cancellationToken));
            }
            finally
            {
                _asking.Release();
            }
        }

        private async ValueTask<AuthenticationToken> RenewAsync(CancellationToken cancellationToken)
        {
            await _asking.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                if (_token is { } held && IsFresh(held))
                {
                    return held;
                }

                AuthenticationToken? asked = null;
                Exception? failure = null;

                try
                {
                    asked = await _provider.GetTokenAsync(_options, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failure = exception;
                }

                return Keep(() => asked ?? throw failure!);
            }
            finally
            {
                _asking.Release();
            }
        }

        /// <summary>
        /// Holds the token asked for; when asking failed, goes on with the token held while it has not expired
        /// </summary>
        private AuthenticationToken Keep(Func<AuthenticationToken> ask)
        {
            try
            {
                AuthenticationToken token = ask();
                _token = token;
                return token;
            }
            catch (Exception exception) when (exception is not OperationCanceledException
                && _token is { ExpiresOn: { } expiresOn } held && TimeProvider.GetUtcNow() < expiresOn)
            {
                return held;
            }
        }

        /// <summary>
        /// A token is reused until its refresh time, or 5 minutes before it expires; one without an expiry is not
        /// reused
        /// </summary>
        private bool IsFresh(AuthenticationToken token)
        {
            if (token.ExpiresOn is not { } expiresOn)
            {
                return false;
            }

            DateTimeOffset refreshOn = token.RefreshOn is { } refresh && refresh < expiresOn ? refresh : expiresOn - RefreshBeforeExpiry;
            return TimeProvider.GetUtcNow() < refreshOn;
        }

        private static void Authorize(PipelineMessage message, AuthenticationToken token) =>
            message.Request.Headers.Set("Authorization", $"Bearer {token.TokenValue}");

        /// <summary>
        /// A <c>401</c> drops the token used, unless another request has replaced it already
        /// </summary>
        private void DropWhenRefused(PipelineMessage message, AuthenticationToken used)
        {
            if (message.Response?.Status == 401)
            {
                Interlocked.CompareExchange(ref _token, null, used);
            }
        }
    }
}
