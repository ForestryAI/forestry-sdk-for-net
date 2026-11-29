using System.Collections.Concurrent;
using Xunit;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Raindrop spec 001: factories, nodes, the creation rate, the clock, the lifetime's end, uniqueness and
    /// order (US1, FR-006 to FR-010, C0, C1, S0; tasks.md T011-T014)
    /// </summary>
    public sealed partial class IdentityTests
    {
        // T012 - US1-1 / FR-006 / FR-017 / quickstart 1
        [Fact]
        public void Factory_ForTheSampleOptionsOnNode5_ItShould_WriteFORAnd8CrockfordCharacters()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            IdentityFactory factory = new(options, 5, IdentityFixtures.Clock());

            // Act
            Identity identity = factory.NewIdentity();
            string text = identity.ToString();

            // Assert
            Assert.Equal(12, text.Length);
            Assert.StartsWith("FOR-", text);
            Assert.All(text[4..], character => Assert.Contains(character, IdentityFixtures.Crockford));
            Assert.Equal(5, identity.GetNode(options));
            Assert.Equal(identity, Identity.Parse(text, options));
        }

        // T012 - US1-6 / FR-006: a node id outside the options' nodes
        [Theory]
        [InlineData(-1)]
        [InlineData(64)]
        public void Factory_ForANodeIdOutsideTheNodes_ItShould_BeRefused(int nodeId)
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();

            // Act
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => new IdentityFactory(options, nodeId, IdentityFixtures.Clock()));

            // Assert
            Assert.Contains(nodeId.ToString(), exception.Message);
            Assert.Contains("63", exception.Message);
        }

        // T013 - US1-4 / FR-009 / S0 / quickstart 4: a full counter waits for the next second
        [Fact]
        public async Task Factory_WhenTheCreationRateIsReached_ItShould_WaitForTheNextSecond()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.CreationRate = 4;
            ManualTimeProvider clock = IdentityFixtures.Clock();
            IdentityFactory factory = new(options, 0, clock);
            using CreationRateOverflowListener listener = new();
            Identity[] first = [.. Enumerable.Range(0, 4).Select(_ => factory.NewIdentity())];

            // Act
            Task<Identity> fifth = Task.Run(factory.NewIdentity);
            bool waited = await Task.WhenAny(fifth, Task.Delay(TimeSpan.FromMilliseconds(200))) != fifth;
            clock.Advance(TimeSpan.FromSeconds(1));
            Identity next = await fifth.WaitAsync(TimeSpan.FromSeconds(5));

            // Assert
            Assert.True(waited, "the 5th identity in one second waits for the clock");
            Assert.True(listener.Count > 0, "the creation-rate overflow event is written");
            Assert.DoesNotContain(next, first);
            Assert.True(next > first[^1]);
        }

        // T013 - US1-5 / FR-009 / S0: the clock going backwards never repeats or sorts earlier
        [Fact]
        public void Factory_WhenTheClockGoesBackwards_ItShould_NeitherRepeatNorSortEarlier()
        {
            // Arrange
            ManualTimeProvider clock = IdentityFixtures.Clock();
            IdentityFactory factory = new(IdentityFixtures.Sample(), 0, clock);
            Identity[] before = [.. Enumerable.Range(0, 10).Select(_ => factory.NewIdentity())];

            // Act
            clock.Advance(TimeSpan.FromSeconds(-10));
            Identity[] after = [.. Enumerable.Range(0, 10).Select(_ => factory.NewIdentity())];

            // Assert
            Assert.Empty(before.Intersect(after));
            Assert.All(after, identity => Assert.True(identity > before[^1]));
        }

        // T011 - US1-7 / FR-008: past the lifetime's end the factory refuses, never wrapping
        [Fact]
        public void Factory_PastTheLifetimesEnd_ItShould_RefuseToGenerate()
        {
            // Arrange
            IdentityOptions options = IdentityFixtures.Sample();
            options.Lifetime = TimeSpan.FromDays(2);
            ManualTimeProvider clock = IdentityFixtures.Clock();
            IdentityFactory factory = new(options, 0, clock);
            _ = factory.NewIdentity();

            // Act
            clock.SetUtcNow(IdentityFixtures.Epoch.AddDays(2).AddSeconds(1));
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => factory.NewIdentity());

            // Assert
            Assert.Contains("2026-01-03", exception.Message);
            Assert.Contains("set a later epoch", exception.Message);
        }

        // T014 - C0 / C1 / FR-010 / SC-001 (Crockford) / quickstart 9
        [Fact]
        public void Factory_ForAMillionIdentitiesOn4NodesAnd8Threads_ItShould_BeUniqueAndOrderedPerNode() =>
            AssertUniqueAndOrdered(IdentityAlphabet.Crockford, 12);

        // T035 - SC-001 for digits: 24 digits (79 bits) hold 17 years, 1,000 per second and 4 nodes
        [Fact]
        public void Factory_ForAMillionDigitIdentitiesOn4NodesAnd8Threads_ItShould_BeUniqueAndOrderedPerNode() =>
            AssertUniqueAndOrdered(IdentityAlphabet.Digits, 24);

        // T041 - SC-001 for the full alphabet and letters only
        [Theory]
        [InlineData(IdentityAlphabet.Full)]
        [InlineData(IdentityAlphabet.Letters)]
        public void Factory_ForAMillionFullOrLetterIdentitiesOn4NodesAnd8Threads_ItShould_BeUniqueAndOrderedPerNode(IdentityAlphabet alphabet) =>
            AssertUniqueAndOrdered(alphabet, 12);

        /// <summary>
        /// SC-001 for one alphabet: 4 factories (nodes 0-3), 2 threads each, 1,000,000 identities in all, one
        /// clock moving 1 ms per read; no duplicate, and each thread's identities sorted by value and by text
        /// </summary>
        private static void AssertUniqueAndOrdered(IdentityAlphabet alphabet, int length)
        {
            // Arrange
            IdentityOptions options = new()
            {
                Alphabet = alphabet,
                Length = length,
                Lifetime = IdentityFixtures.SeventeenYears,
                CreationRate = 1000,
                Nodes = 4
            };
            ManualTimeProvider clock = new(IdentityFixtures.Now) { AutoAdvance = TimeSpan.FromMilliseconds(1) };
            IdentityFactory[] factories = [.. Enumerable.Range(0, 4).Select(node => new IdentityFactory(options, node, clock))];
            ConcurrentBag<Identity[]> runs = [];
            const int PerThread = 125_000;

            // Act
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, thread =>
            {
                IdentityFactory factory = factories[thread % 4];
                Identity[] run = new Identity[PerThread];

                for (int i = 0; i < PerThread; i++)
                {
                    run[i] = factory.NewIdentity();
                }

                runs.Add(run);
            });

            // Assert
            Identity[] all = [.. runs.SelectMany(run => run)];
            Assert.Equal(1_000_000, all.Length);
            Assert.Equal(all.Length, new HashSet<Identity>(all).Count);

            foreach (Identity[] run in runs)
            {
                for (int i = 1; i < run.Length; i++)
                {
                    Assert.True(run[i - 1] < run[i], $"value order at {i}");
                    Assert.True(string.CompareOrdinal(run[i - 1].ToString(), run[i].ToString()) < 0, $"text order at {i}");
                }
            }
        }
    }
}
