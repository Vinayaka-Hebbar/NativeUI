using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Marshals UI work to the browser main thread.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed class WebDispatcher : IDispatcherImpl
{
    private readonly int _threadId;
    private readonly SynchronizationContext? _synchronizationContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebDispatcher"/> class
    /// bound to the calling UI thread.
    /// </summary>
    public WebDispatcher()
        : this(Environment.CurrentManagedThreadId, SynchronizationContext.Current)
    {
    }

    internal WebDispatcher(
        int threadId,
        SynchronizationContext? synchronizationContext)
    {
        _threadId = threadId;
        _synchronizationContext = synchronizationContext;
    }

    /// <inheritdoc />
    public bool CheckAccess()
    {
        return Environment.CurrentManagedThreadId == _threadId;
    }

    /// <inheritdoc />
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (CheckAccess())
        {
            action();
            return;
        }

        if (_synchronizationContext is null)
        {
            throw new InvalidOperationException(
                "No UI synchronization context is available.");
        }

        Invocation invocation = new(action);
        _synchronizationContext.Send(ExecuteInvocation, invocation);
        invocation.Exception?.Throw();
    }

    /// <inheritdoc />
    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (CheckAccess())
        {
            try
            {
                action();
                return Task.CompletedTask;
            }
            catch (Exception exception)
            {
                return Task.FromException(exception);
            }
        }

        if (_synchronizationContext is null)
        {
            return Task.FromException(
                new InvalidOperationException(
                    "No UI synchronization context is available."));
        }

        TaskCompletionSource completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            _synchronizationContext.Post(
                ExecuteInvocation,
                new Invocation(action, completion));
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }

        return completion.Task;
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_synchronizationContext is null)
        {
            throw new InvalidOperationException(
                "No UI synchronization context is available.");
        }

        _synchronizationContext.Post(ExecuteAction, action);
    }

    private static void ExecuteAction(object? state)
    {
        ((Action)state!)();
    }

    private static void ExecuteInvocation(object? state)
    {
        Invocation invocation = (Invocation)state!;

        try
        {
            invocation.Action();
            invocation.Completion?.SetResult();
        }
        catch (Exception exception)
        {
            if (invocation.Completion is not null)
            {
                invocation.Completion.SetException(exception);
            }
            else
            {
                invocation.Exception = ExceptionDispatchInfo.Capture(exception);
            }
        }
    }

    private sealed class Invocation(
        Action action,
        TaskCompletionSource? completion = null)
    {
        public Action Action { get; } = action;

        public TaskCompletionSource? Completion { get; } = completion;

        public ExceptionDispatchInfo? Exception { get; set; }
    }
}