namespace NativeUI.Core;

/// <summary>
/// Provides services for managing work on the UI thread.
/// </summary>
public sealed class Dispatcher : IDispatcher
{
    private readonly IDispatcherImpl _impl;

    /// <summary>
    /// Initializes a dispatcher that runs work through <paramref name="impl"/>.
    /// </summary>
    public Dispatcher(IDispatcherImpl impl)
    {
        ArgumentNullException.ThrowIfNull(impl);
        _impl = impl;
    }

    /// <summary>
    /// Gets the dispatcher of the UI thread.
    /// </summary>
    public static Dispatcher UIThread => Application.Current.Dispatcher;

    /// <summary>
    /// Gets the dispatcher that runs work on the calling thread.
    /// </summary>
    internal static Dispatcher Immediate { get; } = new(ImmediateDispatcher.Instance);

    /// <summary>
    /// Returns whether the caller is executing on the UI thread.
    /// </summary>
    public bool CheckAccess()
    {
        return _impl.CheckAccess();
    }

    /// <summary>
    /// Throws when the caller is not executing on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The caller is not on the UI thread.</exception>
    public void VerifyAccess()
    {
        if (!_impl.CheckAccess())
        {
            throw new InvalidOperationException("The calling thread cannot access this object because a different thread owns it.");
        }
    }

    /// <summary>
    /// Executes <paramref name="action"/> on the UI thread.
    /// </summary>
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _impl.Invoke(action);
    }
}
