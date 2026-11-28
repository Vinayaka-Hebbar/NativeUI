namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Identifies the typed envelope messages sent from the server to the browser.
/// </summary>
internal enum ServerMessageType : byte
{
    RenderBatch = 1,
    Error = 2,
    SessionExpired = 3
}

/// <summary>
/// Identifies the typed envelope messages sent from the browser to the server.
/// </summary>
internal enum ClientMessageType : byte
{
    BatchAcknowledged = 1,
    PointerEvent = 2,
    KeyEvent = 3,
    TextInput = 4,
    ScrollChanged = 5
}

/// <summary>
/// Identifies pointer event kinds in <see cref="ClientMessageType.PointerEvent"/> payloads.
/// </summary>
internal enum ServerPointerKind : byte
{
    Down = 1,
    Up = 2,
    Move = 3,
    Leave = 4
}
