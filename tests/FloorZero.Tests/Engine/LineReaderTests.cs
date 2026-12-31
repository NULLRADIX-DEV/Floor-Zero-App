using System.IO.Pipes;
using System.Text;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class LineReaderTests
{
    [Fact]
    public async Task Cancel_hands_over_the_unfinished_last_line()
    {
        using var server = new AnonymousPipeServerStream(PipeDirection.Out);
        using var client = new AnonymousPipeClientStream(PipeDirection.In, server.ClientSafePipeHandle);
        using var reader = new StreamReader(client, new UTF8Encoding(false));
        var lines = new List<string>();
        var gotData = new TaskCompletionSource();
        using var cancellation = new CancellationTokenSource();
        var reading = LineReader.ReadAsync(reader, lines.Add, () => gotData.TrySetResult(), cancellation.Token);

        await server.WriteAsync("first\r\nsecond\nlast without break"u8.ToArray(), TestContext.Current.CancellationToken);
        await gotData.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await reading.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second", "last without break"], lines);
    }

    [Fact]
    public async Task Lines_split_across_chunks_are_joined()
    {
        using var reader = new StringReader($"{new string('a', 70_000)}\nb\n");
        var lines = new List<string>();

        await LineReader.ReadAsync(reader, lines.Add, () => { }, CancellationToken.None);

        Assert.Equal([70_000, 1], lines.Select(line => line.Length));
    }
}
