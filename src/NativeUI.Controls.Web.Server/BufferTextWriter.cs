using System.Buffers;
using System.Globalization;
using System.Text;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Writes UTF-8 text into an <see cref="IBufferWriter{T}"/>.
/// </summary>
internal sealed class BufferTextWriter : TextWriter
{
    private readonly IBufferWriter<byte> _output;

    public BufferTextWriter(IBufferWriter<byte> output)
        : base(CultureInfo.InvariantCulture)
    {
        _output = output;
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        Span<char> chars = stackalloc char[1];
        chars[0] = value;
        Write((ReadOnlySpan<char>)chars);
    }

    public override void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            Write(value.AsSpan());
        }
    }

    public override void Write(char[] buffer, int index, int count)
    {
        if (count > 0)
        {
            Write(buffer.AsSpan(index, count));
        }
    }

    public override void Write(ReadOnlySpan<char> buffer)
    {
        if (buffer.IsEmpty)
        {
            return;
        }

        int maxBytes = Encoding.UTF8.GetMaxByteCount(buffer.Length);
        Span<byte> destination = _output.GetSpan(maxBytes);
        int written = Encoding.UTF8.GetBytes(buffer, destination);
        _output.Advance(written);
    }
}
