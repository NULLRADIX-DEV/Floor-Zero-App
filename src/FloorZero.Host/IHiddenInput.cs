namespace FloorZero.Host;

public interface IHiddenInput
{
    void EnsureAvailable();

    string Read();

    // True when typed or pasted text was still waiting
    bool Discard();
}
