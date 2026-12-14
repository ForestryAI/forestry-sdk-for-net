using System.ClientModel;
using System.ClientModel.Primitives;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// An <see cref="AuthenticationTokenProvider"/> that counts the tokens asked for and numbers them,
    /// <c>token-1</c>, <c>token-2</c>, ..., each valid for <see cref="Lifetime"/> from the clock's now (#222)
    /// </summary>
    public sealed class CountingTokenProvider(TimeProvider clock) : AuthenticationTokenProvider
    {
        private int _asked;

        /// <summary>
        /// How long each token is valid
        /// </summary>
        public TimeSpan Lifetime { get; init; } = TimeSpan.FromHours(1);

        /// <summary>
        /// When set, how long after it is given each token should be refreshed
        /// </summary>
        public TimeSpan? RefreshAfter { get; init; }

        /// <summary>
        /// Thrown instead of giving a token while set
        /// </summary>
        public Exception? Failure { get; set; }

        /// <summary>
        /// Lets each request for a token wait, e.g. to have several requests ask at once
        /// </summary>
        public Task? Gate { get; set; }

        /// <summary>
        /// How many tokens were asked for, failed ones included
        /// </summary>
        public int Asked => Volatile.Read(ref _asked);

        public override GetTokenOptions? CreateTokenOptions(IReadOnlyDictionary<string, object> properties) => new(properties);

        public override AuthenticationToken GetToken(GetTokenOptions options, CancellationToken cancellationToken)
        {
            int number = Interlocked.Increment(ref _asked);
            Gate?.GetAwaiter().GetResult();
            return Failure is null ? Create(number) : throw Failure;
        }

        public override async ValueTask<AuthenticationToken> GetTokenAsync(GetTokenOptions options, CancellationToken cancellationToken)
        {
            int number = Interlocked.Increment(ref _asked);

            if (Gate is not null)
            {
                await Gate.ConfigureAwait(false);
            }

            return Failure is null ? Create(number) : throw Failure;
        }

        private AuthenticationToken Create(int number)
        {
            DateTimeOffset now = clock.GetUtcNow();
            return new AuthenticationToken($"token-{number}", "Bearer", now + Lifetime, now + RefreshAfter);
        }
    }
}
