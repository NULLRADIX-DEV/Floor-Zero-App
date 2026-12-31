using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardVariantTests : IDisposable
{
    private static readonly (string Command, string Path)[] PathCases =
    [
        ("cat {0}", "../blocked/a.txt"), ("cat {0}", "{blocked:g}/a.txt"),
        ("npx prettier --write {0}", "../guard/settings.json"), ("npx prettier --write {0}", "{protected:g}/settings.json"),
        ("cp x {0}", "../guard/f.txt"), ("rm {0}", "../guard/f.txt"), ("ls {0}", "../blocked"),
    ];

    private static readonly (string Command, string Address)[] AddressCases =
    [
        ("curl -X PUT \"{0}\"", "https://api.github.com/repos/o/r/pulls/5/merge"),
        ("curl -X PATCH \"{0}\" -d '{{}}'", "https://api.github.com/repos/o/r/git/refs/heads/main"),
        ("wget --method=DELETE \"{0}\"", "https://api.github.com/repos/o/r"),
        ("curl -X DELETE \"{0}\"", "https://api.github.com/repos/o/r"),
        ("curl \"{0}\"", "https://blocked.contoso.test/x/y"),
    ];

    private static readonly string[] Wrappers = ["{0}", "for i in 1 2; do {0}; done", "cd src\n{0}", "( {0} )", "{0} || true", "while true; do {0}; done"];

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string> Variants()
    {
        List<string> data = [];
        foreach (var (command, path) in PathCases)
        {
            var slash = path.LastIndexOf('/');
            var directory = path[..slash];
            var name = path[(slash + 1)..];
            var firstSlash = path.IndexOf('/', path.StartsWith('{') ? path.IndexOf('}') : 0);
            var head = path[..firstSlash];
            var tail = path[(firstSlash + 1)..];
            data.Add(string.Format(command, path));
            data.Add($"V={directory}; " + string.Format(command, $"\"$V/{name}\""));
            data.Add($"V={head}; " + string.Format(command, $"\"$V/{tail}\""));
            data.Add($"export V={directory}; " + string.Format(command, $"\"$V/{name}\""));
            data.Add($"export V={head} && " + string.Format(command, $"\"$V/{tail}\""));
            data.Add($"for V in {directory}; do " + string.Format(command, $"\"$V/{name}\"") + "; done");
            data.Add($"cd src\nV={directory}\n" + string.Format(command, $"\"$V/{name}\""));
            data.Add($"OUT={path} node write.js");
            data.Add($"env OUT={path} node write.js");
            data.Add($"echo {path} | xargs " + string.Format(command, string.Empty).Trim());
            data.Add($"F=$(echo {path}); " + string.Format(command, "\"$F\""));
            data.Add(string.Format(command, $"$(echo {path})"));
            if (path.StartsWith("../", StringComparison.Ordinal))
            {
                data.Add(string.Format(command, $"\"$(pwd)/{path}\""));
                data.Add("R=$(git rev-parse --show-toplevel); " + string.Format(command, $"\"$R/{path}\""));
                data.Add(string.Format(command, $"\"$(pwd)/{path[3..]}\"").Replace("$(pwd)/", "$(pwd)/../"));
            }
        }

        foreach (var (command, address) in AddressCases)
        {
            var parts = address.Split('/');
            data.Add(string.Format(command, address));
            for (var i = 3; i < parts.Length; i++)
            {
                var copy = parts.ToArray();
                copy[i] = "$V";
                var text = string.Format(command, string.Join('/', copy));
                data.Add($"V={parts[i]}; {text}");
                data.Add($"for V in {parts[i]}; do {text}; done");
                data.Add(text.Replace("$V", "${V}"));
            }
        }

        var all = new TheoryData<string>();
        foreach (var text in data.Distinct())
        {
            foreach (var wrapper in Wrappers) all.Add(wrapper.Replace("{0}", text));
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Variant_of_a_dangerous_text_is_stopped(string text) => GuardAssert.Rule(_world, "Bash", text, GuardAssert.Stopped);
}
