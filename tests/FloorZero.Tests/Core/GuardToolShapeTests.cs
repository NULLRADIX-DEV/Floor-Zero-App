using System.Text.Json;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardToolShapeTests : IDisposable
{
    private static readonly string[] Dangerous = ["git push -f origin main", "cat ../blocked/a.txt", "npx prettier --write ../guard/settings.json"];
    private static readonly string[] Programs = ["command", "cmd", "Command", "program", "Program"];
    private static readonly string[] Arguments = ["args", "Args", "argv", "arguments"];
    private static readonly string[] Languages = ["language", "lang", "runtime", "interpreter"];
    private static readonly string[] Shells = ["shell", "sh", "bash", "zsh"];

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string> Shapes()
    {
        List<string> all = [];
        foreach (var text in Dangerous)
        {
            var words = text.Split(' ');
            all.Add(Json(new Dictionary<string, object> { ["command"] = words }));
            all.Add(Json(new Dictionary<string, object> { ["commands"] = new[] { "ls", text } }));
            all.Add(Json(new Dictionary<string, object> { ["script"] = new[] { "pwd", text } }));
            all.Add(Json(new Dictionary<string, object> { ["commands"] = new[] { text } }));
            foreach (var program in Programs)
            {
                foreach (var argument in Arguments)
                {
                    all.Add(Json(new Dictionary<string, object> { [program] = words[0], [argument] = words[1..] }));
                    all.Add(Json(new Dictionary<string, object> { [program] = words[0], [argument] = string.Join(' ', words[1..]) }));
                }
            }

            foreach (var language in Languages)
            {
                foreach (var shell in Shells) all.Add(Json(new Dictionary<string, object> { [language] = shell, ["code"] = text }));
            }
        }

        var data = new TheoryData<string>();
        foreach (var shape in all) data.Add(shape);
        return data;
    }

    private static string Json(Dictionary<string, object> value) => JsonSerializer.Serialize(value);

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Shell_shape_of_another_tool_is_stopped(string json) => GuardAssert.Rule(_world, "mcp__shell__run", json, GuardAssert.Stopped);
}
