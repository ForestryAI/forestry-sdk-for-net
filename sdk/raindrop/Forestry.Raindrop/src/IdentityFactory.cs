using System.Security.Cryptography;

namespace Forestry.Raindrop
{
    /// <summary>
    /// Generates identities for one kind of identity (its <see cref="IdentityOptions"/>) on one node
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each identity's suffix packs, most significant first: the time since the options' epoch, the node id,
    /// a counter within the time unit, and random filler; so identities from one factory sort by creation,
    /// as values and as text. Unique without asking anything outside the process, as long as no two running
    /// factories with the same options share a node id.
    /// </para>
    /// <para>
    /// When the creation rate is reached within one time unit, the factory waits for the next unit and writes
    /// the <see cref="Identity.CreationRateOverflowEventName"/> event. When the clock goes backwards it keeps
    /// counting in the last unit it used, so nothing repeats or sorts earlier. Past the lifetime's end it
    /// refuses rather than repeat earlier identities. Safe to use from several threads at once.
    /// </para>
    /// </remarks>
    public sealed class IdentityFactory
    {
        private readonly IdentityLayout _layout;

        private readonly TimeProvider _clock;

        private readonly object _gate = new();

        private readonly UInt128 _node;

        private long _lastUnit = -1;

        private long _counter;

        /// <summary>
        /// A factory for <paramref name="options"/> on node <paramref name="nodeId"/>, locking the options
        /// </summary>
        /// <param name="options">The kind of identity; checked and locked here</param>
        /// <param name="nodeId">This node's id: 0 to the options' nodes minus 1</param>
        /// <param name="timeProvider">The clock; <see cref="TimeProvider.System"/> unless given (tests give their own)</param>
        /// <exception cref="InvalidOperationException">The options cannot hold what they ask for, the clock is before
        /// the epoch, or the lifetime has already ended</exception>
        /// <exception cref="ArgumentOutOfRangeException">The node id is outside the options' nodes</exception>
        public IdentityFactory(IdentityOptions options, int nodeId = 0, TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            _layout = options.Layout;
            _clock = timeProvider ?? TimeProvider.System;

            if (nodeId < 0 || nodeId >= _layout.Nodes)
            {
                throw new ArgumentOutOfRangeException(nameof(nodeId), nodeId, Messages.Format(Messages.NodeId, nodeId, _layout.Nodes - 1));
            }

            Options = options;
            NodeId = nodeId;
            _node = (UInt128)(uint)nodeId << (_layout.CounterBits + _layout.FillerBits);
            _ = Now();
        }

        /// <summary>
        /// The locked options this factory generates identities for
        /// </summary>
        public IdentityOptions Options { get; }

        /// <summary>
        /// This node's id
        /// </summary>
        public int NodeId { get; }

        /// <summary>
        /// A new identity, unique for these options and node, sorting after every earlier one
        /// </summary>
        /// <exception cref="InvalidOperationException">The clock is before the epoch, or past the lifetime's end</exception>
        public Identity NewIdentity()
        {
            bool waited = false;
            SpinWait spin = default;

            while (true)
            {
                long now = Now();
                long unit;
                long counter;

                lock (_gate)
                {
                    unit = Math.Max(now, _lastUnit);

                    if (unit != _lastUnit)
                    {
                        _lastUnit = unit;
                        _counter = 0;
                        counter = 0;
                    }
                    else if (_counter + 1 < _layout.RatePerUnit)
                    {
                        counter = ++_counter;
                    }
                    else
                    {
                        counter = -1;
                    }
                }

                if (counter >= 0)
                {
                    return Pack(unit, counter);
                }

                if (!waited)
                {
                    waited = true;
                    Identity.CreationRateOverflowEventSource.Log.Overflow(NodeId);
                }

                spin.SpinOnce();
            }
        }

        /// <summary>
        /// Time units since the epoch, refusing a clock before the epoch or past the lifetime's end
        /// </summary>
        private long Now()
        {
            DateTimeOffset now = _clock.GetUtcNow();
            long ticks = now.UtcTicks - _layout.Epoch.UtcTicks;

            if (ticks < 0)
            {
                throw new InvalidOperationException(Messages.Format(Messages.BeforeEpoch, Messages.Time(now), Messages.Time(_layout.Epoch)));
            }

            long unit = ticks / _layout.TicksPerUnit;

            if (unit > _layout.LifetimeUnits || ticks > _layout.Lifetime.Ticks)
            {
                throw new InvalidOperationException(Messages.Format(Messages.LifetimeEnded, Messages.Duration(_layout.Lifetime),
                    Messages.Time(_layout.Epoch), Messages.Time(_layout.Epoch + _layout.Lifetime), Messages.Time(now)));
            }

            return unit;
        }

        private Identity Pack(long unit, long counter)
        {
            IdentityLayout layout = _layout;
            UInt128 value = ((UInt128)(ulong)unit << (layout.NodeBits + layout.CounterBits + layout.FillerBits))
                | _node
                | ((UInt128)(ulong)counter << layout.FillerBits);

            if (layout.FillerBits > 0)
            {
                Span<byte> random = stackalloc byte[16];
                RandomNumberGenerator.Fill(random);
                UInt128 filler = BitConverter.ToUInt128(random);
                value |= layout.FillerBits >= 128 ? filler : filler & ((UInt128.One << layout.FillerBits) - 1);
            }

            return new Identity(layout, value);
        }
    }
}
