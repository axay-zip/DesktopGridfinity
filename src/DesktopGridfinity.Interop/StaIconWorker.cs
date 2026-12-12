using System.Collections.Concurrent;

namespace DesktopGridfinity.Interop;

/// <summary>
/// One background STA thread that runs queued work in order. Shell icon extraction (SHGetImageList / IImageList)
/// is COM and expects an STA, so it runs here instead of on the UI thread.
/// </summary>
internal sealed class StaIconWorker : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();

    public StaIconWorker()
    {
        var thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "DesktopGridfinity.IconWorker"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public Task<T> Run<T>(Func<T> work, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (ct.IsCancellationRequested)
        {
            tcs.SetCanceled(ct);
            return tcs.Task;
        }

        try
        {
            _queue.Add(() =>
            {
                if (ct.IsCancellationRequested)
                {
                    tcs.TrySetCanceled(ct);
                    return;
                }

                try
                {
                    tcs.TrySetResult(work());
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            });
        }
        catch (InvalidOperationException)
        {
            tcs.TrySetException(new ObjectDisposedException(nameof(StaIconWorker)));
        }

        return tcs.Task;
    }

    public void Dispose() => _queue.CompleteAdding();

    private void Loop()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
            work();
    }
}
