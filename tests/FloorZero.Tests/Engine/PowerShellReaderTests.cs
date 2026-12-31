using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Engine;
using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

// Alone, one test looks for readers left behind
[Collection("Timing")]
public sealed class PowerShellReaderTests : IClassFixture<ReaderWarmUp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reading_survives_the_way_through_the_process()
    {
        const string text = "Set-Content 'Prüfung.txt' 'ü'; alpha main,feature | Where-Object { beta $(gamma $x) } > out.txt";

        var reading = await new PowerShellReader(PowerShellProgram.Path).ReadAsync(text, Ct);

        Assert.Empty(reading.Unclear);
        Assert.Equal(JsonSerializer.Serialize(ScriptText.Read(text)), JsonSerializer.Serialize(reading));
    }

    [Fact]
    public async Task Text_that_never_ends_is_unreadable_in_time()
    {
        var watch = Stopwatch.StartNew();

        var reading = await new PowerShellReader(PowerShellProgram.Path).ReadAsync("     \"$(1  [a] :", Ct);

        AssertUnreadable(reading);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(6.5), watch.Elapsed.ToString());
        Assert.True(Environment.WorkingSet < 2L * 1024 * 1024 * 1024);
    }

    [Fact]
    public async Task Too_deep_chain_is_unreadable()
    {
        var text = "$a" + string.Concat(Enumerable.Repeat(".b()", 15_000));

        AssertUnreadable(await new PowerShellReader(PowerShellProgram.Path).ReadAsync(text, Ct));
    }

    [Fact]
    public async Task Slow_program_is_stopped()
    {
        AssertUnreadable(await new PowerShellReader(PowerShellProgram.Path, TimeSpan.FromMilliseconds(1)).ReadAsync("alpha", Ct));

        Assert.DoesNotContain(Process.GetProcesses(), IsReader);
    }

    [Theory]
    [InlineData("fail")]
    [InlineData("half")]
    [InlineData("second")]
    [InlineData("nothing")]
    [InlineData("part")]
    [InlineData("flood")]
    public async Task Broken_answer_is_unreadable(string wish) =>
        AssertUnreadable(await new PowerShellReader(PowerShellProgram.Fake, TimeSpan.FromSeconds(30)).ReadAsync(wish, Ct));

    [Fact]
    public async Task Endless_answer_is_stopped_while_it_is_read()
    {
        var watch = Stopwatch.StartNew();

        AssertUnreadable(await new PowerShellReader(PowerShellProgram.Fake, TimeSpan.FromSeconds(12)).ReadAsync("endless", Ct));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("whole")]
    [InlineData("slow")]
    public async Task Whole_answer_within_the_limit_is_read(string wish) =>
        Assert.Empty((await new PowerShellReader(PowerShellProgram.Fake).ReadAsync(wish, Ct)).Unclear);

    [Fact]
    public void Program_starts_in_its_own_folder() =>
        Assert.Equal(Path.GetDirectoryName(PowerShellProgram.Path), new PowerShellReader(PowerShellProgram.Path).StartInfo().WorkingDirectory);

    [Fact]
    public async Task Cancelled_call_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PowerShellReader(PowerShellProgram.Path).ReadAsync("alpha", cancelled.Token));
    }

    [Fact]
    public async Task Too_long_text_does_not_start_the_program()
    {
        var reading = await new PowerShellReader("no-such-program").ReadAsync(new string('a', 64 * 1024 + 1), Ct);

        Assert.NotEmpty(reading.Unclear);
    }

    [Fact]
    public async Task Missing_program_throws() =>
        await Assert.ThrowsAsync<Win32Exception>(() => new PowerShellReader(Path.Combine(AppContext.BaseDirectory, "no-such-program")).ReadAsync("alpha", Ct));

    [Fact]
    public void Program_starts_without_modules_and_with_a_memory_limit()
    {
        var environment = new PowerShellReader(PowerShellProgram.Path).StartInfo().Environment;

        Assert.False(environment.ContainsKey("PSModulePath"));
        Assert.Equal("0x10000000", environment["DOTNET_GCHeapHardLimit"]);
        Assert.All(environment.Keys.Where(name => name.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase)),
            name => Assert.True(name == "DOTNET_GCHeapHardLimit" || name.StartsWith("DOTNET_ROOT", StringComparison.OrdinalIgnoreCase), name));
    }

    private static void AssertUnreadable(PowerShellReading reading)
    {
        Assert.Empty(reading.Tokens);
        Assert.Contains("PowerShell konnte den Befehl nicht lesen", Assert.Single(reading.Unclear), StringComparison.Ordinal);
    }

    private static bool IsReader(Process process)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, PowerShellProgram.Path, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
