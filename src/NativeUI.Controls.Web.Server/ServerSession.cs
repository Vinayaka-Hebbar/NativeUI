using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Manages an active or retained server-rendered WebSocket session, its dispatcher, and its unacknowledged batches.
/// </summary>
internal sealed class ServerSession : IAsyncDisposable
{
    private static readonly byte[] RenderBatchSuffix = "]"u8.ToArray();

    private readonly UIElement _root;
    private readonly ServerSessionDispatcher _dispatcher;
    private readonly ServerPresentationSource _source;
    private readonly RenderBatchQueue _batches;
    private readonly ServerSessionOptions _options;
    private readonly SemaphoreSlim _sendSignal = new(0);
    private bool _disposed;

    public ServerSession(string id, UIElement root, ServerSessionOptions options)
    {
        Id = id;
        _root = root;
        _options = options;
        _dispatcher = new ServerSessionDispatcher();
        _source = new ServerPresentationSource(root, _dispatcher);
        _batches = new RenderBatchQueue(options.MaxBufferedUnacknowledgedRenderBatches);

        _source.BatchReady += OnBatchReady;
        _source.BatchAcknowledged += OnBatchAcknowledged;
    }

    public string Id { get; }

    public DateTimeOffset DisconnectedAt { get; set; }

    public async Task RunConnectionAsync(WebSocket socket, long lastBatchId, CancellationToken shutdownToken)
    {
        if (lastBatchId > 0)
        {
            _batches.Acknowledge(lastBatchId);
        }

        ArrayBufferWriter<byte> sendBuffer = new(4096);
        foreach ((long batchId, byte[] payload) in _batches.Unacknowledged)
        {
            if (batchId > lastBatchId)
            {
                await SendRenderBatchAsync(socket, sendBuffer, batchId, payload, shutdownToken).ConfigureAwait(false);
            }
        }

        // Trigger initial flush if the source already has pending mutations.
        _sendSignal.Release();

        using CancellationTokenSource connectionCts = CancellationTokenSource.CreateLinkedTokenSource(shutdownToken);
        Task sendTask = RunSendLoopAsync(socket, sendBuffer, connectionCts.Token);
        Task receiveTask = RunReceiveLoopAsync(socket, connectionCts.Token);

        await Task.WhenAny(sendTask, receiveTask).ConfigureAwait(false);
        await connectionCts.CancelAsync().ConfigureAwait(false);

        try
        {
            await Task.WhenAll(sendTask, receiveTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _source.BatchReady -= OnBatchReady;
        _source.BatchAcknowledged -= OnBatchAcknowledged;
        _source.Dispose();
        _root.Dispose();
        await _dispatcher.DisposeAsync().ConfigureAwait(false);
        _sendSignal.Dispose();
    }

    private void OnBatchReady(object? sender, EventArgs e)
    {
        if (!_disposed)
        {
            _sendSignal.Release();
        }
    }

    private void OnBatchAcknowledged(long batchId)
    {
        bool wasFull = _batches.IsFull;
        _batches.Acknowledge(batchId);
        if (wasFull && !_batches.IsFull && !_disposed)
        {
            _sendSignal.Release();
        }
    }

    private async Task RunSendLoopAsync(
        WebSocket socket,
        ArrayBufferWriter<byte> sendBuffer,
        CancellationToken token)
    {
        while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            await _sendSignal.WaitAsync(token).ConfigureAwait(false);
            if (_batches.IsFull)
            {
                continue;
            }

            byte[] payload = await _dispatcher.InvokeAsync(() => _source.TakePendingBatch().ToArray()).ConfigureAwait(false);
            if (payload.Length > 0)
            {
                (long batchId, byte[] data) = _batches.Enqueue(payload);
                await SendRenderBatchAsync(socket, sendBuffer, batchId, data, token).ConfigureAwait(false);
            }
        }
    }

    private async Task RunReceiveLoopAsync(WebSocket socket, CancellationToken token)
    {
        ArrayBufferWriter<byte> receiveBuffer = new(4096);
        while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            if (!await ReceiveCompleteMessageAsync(socket, receiveBuffer, token).ConfigureAwait(false))
            {
                break;
            }

            if (receiveBuffer.WrittenCount > 0)
            {
                _source.DispatchClientEvent(receiveBuffer.WrittenSpan);
            }
        }
    }

    private async Task<bool> ReceiveCompleteMessageAsync(
        WebSocket socket,
        ArrayBufferWriter<byte> receiveBuffer,
        CancellationToken token)
    {
        receiveBuffer.Clear();
        byte[] chunk = ArrayPool<byte>.Shared.Rent(4096);
        try
        {
            while (true)
            {
                ValueWebSocketReceiveResult result = await socket.ReceiveAsync(chunk.AsMemory(), token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, token).ConfigureAwait(false);
                    return false;
                }

                if (receiveBuffer.WrittenCount + result.Count > _options.MaximumReceiveMessageSize)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message exceeds maximum size.", token).ConfigureAwait(false);
                    return false;
                }

                if (result.MessageType == WebSocketMessageType.Text && result.Count > 0)
                {
                    receiveBuffer.Write(chunk.AsSpan(0, result.Count));
                }

                if (result.EndOfMessage)
                {
                    return result.MessageType == WebSocketMessageType.Text;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    private static async Task SendRenderBatchAsync(
        WebSocket socket,
        ArrayBufferWriter<byte> sendBuffer,
        long batchId,
        byte[] edits,
        CancellationToken token)
    {
        sendBuffer.Clear();
        string header = string.Create(CultureInfo.InvariantCulture, $"[{(int)ServerMessageType.RenderBatch},{batchId},");
        Encoding.UTF8.GetBytes(header, sendBuffer);
        sendBuffer.Write(edits);
        sendBuffer.Write(RenderBatchSuffix);
        await socket.SendAsync(sendBuffer.WrittenMemory, WebSocketMessageType.Text, true, token).ConfigureAwait(false);
    }
}

/// <summary>
/// Retains disconnected <see cref="ServerSession"/> instances within configured count and lifetime bounds.
/// </summary>
internal sealed class ServerSessionStore : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, ServerSession> _sessions = new(StringComparer.Ordinal);
    private readonly ServerSessionOptions _options;

    public ServerSessionStore(ServerSessionOptions options)
    {
        _options = options;
    }

    public bool TryTake(string? sessionId, [NotNullWhen(true)] out ServerSession? session)
    {
        if (string.IsNullOrEmpty(sessionId))
        {
            session = null;
            return false;
        }

        List<ServerSession>? expired = null;
        lock (_gate)
        {
            expired = CollectExpiredLocked();
            if (_sessions.Remove(sessionId, out session))
            {
                DisposeSessions(expired);
                return true;
            }
        }

        DisposeSessions(expired);
        session = null;
        return false;
    }

    public void Park(ServerSession session)
    {
        session.DisconnectedAt = DateTimeOffset.UtcNow;
        List<ServerSession>? evicted = null;
        lock (_gate)
        {
            evicted = CollectExpiredLocked();
            _sessions[session.Id] = session;

            while (_sessions.Count > _options.DisconnectedSessionMaxRetained)
            {
                string? oldestId = null;
                DateTimeOffset oldestTime = DateTimeOffset.MaxValue;
                foreach (KeyValuePair<string, ServerSession> pair in _sessions)
                {
                    if (pair.Value.DisconnectedAt < oldestTime)
                    {
                        oldestTime = pair.Value.DisconnectedAt;
                        oldestId = pair.Key;
                    }
                }

                if (oldestId is null)
                {
                    break;
                }

                if (_sessions.Remove(oldestId, out ServerSession? oldest))
                {
                    evicted ??= [];
                    evicted.Add(oldest);
                }
            }
        }

        DisposeSessions(evicted);
    }

    public async ValueTask DisposeAsync()
    {
        List<ServerSession> all;
        lock (_gate)
        {
            all = [.. _sessions.Values];
            _sessions.Clear();
        }

        foreach (ServerSession session in all)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private List<ServerSession>? CollectExpiredLocked()
    {
        if (_sessions.Count == 0)
        {
            return null;
        }

        DateTimeOffset cutoff = DateTimeOffset.UtcNow - _options.DisconnectedSessionRetentionPeriod;
        List<ServerSession>? expired = null;
        List<string>? keys = null;

        foreach (KeyValuePair<string, ServerSession> pair in _sessions)
        {
            if (pair.Value.DisconnectedAt <= cutoff)
            {
                keys ??= [];
                keys.Add(pair.Key);
            }
        }

        if (keys is not null)
        {
            expired = new List<ServerSession>(keys.Count);
            foreach (string key in keys)
            {
                if (_sessions.Remove(key, out ServerSession? removed))
                {
                    expired.Add(removed);
                }
            }
        }

        return expired;
    }

    private static void DisposeSessions(List<ServerSession>? sessions)
    {
        if (sessions is null)
        {
            return;
        }

        foreach (ServerSession session in sessions)
        {
            _ = session.DisposeAsync();
        }
    }
}
