namespace RunnersDesk.Server.Backup;

/// <summary>Lets requests use the database side by side and keeps them out while its file is exchanged.</summary>
/// <remarks>
/// A lock around single queries would not be enough: a request that checked the old database and answers after the
/// exchange would tell a phone that times are stored which the new database does not have.
/// </remarks>
internal sealed class DatabaseGate
{
    private readonly Lock _lock = new();
    private int _inside;

    // Set while the gate is closed or closing; completes when it opens again.
    private TaskCompletionSource? _opened;

    // Completes when the last one who was inside at the time of closing has left.
    private TaskCompletionSource? _empty;

    /// <summary>Waits until the database may be used. Dispose the result when done with it.</summary>
    /// <param name="cancellationToken">Ends the waiting.</param>
    public async ValueTask<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task opened;
            lock (_lock)
            {
                if (_opened is null)
                {
                    _inside++;
                    return new Lease(Leave);
                }

                opened = _opened.Task;
            }

            await opened.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Keeps newcomers waiting and returns once everybody has left. Dispose the result to open the gate.</summary>
    /// <param name="timeout">How long to wait for the ones inside.</param>
    /// <returns>Null if somebody was still inside after that time; the gate is open again then.</returns>
    public async Task<IDisposable?> CloseAsync(TimeSpan timeout)
    {
        Task empty;
        lock (_lock)
        {
            if (_opened is not null)
            {
                return null;
            }

            // Asynchronous continuations, because both are completed inside the lock.
            _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _empty = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (_inside == 0)
            {
                _empty.SetResult();
            }

            empty = _empty.Task;
        }

        try
        {
            await empty.WaitAsync(timeout).ConfigureAwait(false);
            return new Lease(Open);
        }
        catch (TimeoutException)
        {
            Open();
            return null;
        }
    }

    private void Leave()
    {
        lock (_lock)
        {
            if (--_inside == 0)
            {
                _empty?.TrySetResult();
            }
        }
    }

    private void Open()
    {
        lock (_lock)
        {
            _opened?.SetResult();
            _opened = null;
            _empty = null;
        }
    }

    /// <summary>Runs an action once when disposed, however often that happens.</summary>
    private sealed class Lease(Action end) : IDisposable
    {
        private Action? _end = end;

        public void Dispose() => Interlocked.Exchange(ref _end, null)?.Invoke();
    }
}
