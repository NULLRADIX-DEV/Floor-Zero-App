namespace FloorZero.Core.Activity;

// One sentence of each kind of work
internal static class Told
{
    private const int LineLength = 200;

    public static Activity Writing(string text) => new(ActivityKind.Writing, text);

    public static Activity Searching(string text) => new(ActivityKind.Searching, text);

    public static Activity Running(string text) => new(ActivityKind.Running, text);

    public static Activity Talking(string text) => new(ActivityKind.Talking, text);

    public static Activity Thinking(string text) => new(ActivityKind.Thinking, text);

    public static Activity Planning(string text) => new(ActivityKind.Planning, text);

    public static Activity Waiting(string text) => new(ActivityKind.Waiting, text);

    public static Activity Free(string text) => new(ActivityKind.Free, text);

    public static string? Line(string? text, LineKind kind = LineKind.Plain) => TextLine.First(text, LineLength, kind);

    public static string After(string start, string? rest) => rest is null ? start : $"{start}: {rest}";
}
