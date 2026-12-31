namespace FloorZero.Guard;

// The first stage never allows, only the second one decides
internal sealed record HookStage(string Event, string[] Decisions)
{
    private static readonly HookStage[] All =
    [
        new("PreToolUse", ["ask", "deny"]),
        new("PermissionRequest", ["allow", "deny"]),
    ];

    public bool IsFirst => this == All[0];

    public static HookStage Of(string? name) =>
        Array.Find(All, stage => stage.Event == name) ?? throw new Refusal("Der Hook ist unbekannt.");
}
