using System.ClientModel;
using Forestry.ADX.Tests.Fixtures;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// The credential: how it is used, what happens when Blob Storage refuses it, and that it is never written
    /// out (ADX spec 001, User Story 1; research R2, R12, R17). Azure's real authorization is checked by hand (T062).
    /// </summary>
    public class CredentialTests
    {
        private const string Signature = "secret-sig-456";

        private readonly FakeBlobStorage _storage = new();

        private readonly FakeTokenProvider _credential = new();

        /// <summary>
        /// T013, R17: the token is asked for with the scope of Azure Storage
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_AskForATokenForAzureStorage()
        {
            // Arrange
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            await UploadAsync(client);

            // Assert
            Assert.NotEmpty(_credential.Scopes);
            Assert.All(_credential.Scopes, scope => Assert.Equal("https://storage.azure.com/.default", scope));
        }

        /// <summary>
        /// T013, US1-4: every call carries the token: each block, and the one commit after the final block. The token
        /// comes from the credential, never from a call to Blob Storage
        /// </summary>
        [Fact]
        public async Task UploadAsync_ItShould_SendTheTokenWithEveryCall()
        {
            // Arrange
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            await UploadAsync(client, TestDocuments.Create(200), blockSize: 1024);

            // Assert
            Assert.True(_storage.Count(BlobCall.PutBlock) > 1);
            Assert.Equal(1, _storage.Count(BlobCall.PutBlockList));
            Assert.All(_storage.Calls, call => Assert.Equal($"Bearer {FakeTokenProvider.Token}", call.Headers["Authorization"]));
        }

        /// <summary>
        /// T013, R2, #222: a retry goes through the token policy again, which reuses a token that has not expired
        /// (Forestry.Core's tests cover a retry after expiry)
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenACallIsRetried_ItShould_ReuseTheToken()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlock, 503, "ServerBusy", times: 1);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            await UploadAsync(client);

            // Assert
            Assert.Equal([BlobCall.PutBlock, BlobCall.PutBlock, BlobCall.PutBlockList], _storage.Calls.Select(call => call.Call));
            Assert.Single(_credential.Scopes);
        }

        /// <summary>
        /// T016, R17: a refused credential ends the upload at once, with nothing committed
        /// </summary>
        [Theory]
        [InlineData(401, "InvalidAuthenticationInfo")]
        [InlineData(403, "AuthorizationPermissionMismatch")]
        public async Task UploadAsync_WhenABlockIsRefused_ItShould_ThrowWithoutRetrying(int status, string errorCode)
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlock, status, errorCode);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            ClientResultException exception = await Assert.ThrowsAsync<ClientResultException>(() => UploadAsync(client));

            // Assert
            Assert.Equal(status, exception.Status);
            Assert.Equal(1, _storage.Count(BlobCall.PutBlock));
            Assert.Equal(0, _storage.Count(BlobCall.PutBlockList));
        }

        /// <summary>
        /// T016, R12: the message says which call on which blob was refused, and why
        /// </summary>
        [Theory]
        [InlineData(401, "InvalidAuthenticationInfo")]
        [InlineData(403, "AuthorizationPermissionMismatch")]
        public async Task UploadAsync_WhenABlockIsRefused_ItShould_SayWhatWasRefused(int status, string errorCode)
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlock, status, errorCode);
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            ClientResultException exception = await Assert.ThrowsAsync<ClientResultException>(() => UploadAsync(client));

            // Assert
            Assert.Contains("Put Block", exception.Message);
            Assert.Contains(TestDocuments.BlobName, exception.Message);
            Assert.Contains($"{status}", exception.Message);
            Assert.Contains(errorCode, exception.Message);
        }

        /// <summary>
        /// T016, R17: a missing role is the usual reason for this 403, so the message names the role
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheIdentityLacksPermission_ItShould_NameTheRoleNeeded()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlock, 403, "AuthorizationPermissionMismatch");
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            ClientResultException exception = await Assert.ThrowsAsync<ClientResultException>(() => UploadAsync(client));

            // Assert
            Assert.Contains("Storage Blob Data Contributor", exception.Message);
        }

        /// <summary>
        /// T016, R11: a refused commit is an outcome, not an exception
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheCommitIsRefused_ItShould_ReportTheBlobAsNotCommitted()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch");
            AzureDataExplorerClient client = new(FakeBlobStorage.Container, _credential, _storage.CreateOptions());

            // Act
            ClientResult<UploadResult> result = await UploadAsync(client);

            // Assert
            UploadedBlob blob = Assert.Single(result.Value.Blobs);
            Assert.Equal(UploadResponseType.NotCommitted, blob.ResponseType);
            Assert.Equal(403, blob.Status);
            Assert.Equal("AuthorizationPermissionMismatch", blob.ErrorCode);
        }

        /// <summary>
        /// T016, US1-8, S0: no exception carries the token or the container's signature
        /// </summary>
        [Theory]
        [InlineData("a refused block")]
        [InlineData("an unreadable document")]
        [InlineData("a failing credential")]
        public async Task UploadAsync_WhenItFails_ItShould_KeepSecretsOutOfTheException(string failure)
        {
            // Arrange
            FakeTokenProvider credential = failure == "a failing credential"
                ? new FakeTokenProvider { Failure = new InvalidOperationException("No token") }
                : _credential;
            if (failure == "a refused block")
            {
                _storage.Fail(BlobCall.PutBlock, 403, "AuthorizationPermissionMismatch");
            }
            AzureDataExplorerClient client = new(WithSignature(), credential, _storage.CreateOptions());
            byte[] document = TestDocuments.Create(10, unreadable: failure == "an unreadable document" ? 5 : null);

            // Act
            Exception exception = await Assert.ThrowsAnyAsync<Exception>(() => UploadAsync(client, document));

            // Assert
            Assert.DoesNotContain(FakeTokenProvider.Token, exception.ToString());
            Assert.DoesNotContain(Signature, exception.ToString());
        }

        /// <summary>
        /// T016, US1-8, S0: nor does the result of an upload
        /// </summary>
        [Fact]
        public async Task UploadAsync_WhenTheCommitIsRefused_ItShould_KeepSecretsOutOfTheResult()
        {
            // Arrange
            _storage.Fail(BlobCall.PutBlockList, 403, "AuthorizationPermissionMismatch");
            AzureDataExplorerClient client = new(WithSignature(), _credential, _storage.CreateOptions());

            // Act
            ClientResult<UploadResult> result = await UploadAsync(client);

            // Assert
            UploadedBlob blob = Assert.Single(result.Value.Blobs);
            string text = $"{blob} {blob.Name} {blob.ErrorCode}";
            Assert.DoesNotContain(FakeTokenProvider.Token, text);
            Assert.DoesNotContain(Signature, text);
        }

        private static Uri WithSignature() => new($"{FakeBlobStorage.Container}?sig={Signature}");

        private static async Task<ClientResult<UploadResult>> UploadAsync(
            AzureDataExplorerClient client, byte[]? document = null, long? blockSize = null)
        {
            UploadOptions options = TestDocuments.CreateUploadOptions();
            options.BlockSize = blockSize ?? options.BlockSize;
            using Stream stream = TestDocuments.AsStream(document ?? TestDocuments.Create(10));
            return await client.UploadAsync(stream, options);
        }
    }
}
