namespace FloorZero.Guard;

internal sealed record HookInput(HookStage Stage, byte[] Bytes)
{
    public static async Task<HookInput> ReadAsync(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        using var input = Console.OpenStandardInput();
        await input.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        using var document = Json.ParseObject(bytes, "Die Eingabe ist kein JSON-Objekt.");
        return new HookInput(HookStage.Of(Json.Text(document.RootElement, "hook_event_name")), bytes);
    }
}
