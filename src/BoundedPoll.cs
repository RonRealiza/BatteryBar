using System;
using System.Threading;
using System.Threading.Tasks;

namespace BatteryBar;

// WinRT cancellation is cooperative. Stop waiting at the deadline even if Windows
// ignores cancellation, and never pile up new workers behind a stuck request.
internal sealed class BoundedPoll<T>(TimeSpan limit)
{
    private Task<T>? _pending;

    internal T Run(Func<CancellationToken, Task<T>> read)
    {
        Task<T> task;
        lock (this)
        {
            if (_pending is { IsCompleted: false }) throw new TimeoutException();
            task = _pending = Task.Run(async () =>
            {
                using var stop = new CancellationTokenSource(limit);
                var value = await read(stop.Token).ConfigureAwait(false);
                stop.Token.ThrowIfCancellationRequested();
                return value;
            });
            _ = task.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }
        return task.WaitAsync(limit).GetAwaiter().GetResult();
    }
}
