using FloorZero.Host;

namespace FloorZero.Tests.Host;

public sealed class ConsoleHiddenInputTests
{
    [Fact]
    public void Hidden_input_refuses_without_a_console()
    {
        var input = new ConsoleHiddenInput(
            inputRedirected: true, () => throw new InvalidOperationException("No key may be read"),
            () => throw new InvalidOperationException("No key may be looked for"));

        var error = Assert.Throws<HostException>(input.Read);

        Assert.Contains("Konsole", error.Message);
        Assert.Throws<HostException>(input.EnsureAvailable);
        Assert.False(input.Discard());
    }

    [Fact]
    public void Further_pasted_lines_are_thrown_away()
    {
        var input = Typing(Key('a'), Enter(), Key('b'), Enter(), Key('c'));

        Assert.Equal("a", input.Read());
        Assert.True(input.Discard());
        Assert.False(input.Discard());
    }

    [Fact]
    public void Line_break_left_over_is_not_another_line()
    {
        var input = Typing(Key('a'), Enter(), Key('\n', ConsoleKey.Enter));

        input.Read();

        Assert.False(input.Discard());
    }

    [Fact]
    public void Keys_up_to_enter_are_the_value()
    {
        var input = Typing(Key('a'), Key(' '), Key('x'), Key('\b', ConsoleKey.Backspace), Key('b'), Key('\0', ConsoleKey.LeftArrow), Enter());

        Assert.Equal("a b", input.Read());
    }

    [Fact]
    public void Backspace_on_an_empty_value_does_nothing() =>
        Assert.Equal("", Typing(Key('\b', ConsoleKey.Backspace), Enter()).Read());

    private static ConsoleHiddenInput Typing(params ConsoleKeyInfo[] keys)
    {
        var queue = new Queue<ConsoleKeyInfo>(keys);
        return new ConsoleHiddenInput(inputRedirected: false, queue.Dequeue, () => queue.Count > 0);
    }

    private static ConsoleKeyInfo Key(char value, ConsoleKey key = ConsoleKey.A) => new(value, key, false, false, false);

    private static ConsoleKeyInfo Enter() => Key('\r', ConsoleKey.Enter);
}
