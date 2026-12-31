using FloorZero.Core.Guarding;
using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class NamedScriptLookTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Long_text_costs_few_disk_looks()
    {
        var content = string.Join(' ', Enumerable.Range(0, 5_000).Select(i => $"word{i} a/b{i}"));
        var text = $"[IO.File]::WriteAllText('out.txt', '{content[..50_000]}')";

        Assert.InRange(Find(text).Looks, 0, 50);
    }

    [Fact]
    public void Command_with_endless_file_names_stops_looking()
    {
        var names = string.Join(' ', Enumerable.Range(0, 5_000).Select(i => $"f{i}.js"));

        var named = Find($"iex '{names}'");

        Assert.InRange(named.Looks, 0, 2_000);
        Assert.True(named.TooMany);
    }

    [Fact]
    public void Word_that_no_program_starts_is_not_taken_for_a_file()
    {
        File.WriteAllText(Path.Combine(_world.Work, "a.ps1"), "x");
        File.WriteAllText(Path.Combine(_world.Work, "notes"), "x");

        Assert.Empty(Find("iex 'b a notes'").Found);
    }

    private NamedFiles Find(string text)
    {
        Directory.CreateDirectory(_world.Work);
        return NamedScripts.Find(text, ScriptText.Read(text).Tokens, [_world.Work]);
    }
}
