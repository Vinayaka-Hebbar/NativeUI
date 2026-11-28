namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Identifies the typed DOM mutation operations emitted by <see cref="ServerPresentationSource"/>.
/// </summary>
internal enum RenderTreeEditType : byte
{
    CreateElement = 1,
    CreateSvgElement = 2,
    AppendChild = 3,
    InsertChild = 4,
    RemoveNode = 5,
    SetAttribute = 6,
    RemoveAttribute = 7,
    SetStyle = 8,
    RemoveStyle = 9,
    SetText = 10,
    Focus = 11,
    Blur = 12,
    ScrollTo = 13,
    ShowPortal = 14,
    HidePortal = 15
}
