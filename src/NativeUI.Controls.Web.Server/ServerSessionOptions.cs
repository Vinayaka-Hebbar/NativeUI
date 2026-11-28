namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Configures buffering, retention, and message-size limits for interactive server sessions.
/// </summary>
public sealed class ServerSessionOptions
{
    /// <summary>
    /// Gets or sets the maximum number of unacknowledged render batches buffered before flushing pauses. Defaults to <c>10</c>.
    /// </summary>
    public int MaxBufferedUnacknowledgedRenderBatches { get; set; } = 10;

    /// <summary>
    /// Gets or sets how long a disconnected session is retained for reconnects. Defaults to 3 minutes.
    /// </summary>
    public TimeSpan DisconnectedSessionRetentionPeriod { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Gets or sets the maximum number of disconnected sessions retained in memory. Defaults to <c>100</c>.
    /// </summary>
    public int DisconnectedSessionMaxRetained { get; set; } = 100;

    /// <summary>
    /// Gets or sets the maximum inbound WebSocket message size in bytes. Defaults to 32 KB.
    /// </summary>
    public int MaximumReceiveMessageSize { get; set; } = 32 * 1024;
}
