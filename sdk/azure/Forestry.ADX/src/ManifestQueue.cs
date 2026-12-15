namespace Forestry.ADX
{
    /// <summary>
    /// A line per manifest name for the uploads of one client: the uploads waiting for the same manifest take their turn
    /// first come, first served, and only the one whose turn it is calls Blob Storage (ADX spec 004, research R1)
    /// </summary>
    /// <remarks>
    /// A line exists only while an upload holds or waits for its manifest. A turn is a signal: each waiter is a
    /// <see cref="TaskCompletionSource"/> made with <see cref="TaskCreationOptions.RunContinuationsAsynchronously"/>, so the
    /// upload passing the turn never runs the next one's work. A waiter cancelled, or past its deadline, leaves from where
    /// it stands; one lock guards every line, and a waiter is either removed and cancelled, or given the turn, never both.
    /// </remarks>
    internal sealed class ManifestQueue
    {
        private readonly Dictionary<string, Line> _lines = new(StringComparer.Ordinal);
        private readonly Lock _gate = new();

        /// <summary>
        /// The lines held or waited for
        /// </summary>
        public int Count
        {
            get
            {
                lock (_gate)
                {
                    return _lines.Count;
                }
            }
        }

        /// <summary>
        /// The uploads waiting for <paramref name="name"/>'s turn, not counting the one holding it
        /// </summary>
        public int Waiting(string name)
        {
            lock (_gate)
            {
                return _lines.TryGetValue(name, out Line? line) ? line.Waiters.Count : 0;
            }
        }

        /// <summary>
        /// Takes <paramref name="name"/>'s turn: at once when nobody holds it, otherwise after the uploads before
        /// </summary>
        /// <param name="name">The manifest's name</param>
        /// <param name="deadline">How long to wait at most; <see cref="Timeout.InfiniteTimeSpan"/> for no deadline</param>
        /// <param name="time">The clock the deadline is measured with</param>
        /// <param name="cancellationToken">Leaves the line at once</param>
        /// <exception cref="TimeoutException">The turn did not come within <paramref name="deadline"/></exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled</exception>
        public ValueTask TakeTurnAsync(string name, TimeSpan deadline, TimeProvider time, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource waiter;
            LinkedListNode<TaskCompletionSource> node;

            lock (_gate)
            {
                if (!_lines.TryGetValue(name, out Line? line))
                {
                    _lines.Add(name, new Line());
                    return ValueTask.CompletedTask;
                }

                waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                node = line.Waiters.AddLast(waiter);
            }

            return new ValueTask(WaitAsync(name, node, deadline, time, cancellationToken));
        }

        /// <inheritdoc cref="TakeTurnAsync(string, TimeSpan, TimeProvider, CancellationToken)"/>
        public ValueTask TakeTurnAsync(string name, CancellationToken cancellationToken) =>
            TakeTurnAsync(name, Timeout.InfiniteTimeSpan, TimeProvider.System, cancellationToken);

        /// <summary>
        /// Passes <paramref name="name"/>'s turn to the first upload still waiting, or ends the line when none is
        /// </summary>
        public void PassTurn(string name)
        {
            lock (_gate)
            {
                if (!_lines.TryGetValue(name, out Line? line))
                {
                    return;
                }

                while (line.Waiters.First is { } next)
                {
                    line.Waiters.RemoveFirst();

                    if (next.Value.TrySetResult())
                    {
                        return;
                    }
                }

                _lines.Remove(name);
            }
        }

        private async Task WaitAsync(
            string name, LinkedListNode<TaskCompletionSource> node, TimeSpan deadline, TimeProvider time, CancellationToken cancellationToken)
        {
            using CancellationTokenSource? timeout = deadline == Timeout.InfiniteTimeSpan ? null : new CancellationTokenSource(deadline, time);
            using CancellationTokenSource? linked = timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            CancellationToken leave = linked?.Token ?? cancellationToken;

            using (leave.Register(() => Leave(node, leave)))
            {
                try
                {
                    await node.Value.Task.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (timeout?.IsCancellationRequested == true && !cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException(
                        $"Manifest '{name}' was held by another upload of this client for longer than {nameof(UploadOptions.MaxManifestWait)} ({deadline}) while this upload held another manifest. Nothing of the document was committed.");
                }
            }
        }

        /// <summary>
        /// Takes a waiter out of its line, unless it was given the turn already
        /// </summary>
        private void Leave(LinkedListNode<TaskCompletionSource> node, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                if (node.List is { } waiters)
                {
                    waiters.Remove(node);
                    node.Value.TrySetCanceled(cancellationToken);
                }
            }
        }

        private sealed class Line
        {
            public LinkedList<TaskCompletionSource> Waiters { get; } = new();
        }
    }
}
