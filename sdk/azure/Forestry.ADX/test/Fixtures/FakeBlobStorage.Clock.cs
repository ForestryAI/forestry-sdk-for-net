namespace Forestry.ADX.Tests.Fixtures
{
    public sealed partial class FakeBlobStorage
    {
        /// <summary>
        /// The client's lease waits and renewals run on the fake's clock (ADX spec 003, research R13), its jitter on a seeded
        /// random source (ADX spec 004, research R3)
        /// </summary>
        partial void UseClock(AzureDataExplorerClientOptions options)
        {
            options.TimeProvider = Time;

            // seeded, so the jittered waits are the same on every run (ADX spec 004, research R3)
            options.Random = new Random(219);
        }
    }
}
