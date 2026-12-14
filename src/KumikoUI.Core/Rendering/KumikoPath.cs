using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>The kind of a <see cref="KumikoPathCommand"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoPathVerb
{
    /// <summary>Starts a new contour at <see cref="KumikoPathCommand.Point1"/>.</summary>
    Move,

    /// <summary>A straight line to <see cref="KumikoPathCommand.Point1"/>.</summary>
    Line,

    /// <summary>A quadratic curve with control point <see cref="KumikoPathCommand.Point1"/> to <see cref="KumikoPathCommand.Point2"/>.</summary>
    Quad,

    /// <summary>
    /// A cubic curve with control points <see cref="KumikoPathCommand.Point1"/> and <see cref="KumikoPathCommand.Point2"/>
    /// to <see cref="KumikoPathCommand.Point3"/>.
    /// </summary>
    Cubic,

    /// <summary>
    /// An arc of the ellipse inscribed in <see cref="KumikoPathCommand.Oval"/>, from
    /// <see cref="KumikoPathCommand.StartAngle"/> through <see cref="KumikoPathCommand.SweepAngle"/>, joined to the
    /// current point by a straight line.
    /// </summary>
    Arc,

    /// <summary>Closes the current contour with a line back to its start.</summary>
    Close,
}

/// <summary>How the inside of a path that crosses itself is decided when it is filled.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoPathFillRule
{
    /// <summary>A point is inside when the contours wind around it a non-zero number of times (the default).</summary>
    NonZero,

    /// <summary>A point is inside when a ray from it crosses the contours an odd number of times; holes stay empty.</summary>
    EvenOdd,
}

/// <summary>One command of a <see cref="KumikoPath"/>. Which members are meaningful depends on <see cref="Verb"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoPathCommand
{
    private readonly float _a, _b, _c, _d, _e, _f;

    internal KumikoPathCommand(KumikoPathVerb verb, float a = 0, float b = 0, float c = 0, float d = 0, float e = 0, float f = 0)
    {
        Verb = verb;
        _a = a;
        _b = b;
        _c = c;
        _d = d;
        _e = e;
        _f = f;
    }

    /// <summary>The kind of command.</summary>
    public KumikoPathVerb Verb { get; }

    /// <summary>The end point of a move or line, the control point of a quadratic curve, or the first control point of a cubic one.</summary>
    public KumikoPoint Point1 => new(_a, _b);

    /// <summary>The end point of a quadratic curve, or the second control point of a cubic one.</summary>
    public KumikoPoint Point2 => new(_c, _d);

    /// <summary>The end point of a cubic curve.</summary>
    public KumikoPoint Point3 => new(_e, _f);

    /// <summary>The bounds of the ellipse an arc follows.</summary>
    public KumikoRect Oval => new(_a, _b, _c, _d);

    /// <summary>Where an arc starts, in degrees clockwise from the positive x axis.</summary>
    public float StartAngle => _e;

    /// <summary>How far an arc turns, in degrees; positive is clockwise.</summary>
    public float SweepAngle => _f;
}

/// <summary>
/// A shape made of lines, curves and arcs, filled or stroked by an <see cref="IVectorDrawingContext"/>.
/// </summary>
/// <remarks>
/// <para>
/// Build a path once and draw it every frame: a drawing context may keep a native copy and rebuild it only when
/// <see cref="Version"/> changes, so drawing an unchanged path costs no rebuild and no allocation. Every mutating member
/// increments <see cref="Version"/>.
/// </para>
/// <para>
/// Angles are in degrees, clockwise from the positive x axis (the y axis points down). A path is not thread-safe;
/// do not change it while a frame that draws it is being rendered.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoPath
{
    private KumikoPathCommand[] _commands;
    private int _count;
    private KumikoPathFillRule _fillRule;

    /// <summary>Creates an empty path.</summary>
    public KumikoPath()
        : this(8)
    {
    }

    /// <summary>Creates an empty path with room for <paramref name="capacity"/> commands.</summary>
    /// <param name="capacity">The number of commands to reserve room for.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is negative.</exception>
    public KumikoPath(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        _commands = capacity == 0 ? [] : new KumikoPathCommand[capacity];
    }

    /// <summary>Incremented by every change, so a drawing context can tell whether its cached copy is current.</summary>
    public int Version { get; private set; }

    /// <summary>The commands, in order.</summary>
    public ReadOnlySpan<KumikoPathCommand> Commands => _commands.AsSpan(0, _count);

    /// <summary>The number of commands.</summary>
    public int Count => _count;

    /// <summary>Whether the path has no commands.</summary>
    public bool IsEmpty => _count == 0;

    /// <summary>How a self-intersecting path is filled.</summary>
    public KumikoPathFillRule FillRule
    {
        get => _fillRule;
        set
        {
            if (_fillRule == value)
                return;
            _fillRule = value;
            Version++;
        }
    }

    /// <summary>Starts a new contour at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void MoveTo(float x, float y) => Add(new KumikoPathCommand(KumikoPathVerb.Move, x, y));

    /// <summary>Adds a straight line from the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">The x coordinate of the end point.</param>
    /// <param name="y">The y coordinate of the end point.</param>
    public void LineTo(float x, float y) => Add(new KumikoPathCommand(KumikoPathVerb.Line, x, y));

    /// <summary>Adds a quadratic curve from the current point.</summary>
    /// <param name="controlX">The x coordinate of the control point.</param>
    /// <param name="controlY">The y coordinate of the control point.</param>
    /// <param name="x">The x coordinate of the end point.</param>
    /// <param name="y">The y coordinate of the end point.</param>
    public void QuadTo(float controlX, float controlY, float x, float y) =>
        Add(new KumikoPathCommand(KumikoPathVerb.Quad, controlX, controlY, x, y));

    /// <summary>Adds a cubic curve from the current point.</summary>
    /// <param name="control1X">The x coordinate of the first control point.</param>
    /// <param name="control1Y">The y coordinate of the first control point.</param>
    /// <param name="control2X">The x coordinate of the second control point.</param>
    /// <param name="control2Y">The y coordinate of the second control point.</param>
    /// <param name="x">The x coordinate of the end point.</param>
    /// <param name="y">The y coordinate of the end point.</param>
    public void CubicTo(float control1X, float control1Y, float control2X, float control2Y, float x, float y) =>
        Add(new KumikoPathCommand(KumikoPathVerb.Cubic, control1X, control1Y, control2X, control2Y, x, y));

    /// <summary>
    /// Adds an arc of the ellipse inscribed in <paramref name="oval"/>, joined to the current point by a straight line
    /// (or starting the contour when the path is empty or the last command closed it).
    /// </summary>
    /// <param name="oval">The bounds of the ellipse.</param>
    /// <param name="startAngle">Where the arc starts, in degrees clockwise from the positive x axis.</param>
    /// <param name="sweepAngle">How far the arc turns, in degrees; positive is clockwise.</param>
    public void ArcTo(KumikoRect oval, float startAngle, float sweepAngle) =>
        Add(new KumikoPathCommand(KumikoPathVerb.Arc, oval.X, oval.Y, oval.Width, oval.Height, startAngle, sweepAngle));

    /// <summary>Closes the current contour with a line back to its start.</summary>
    public void Close() => Add(new KumikoPathCommand(KumikoPathVerb.Close));

    /// <summary>Adds a rectangle as a closed contour, clockwise from its top-left corner.</summary>
    /// <param name="rect">The rectangle.</param>
    public void AddRect(KumikoRect rect)
    {
        MoveTo(rect.Left, rect.Top);
        LineTo(rect.Right, rect.Top);
        LineTo(rect.Right, rect.Bottom);
        LineTo(rect.Left, rect.Bottom);
        Close();
    }

    /// <summary>Adds the ellipse inscribed in <paramref name="oval"/> as a closed contour, clockwise from its rightmost point.</summary>
    /// <param name="oval">The bounds of the ellipse.</param>
    public void AddOval(KumikoRect oval)
    {
        MoveTo(oval.Right, oval.Y + oval.Height / 2);
        ArcTo(oval, 0, 180);
        ArcTo(oval, 180, 180);
        Close();
    }

    /// <summary>Adds a circle as a closed contour.</summary>
    /// <param name="centerX">The x coordinate of the center.</param>
    /// <param name="centerY">The y coordinate of the center.</param>
    /// <param name="radius">The radius.</param>
    public void AddCircle(float centerX, float centerY, float radius) =>
        AddOval(new KumikoRect(centerX - radius, centerY - radius, radius * 2, radius * 2));

    /// <summary>Removes every command, keeping the allocated room and the fill rule.</summary>
    public void Reset()
    {
        if (_count == 0)
            return;
        _count = 0;
        Version++;
    }

    private void Add(KumikoPathCommand command)
    {
        if (_count == _commands.Length)
            Array.Resize(ref _commands, Math.Max(8, _commands.Length * 2));
        _commands[_count++] = command;
        Version++;
    }
}
