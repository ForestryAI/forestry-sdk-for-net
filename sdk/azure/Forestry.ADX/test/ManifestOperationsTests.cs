using System.ClientModel;
using System.Text;
using Forestry.ADX.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Forestry.ADX.Tests
{
    /// <summary>
    /// ADX spec 003, T020: the manifests' Blob Storage calls against Blob Storage in memory (research R6)
    /// </summary>
    public class ManifestOperationsTests
    {
        private const string Name = "manifest/test/M7-A.json";

        private static readonly byte[] Empty = new Manifest("test", ["M7", "A"]).Write();

        private readonly FakeTimeProvider _time = new();

        private readonly FakeBlobStorage _storage;

        private readonly ManifestOperations _operations;

        public ManifestOperationsTests()
        {
            _storage = new FakeBlobStorage(_time);
            _operations = new AzureDataExplorerClient(FakeBlobStorage.Container, new FakeTokenProvider(), _storage.CreateOptions()).Manifests;
        }

        /// <summary>
        /// T020: a manifest is created once; a second create finds it and leaves it as it is
        /// </summary>
        [Fact]
        public async Task CreateAsync_ItShould_CreateOnlyAMissingManifest()
        {
            // Act
            bool first = await _operations.CreateAsync(Name, Empty, CancellationToken.None);
            bool second = await _operations.CreateAsync(Name, Encoding.UTF8.GetBytes("{}"), CancellationToken.None);

            // Assert
            Assert.Equal((true, false), (first, second));
            Assert.Equal(Empty, _storage.Blobs[Name].Content);
            Assert.Equal("application/json", _storage.Blobs[Name].ContentType);
            Assert.All(_storage.Calls, call => Assert.Equal("*", call.Headers["If-None-Match"]));
        }

        /// <summary>
        /// T020: a manifest is read whole up to the limit; past it, the read fails naming the manifest
        /// </summary>
        [Fact]
        public async Task ReadAsync_ItShould_ReadUpToTheLimit()
        {
            // Arrange
            _storage.Seed(Name, Empty);

            // Act
            byte[] read = await _operations.ReadAsync(Name, Empty.Length, CancellationToken.None);
            Task TooSmall() => _operations.ReadAsync(Name, Empty.Length - 1, CancellationToken.None);

            // Assert
            Assert.Equal(Empty, read);
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(TooSmall);
            Assert.Contains(Name, error.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T020: a missing manifest cannot be read
        /// </summary>
        [Fact]
        public async Task ReadAsync_WhenTheManifestIsMissing_ItShould_Throw()
        {
            // Act
            Task Read() => _operations.ReadAsync(Name, 1024, CancellationToken.None);

            // Assert
            ClientResultException error = await Assert.ThrowsAsync<ClientResultException>(Read);
            Assert.Equal(404, error.Status);
            Assert.Contains(Name, error.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// T020, R6: a lease lasts 15 seconds; while it is held another acquire gets nothing, after it expires one does
        /// </summary>
        [Fact]
        public async Task AcquireLeaseAsync_ItShould_LeaseFor15Seconds()
        {
            // Arrange
            _storage.Seed(Name, Empty);

            // Act
            string? first = await _operations.AcquireLeaseAsync(Name, CancellationToken.None);
            string? whileHeld = await _operations.AcquireLeaseAsync(Name, CancellationToken.None);
            _time.Advance(TimeSpan.FromSeconds(16));
            string? afterExpiry = await _operations.AcquireLeaseAsync(Name, CancellationToken.None);

            // Assert
            Assert.NotNull(first);
            Assert.Null(whileHeld);
            Assert.NotNull(afterExpiry);
            Assert.NotEqual(first, afterExpiry);
            Assert.All(_storage.Calls, call => Assert.Equal("15", call.Headers["x-ms-lease-duration"]));
        }

        /// <summary>
        /// T020, R7: a manifest is saved under its lease, renewed, then released for the next upload
        /// </summary>
        [Fact]
        public async Task SaveRenewAndRelease_ItShould_WorkUnderTheLease()
        {
            // Arrange
            _storage.Seed(Name, Empty);
            string leaseId = (await _operations.AcquireLeaseAsync(Name, CancellationToken.None))!;
            byte[] saved = Encoding.UTF8.GetBytes("""{"version":1,"identification":"test","scope":["M7","A"],"keys":{"1":[]}}""");

            // Act
            _time.Advance(TimeSpan.FromSeconds(10));
            await _operations.RenewLeaseAsync(Name, leaseId, CancellationToken.None);
            _time.Advance(TimeSpan.FromSeconds(10));
            await _operations.SaveAsync(Name, leaseId, saved, CancellationToken.None);
            await _operations.ReleaseLeaseAsync(Name, leaseId, CancellationToken.None);

            // Assert
            Assert.Equal(saved, _storage.Blobs[Name].Content);
            Assert.False(_storage.IsLeased(Name));
        }

        /// <summary>
        /// T020, R6: a lease another upload took meanwhile is lost: saving and renewing fail, naming the manifest
        /// </summary>
        [Fact]
        public async Task SaveAndRenew_WhenTheLeaseIsLost_ItShould_Throw()
        {
            // Arrange
            _storage.Seed(Name, Empty);
            string leaseId = (await _operations.AcquireLeaseAsync(Name, CancellationToken.None))!;
            _time.Advance(TimeSpan.FromSeconds(16));
            _storage.Hold(Name, TimeSpan.FromSeconds(15));

            // Act
            Task Save() => _operations.SaveAsync(Name, leaseId, Empty, CancellationToken.None);
            Task Renew() => _operations.RenewLeaseAsync(Name, leaseId, CancellationToken.None);

            // Assert
            ClientResultException saving = await Assert.ThrowsAsync<ClientResultException>(Save);
            ClientResultException renewing = await Assert.ThrowsAsync<ClientResultException>(Renew);
            Assert.Contains(Name, saving.Message, StringComparison.Ordinal);
            Assert.Contains(Name, renewing.Message, StringComparison.Ordinal);
            Assert.Equal(Empty, _storage.Blobs[Name].Content);
        }
    }
}
