namespace FloorZero.Data;

public sealed record SchemaState(int Current, int Supported)
{
    public bool IsCurrent => Current == Supported;
}
