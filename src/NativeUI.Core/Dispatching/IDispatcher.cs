namespace NativeUI.Core;

/// <summary>
/// Provides an abstraction for checking UI-thread access and dispatching work onto the UI thread.
/// </summary>
public interface IDispatcher
{
    /// <summary>
    /// Returns whether the caller is executing on the UI thread.
    /// </summary>
    bool CheckAccess();

    /// <summary>
    /// Throws when the caller is not executing on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The caller is not on the UI thread.</exception>
    void VerifyAccess();

    /// <summary>
    /// Executes <paramref name="action"/> on the UI thread.
    /// </summary>
    /// <param name="action">The work item to execute.</param>
    void Invoke(Action action);

    /// <summary>
    /// Executes <paramref name="action"/> asynchronously on the UI thread.
    /// </summary>
    /// <param name="action">The work item to execute.</param>
    Task InvokeAsync(Action action);

    /// <summary>
    /// Queues <paramref name="action"/> on the UI thread without waiting for completion.
    /// </summary>
    /// <param name="action">The work item to execute.</param>
    void Post(Action action);
}
