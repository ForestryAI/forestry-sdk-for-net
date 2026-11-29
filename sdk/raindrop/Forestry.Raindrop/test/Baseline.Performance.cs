using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001, tasks.md T002 (research R15): today's Crockford identities measured before any source
    /// change, so the reworked identities can be held to "no slower" (SC-005). Temporary: deleted at the US1
    /// review gate (T020), once the numbers are in research.md R15.
    /// </summary>
    /// <remarks>
    /// A creation rate of 2^20 per second so a million identities do not wait out real seconds; 12 suffix
    /// characters (60 bits) hold 17 years (29 bits), the rate (20) and 64 nodes (6).
    /// </remarks>
    [Trait("Category", "Performance")]
    public sealed class BaselinePerformance(ITestOutputHelper output)
    {
        private const int WarmUp = 10_000;

        private const int Count = 1_000_000;

        [Fact]
        public void Baseline_ForTodaysCrockfordIdentities_ItShould_RecordTimeAndAllocations()
        {
            // Arrange
            Profile profile = Profile.Create("FOR", 12, 536112466, 1 << 20, 64);
            Identity[] identities = new Identity[Count];
            string[] texts = new string[Count];

            for (int i = 0; i < WarmUp; i++)
            {
                _ = new Identity(Identity.NewIdentity(profile, 5).ToString("d")).GetHashCode();
            }

            // Act
            (double create, long createBytes) = Measure(i => identities[i] = Identity.NewIdentity(profile, 5));
            (double write, long writeBytes) = Measure(i => texts[i] = identities[i].ToString("d"));
            (double read, long readBytes) = Measure(i => identities[i] = new Identity(texts[i]));
            (double equals, long equalsBytes) = Measure(i => _ = identities[i].Equals(identities[Count - 1 - i]));
            (double hash, long hashBytes) = Measure(i => _ = identities[i].GetHashCode());

            // Assert
            output.WriteLine($"NewIdentity: {create:F1} ns, {createBytes} bytes per identity");
            output.WriteLine($"ToString(\"d\"): {write:F1} ns, {writeBytes} bytes");
            output.WriteLine($"new Identity(string): {read:F1} ns, {readBytes} bytes");
            output.WriteLine($"Equals: {equals:F1} ns, {equalsBytes} bytes");
            output.WriteLine($"GetHashCode: {hash:F1} ns, {hashBytes} bytes");
            Assert.Equal(Count, identities.Distinct().Count());
        }

        private static (double Nanoseconds, long Bytes) Measure(Action<int> action)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch watch = Stopwatch.StartNew();

            for (int i = 0; i < Count; i++)
            {
                action(i);
            }

            watch.Stop();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            return (watch.Elapsed.TotalNanoseconds / Count, bytes / Count);
        }
    }
}
