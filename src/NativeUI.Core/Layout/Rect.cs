using NativeUI.Media;

namespace NativeUI.Layout;

/// <summary>
/// Represents a rectangle in 2D logical pixel coordinates.
/// </summary>
/// <param name="X">The horizontal coordinate of the top-left corner.</param>
/// <param name="Y">The vertical coordinate of the top-left corner.</param>
/// <param name="Width">The width of the rectangle.</param>
/// <param name="Height">The height of the rectangle.</param>
public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    /// <summary>
    /// Gets an empty rectangle with coordinates and dimensions set to zero.
    /// </summary>
    public static Rect Empty => new(0, 0, 0, 0);

    /// <summary>
    /// Gets the right edge coordinate (<see cref="X"/> + <see cref="Width"/>).
    /// </summary>
    public double Right => X + Width;

    /// <summary>
    /// Gets the bottom edge coordinate (<see cref="Y"/> + <see cref="Height"/>).
    /// </summary>
    public double Bottom => Y + Height;

    /// <summary>
    /// Gets the size dimensions of the rectangle.
    /// </summary>
    public Size Size => new(Width, Height);

    /// <summary>
    /// Returns a value indicating whether <paramref name="point"/> lies within or on the edges of this rectangle.
    /// </summary>
    public bool Contains(Point point)
    {
        return point.X >= X && point.X <= Right && point.Y >= Y && point.Y <= Bottom;
    }

    /// <summary>
    /// Computes the intersection of this rectangle and <paramref name="other"/>.
    /// Returns an empty rectangle if there is no intersection.
    /// </summary>
    public Rect Intersect(Rect other)
    {
        double newX = Math.Max(X, other.X);
        double newY = Math.Max(Y, other.Y);
        double newRight = Math.Min(Right, other.Right);
        double newBottom = Math.Min(Bottom, other.Bottom);

        if (newRight > newX && newBottom > newY)
        {
            return new Rect(newX, newY, newRight - newX, newBottom - newY);
        }

        return new Rect(0, 0, 0, 0);
    }

    /// <summary>
    /// Computes the smallest rectangle that contains both this rectangle and <paramref name="other"/>.
    /// </summary>
    public Rect Union(Rect other)
    {
        double left = Math.Min(X, other.X);
        double top = Math.Min(Y, other.Y);
        double right = Math.Max(Right, other.Right);
        double bottom = Math.Max(Bottom, other.Bottom);
        return new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Returns a copy of this rectangle translated by <paramref name="deltaX"/> and <paramref name="deltaY"/>.
    /// </summary>
    public Rect Offset(double deltaX, double deltaY)
    {
        return new Rect(X + deltaX, Y + deltaY, Width, Height);
    }

    /// <summary>
    /// Returns a copy of this rectangle shrunk by <paramref name="insets"/>, clamped to non-negative dimensions.
    /// </summary>
    public Rect Deflate(Thickness insets)
    {
        return new Rect(
            X + insets.Left,
            Y + insets.Top,
            Math.Max(0, Width - insets.Horizontal),
            Math.Max(0, Height - insets.Vertical));
    }

    /// <summary>
    /// Returns a copy of this rectangle expanded by <paramref name="insets"/>.
    /// </summary>
    public Rect Inflate(Thickness insets)
    {
        return new Rect(
            X - insets.Left,
            Y - insets.Top,
            Math.Max(0, Width + insets.Horizontal),
            Math.Max(0, Height + insets.Vertical));
    }

    /// <summary>
    /// Returns a copy of this rectangle with <see cref="Width"/> set to <paramref name="width"/>.
    /// </summary>
    public Rect WithWidth(double width) => new(X, Y, width, Height);

    /// <summary>
    /// Returns a copy of this rectangle with <see cref="Height"/> set to <paramref name="height"/>.
    /// </summary>
    public Rect WithHeight(double height) => new(X, Y, Width, height);
}
