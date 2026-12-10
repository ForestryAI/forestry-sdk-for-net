using System.ClientModel;
using System.ClientModel.Primitives;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A credential giving a fixed token, recording what it was asked for (ADX spec 001, research R13, R17). It
    /// stands in for authentication only; nothing local can stand in for Azure's authorization.
    /// </summary>
    public sealed class FakeTokenProvider : AuthenticationTokenProvider
    {
        /// <summary>
        /// The token, looked for wherever it must not appear (constitution S0)
        /// </summary>
        public const string Token = "secret-token-123";

        private readonly Lock _gate = new();
        private readonly List<string> _scopes = [];

        /// <summary>
        /// Thrown instead of giving a token, when set
        /// </summary>
        public Exception? Failure { get; init; }

        /// <summary>
        /// The scopes of each request for a token, in order
        /// </summary>
        public IReadOnlyList<string> Scopes
        {
            get
            {
                lock (_gate)
                {
                    return [.. _scopes];
                }
            }
        }

        public override GetTokenOptions? CreateTokenOptions(IReadOnlyDictionary<string, object> properties) => new(properties);

        public override AuthenticationToken GetToken(GetTokenOptions options, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                _scopes.Add(string.Join(' ', ((ReadOnlyMemory<string>)options.Properties[GetTokenOptions.ScopesPropertyName]).ToArray()));
            }

            return Failure is null
                ? new AuthenticationToken(Token, "Bearer", DateTimeOffset.UtcNow.AddHours(1))
                : throw Failure;
        }

        public override ValueTask<AuthenticationToken> GetTokenAsync(GetTokenOptions options, CancellationToken cancellationToken) =>
            new(GetToken(options, cancellationToken));
    }
}
