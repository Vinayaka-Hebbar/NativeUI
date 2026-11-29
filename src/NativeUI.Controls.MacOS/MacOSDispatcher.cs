using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using NativeUI.Core;

namespace NativeUI.Controls.MacOS;

/// <summary>Marshals UI work to the AppKit main queue.</summary>
public sealed unsafe partial class MacOSDispatcher : IDispatcherImpl
{
    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
    private static readonly nint MainQueue = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/system/libdispatch.dylib"), "_dispatch_main_q");

    /// <summary>Gets the shared AppKit main-queue dispatcher.</summary>
    public static MacOSDispatcher Shared { get; } = new();

    /// <inheritdoc />
    public bool CheckAccess() => pthread_main_np() != 0;

    /// <inheritdoc />
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (CheckAccess())
        {
            action();
            return;
        }
        Work work = new(action);
        GCHandle handle = GCHandle.Alloc(work);
        try
        {
            dispatch_sync_f(MainQueue, GCHandle.ToIntPtr(handle), &Execute);
            work.Failure?.Throw();
        }
        finally { handle.Free(); }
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

        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        GCHandle handle = GCHandle.Alloc((action, completion));
        try
        {
            dispatch_async_f(MainQueue, GCHandle.ToIntPtr(handle), &ExecuteAsync);
        }
        catch
        {
            handle.Free();
            throw;
        }

        return completion.Task;
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        GCHandle handle = GCHandle.Alloc(action);
        try
        {
            dispatch_async_f(MainQueue, GCHandle.ToIntPtr(handle), &ExecutePosted);
        }
        catch
        {
            handle.Free();
            throw;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Execute(nint context)
    {
        if (GCHandle.FromIntPtr(context).Target is not Work work) return;
        try { work.Action(); }
        catch (Exception exception) { work.Failure = ExceptionDispatchInfo.Capture(exception); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ExecuteAsync(nint context)
    {
        GCHandle handle = GCHandle.FromIntPtr(context);
        try
        {
            if (handle.Target is (Action action, TaskCompletionSource completion))
            {
                try
                {
                    action();
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            }
        }
        finally
        {
            handle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ExecutePosted(nint context)
    {
        GCHandle handle = GCHandle.FromIntPtr(context);
        try
        {
            if (handle.Target is Action action)
            {
                action();
            }
        }
        finally
        {
            handle.Free();
        }
    }

    private sealed class Work(Action action)
    {
        public Action Action { get; } = action;
        public ExceptionDispatchInfo? Failure { get; set; }
    }

    [LibraryImport(SystemLibrary)]
    private static partial int pthread_main_np();

    [LibraryImport(SystemLibrary)]
    private static partial void dispatch_sync_f(nint queue, nint context, delegate* unmanaged[Cdecl]<nint, void> callback);

    [LibraryImport(SystemLibrary)]
    private static partial void dispatch_async_f(nint queue, nint context, delegate* unmanaged[Cdecl]<nint, void> callback);
}
