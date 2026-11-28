using System.Threading.Channels;
using NativeUI.Core;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Serializes all events, tree mutations, and batch flushes for a single server session.
/// </summary>
internal sealed class ServerSessionDispatcher : IDispatcher, IAsyncDisposable
{
    private readonly Channel<Action> _queue = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });
    private readonly Task _pumpTask;
    private int _activeThreadId = -1;
    private bool _disposed;

    public ServerSessionDispatcher()
    {
        _pumpTask = Task.Run(RunLoopAsync);
    }

    /// <inheritdoc />
    public bool CheckAccess()
    {
        return Volatile.Read(ref _activeThreadId) == Environment.CurrentManagedThreadId;
    }

    /// <inheritdoc />
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_disposed)
        {
            return;
        }

        if (CheckAccess())
        {
            action();
            return;
        }

        _queue.Writer.TryWrite(action);
    }

    public Task<T> InvokeAsync<T>(Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);
        if (_disposed)
        {
            return Task.FromCanceled<T>(new CancellationToken(canceled: true));
        }

        if (CheckAccess())
        {
            return Task.FromResult(func());
        }

        TaskCompletionSource<T> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_queue.Writer.TryWrite(() =>
        {
            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        }))
        {
            tcs.TrySetCanceled();
        }

        return tcs.Task;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.Writer.TryComplete();
        try
        {
            await _pumpTask.ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private async Task RunLoopAsync()
    {
        await foreach (Action work in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            Volatile.Write(ref _activeThreadId, Environment.CurrentManagedThreadId);
            try
            {
                work();
            }
            finally
            {
                Volatile.Write(ref _activeThreadId, -1);
            }
        }
    }
}
