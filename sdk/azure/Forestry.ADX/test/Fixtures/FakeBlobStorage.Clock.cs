namespace Forestry.ADX.Tests.Fixtures
{
    public sealed partial class FakeBlobStorage
    {
        /// <summary>
        /// The client's lease waits and renewals run on the fake's clock (ADX spec 003, research R13)
        /// </summary>
        partial void UseClock(AzureDataExplorerClientOptions options) => options.TimeProvider = Time;
    }
}
