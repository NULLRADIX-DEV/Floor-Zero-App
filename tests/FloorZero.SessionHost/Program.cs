using FloorZero.Engine.Claude;

var launch = new ClaudeLaunch(args[0], Directory.GetCurrentDirectory(), "haiku", Path.Combine(AppContext.BaseDirectory, "guard"));
await using var session = await ClaudeSession.StartAsync(launch, CancellationToken.None);
await Task.Delay(Timeout.Infinite);
