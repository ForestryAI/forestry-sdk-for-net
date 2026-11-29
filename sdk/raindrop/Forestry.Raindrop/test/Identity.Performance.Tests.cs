using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: cheap identities (C4, FR-018, FR-022, SC-005, quickstart 11; tasks.md T018)
    /// </summary>
    /// <remarks>
    /// Each test carries the trait <c>Category=Performance</c> (a trait on this partial would apply to the whole
    /// class). Allocations are asserted exactly, everywhere. Times are asserted against research R15's baseline,
    /// times 1.1, only in a Release build on the developer's machine (the baseline was measured in Release:
    /// <c>dotnet test -c Release -s Performance.runsettings</c>); in Debug, and in CI (<c>CI</c> set, whose shared
    /// runners are too noisy for timings, eng spec 001 FR-007), they are printed, not asserted.
    /// </remarks>
    /// <param name="output">Where the performance tests print their times</param>
    public sealed partial class IdentityTests(ITestOutputHelper output)
    {
        private const int PerformanceCount = 1_000_000;

        /// <summary>
        /// R15's baseline in nanoseconds: create, write, read, equals, hash (2026-11-29)
        /// </summary>
        private static readonly (double Create, double Write, double Read, double Equal, double Hash) Baseline = (999, 277, 164, 8.6, 25.5);

        private const double Tolerance = 1.1;

        private static bool InCI => Environment.GetEnvironmentVariable("CI") is { Length: > 0 };

#if DEBUG
        private const bool IsRelease = false;
#else
        private const bool IsRelease = true;
#endif

        /// <summary>
        /// Whether times are asserted: a Release build, not in CI
        /// </summary>
        private static bool TimingsAsserted => IsRelease && !InCI;

        // T018 - C4 / FR-018 / SC-005: allocations
        [Fact]
        [Trait("Category", "Performance")]
        public void Performance_ForAMillionIdentities_ItShould_AllocateOnlyTheirText()
        {
            // Arrange
            (IdentityFactory factory, IdentityOptions options) = PerformanceFactory();
            Identity[] identities = new Identity[PerformanceCount];
            string[] texts = new string[PerformanceCount];

            // Act
            (_, long create) = Measure(i => identities[i] = factory.NewIdentity());
            (_, long write) = Measure(i => texts[i] = identities[i].ToString());
            (_, long read) = Measure(i => identities[i] = Identity.Parse(texts[i], options));
            (_, long equals) = Measure(i => _ = identities[i].Equals(identities[PerformanceCount - 1 - i]));
            (_, long hash) = Measure(i => _ = identities[i].GetHashCode());
            (_, long compare) = Measure(i => _ = identities[i].CompareTo(identities[PerformanceCount - 1 - i]));

            // Assert
            Assert.Equal(0, create);
            Assert.InRange(write, 1, 64);   // one string of 16 characters: 22 + 2 × 16 bytes, rounded up
            Assert.Equal(0, read);
            Assert.Equal(0, equals);
            Assert.Equal(0, hash);
            Assert.Equal(0, compare);
        }

        // T018 - SC-005: no slower than today (R15)
        [Fact]
        [Trait("Category", "Performance")]
        public void Performance_ForAMillionIdentities_ItShould_BeNoSlowerThanTheBaseline()
        {
            // Arrange
            (IdentityFactory factory, IdentityOptions options) = PerformanceFactory();
            Identity[] identities = new Identity[PerformanceCount];
            string[] texts = new string[PerformanceCount];

            // Act
            double create = Fastest(i => identities[i] = factory.NewIdentity(), rerun: false);
            double write = Fastest(i => texts[i] = identities[i].ToString());
            double read = Fastest(i => identities[i] = Identity.Parse(texts[i], options));
            double equals = Fastest(i => _ = identities[i].Equals(identities[PerformanceCount - 1 - i]));
            double hash = Fastest(i => _ = identities[i].GetHashCode());

            // Assert
            output.WriteLine($"NewIdentity {create:F1} ns, ToString {write:F1} ns, Parse {read:F1} ns, Equals {equals:F1} ns, GetHashCode {hash:F1} ns");

            if (!TimingsAsserted)
            {
                return;   // printed for the record: Debug is slower than the Release baseline, and shared runners are noisy
            }

            Assert.InRange(create, 0, Baseline.Create * Tolerance);
            Assert.InRange(write, 0, Baseline.Write * Tolerance);
            Assert.InRange(read, 0, Baseline.Read * Tolerance);
            Assert.InRange(equals, 0, Baseline.Equal * Tolerance);
            Assert.InRange(hash, 0, Baseline.Hash * Tolerance);
        }

        /// <summary>
        /// T002's options as identity options: <c>FOR</c>, <c>-</c>, 16 characters (12 for the suffix), 17 years,
        /// 2^20 per second, 64 nodes, node 5; warmed up
        /// </summary>
        private static (IdentityFactory Factory, IdentityOptions Options) PerformanceFactory()
        {
            IdentityOptions options = new()
            {
                Prefix = "FOR",
                Separator = '-',
                Length = 16,
                Lifetime = IdentityFixtures.SeventeenYears,
                CreationRate = 1 << 20,
                Nodes = 64
            };
            IdentityFactory factory = new(options, 5);

            for (int i = 0; i < 10_000; i++)
            {
                _ = Identity.Parse(factory.NewIdentity().ToString(), options).GetHashCode();
            }

            return (factory, options);
        }

        /// <summary>
        /// The fastest of three runs, in nanoseconds per call: an operation of a few nanoseconds is otherwise
        /// within the machine's noise; creating runs once, since a second million would need new identities
        /// </summary>
        private static double Fastest(Action<int> action, bool rerun = true) =>
            Enumerable.Range(0, rerun ? 3 : 1).Min(_ => Measure(action).Nanoseconds);

        private static (double Nanoseconds, long Bytes) Measure(Action<int> action)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch watch = Stopwatch.StartNew();

            for (int i = 0; i < PerformanceCount; i++)
            {
                action(i);
            }

            watch.Stop();
            return (watch.Elapsed.TotalNanoseconds / PerformanceCount, (GC.GetAllocatedBytesForCurrentThread() - before) / PerformanceCount);
        }
    }
}
