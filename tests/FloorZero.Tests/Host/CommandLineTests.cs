using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class CommandLineTests : IDisposable
{
    private static readonly string Host = BuiltProgram.Path("floorzero");

    private readonly FloorZeroHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData("setup extra")]
    [InlineData("run")]
    [InlineData("run --repo .")]
    [InlineData("run --repo . --text x --nope y")]
    [InlineData("run --repo . --text x --max-budget-usd none")]
    [InlineData("resume extra")]
    [InlineData("approve")]
    [InlineData("release")]
    public async Task Unknown_command_lists_the_commands(string arguments)
    {
        var (exit, _, error) = await RunAsync(arguments);

        Assert.Equal(1, exit);
        foreach (var command in new[] { "setup", "run", "resume", "approvals", "approve", "refuse", "release", "standing" })
        {
            Assert.Contains($"floorzero {command}", error);
        }
    }

    [Theory]
    [InlineData("run --repo . --text x")]
    [InlineData("run --text x --repo . --model haiku --max-budget-usd 0.50")]
    [InlineData("resume")]
    [InlineData("resume --model haiku")]
    [InlineData("approvals")]
    [InlineData("approve 1")]
    [InlineData("refuse 1")]
    [InlineData("standing")]
    [InlineData("release 1")]
    public async Task Command_without_setup_asks_for_it(string arguments)
    {
        var (exit, _, error) = await RunAsync(arguments);

        Assert.Equal(1, exit);
        Assert.Contains("floorzero setup", error);
        Assert.DoesNotContain("floorzero run", error);
    }

    [Fact]
    public async Task Broken_settings_end_setup_with_a_message()
    {
        File.WriteAllText(Path.Combine(_home.Path, "settings.json"), "{ broken");

        var (exit, _, error) = await RunAsync("setup");

        Assert.Equal(1, exit);
        Assert.Contains("nicht lesbar", error);
        Assert.DoesNotContain("Exception", error);
    }

    [Fact]
    public async Task Setup_with_piped_answers_is_refused_before_the_first_question()
    {
        var (exit, output, error) = await RunAsync("setup", "db.example.org\n\n\n\ninvented-secret\n");

        Assert.Equal(1, exit);
        Assert.Contains("Konsole", error);
        Assert.DoesNotContain("Server", output);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
    }

    private static async Task<(int Exit, string Output, string Error)> RunAsync(string arguments, string input = "")
    {
        var info = new ProcessStartInfo(Host, arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        try
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The program may end before it reads
        }

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await output, await error);
    }
}
