using System.Collections.Concurrent;
using FloorZero.Core.Events;
using FloorZero.Data;

// args: outbox folder, result folder, name, seconds
var (folder, results, name, seconds) = (args[0], args[1], args[2], int.Parse(args[3]));
Directory.CreateDirectory(results);
var writer = new SeenWriter();
var posted = new List<Guid>();
var outbox = new EventOutbox(writer, folder, TimeProvider.System);
var problems = new ConcurrentQueue<string>();
outbox.Problem += problems.Enqueue;
var end = DateTime.UtcNow.AddSeconds(seconds);
var random = new Random();
while (DateTime.UtcNow < end)
{
    var floorEvent = new FloorEvent(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null, null, "text", name, null, DateTimeOffset.UtcNow);
    posted.Add(floorEvent.Uid);
    outbox.Post(floorEvent);
    if (random.Next(20) == 0) await Task.Delay(random.Next(15));
}

await outbox.DisposeAsync();
File.WriteAllLines(Path.Combine(results, name + ".posted"), posted.Select(uid => uid.ToString("N")));
File.WriteAllLines(Path.Combine(results, name + ".sent"), writer.Seen.Select(uid => uid.ToString("N")));
File.WriteAllLines(Path.Combine(results, name + ".problems"), problems);

internal sealed class SeenWriter : IEventWriter
{
    public ConcurrentQueue<Guid> Seen { get; } = new();

    public async Task AppendAsync(IReadOnlyList<FloorEvent> events, CancellationToken ct)
    {
        await Task.Delay(3, ct);
        foreach (var floorEvent in events)
        {
            Seen.Enqueue(floorEvent.Uid);
        }
    }
}
