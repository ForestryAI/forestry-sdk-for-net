namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A random source giving a fixed sequence, repeated, so jittered waits are known in advance (ADX spec 004, research
    /// R3)
    /// </summary>
    /// <param name="values">Values in [0, 1), as <see cref="Random.NextDouble"/> gives</param>
    public sealed class SequenceRandom(params double[] values) : Random
    {
        private int _next;

        public override double NextDouble() => values[_next++ % values.Length];

        protected override double Sample() => NextDouble();
    }
}
