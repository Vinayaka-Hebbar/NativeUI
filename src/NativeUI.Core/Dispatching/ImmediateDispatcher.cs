namespace NativeUI.Core;

/// <summary>
/// A synchronous <see cref="IDispatcherImpl"/> implementation that executes actions immediately on the calling thread.
/// </summary>
public sealed class ImmediateDispatcher : IDispatcherImpl
{
    /// <summary>
    /// Gets the shared singleton instance of <see cref="ImmediateDispatcher"/>.
    /// </summary>
    public static ImmediateDispatcher Instance { get; } = new();

    /// <inheritdoc />
    public bool CheckAccess()
    {
        return true;
    }

    /// <inheritdoc />
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
    }

    /// <inheritdoc />
    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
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

    /// <inheritdoc />
    public void Post(Action action)
    {
        Invoke(action);
    }
}
