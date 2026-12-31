using FloorZero.Host;

namespace FloorZero.Tests.Support;

public sealed class ScriptedHiddenInput(params string[] values) : IHiddenInput
{
    private readonly Queue<string> _values = new(values);

    // So many discards find more pasted lines
    public int Pastes { get; set; }

    public int Reads { get; private set; }

    public int Discards { get; private set; }

    public void EnsureAvailable()
    {
    }

    public string Read()
    {
        Reads++;
        return _values.Dequeue();
    }

    public bool Discard()
    {
        Discards++;
        return Pastes-- > 0;
    }
}
