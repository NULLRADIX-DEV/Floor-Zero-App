using FloorZero.Data;
using FloorZero.Engine.Accounts;
using FloorZero.Engine.Claude;
using FloorZero.Host.Guarding;

namespace FloorZero.Host;

// What a command needs to run sessions, the parts a test replaces have a default
public sealed record HostContext(HostSettings Settings, Database Database, string ClaudeProgram, string GuardProgram, string ReaderProgram)
{
    public string? VersionWarning { get; init; }

    public IEventWriter Events { get; init; } = new EventStore(Database);

    public Func<ClaudeLaunch, CancellationToken, Task<ClaudeSession>> Start { get; init; } = ClaudeSession.StartAsync;

    public Func<GuardSessions, GuardDecider, CancellationToken, Task<GuardEndpoint>> StartEndpoint { get; init; } = GuardEndpoint.StartAsync;

    public ApiKeyStore ApiKeys { get; init; } = new();

    public TimeProvider Time { get; init; } = TimeProvider.System;

    public TimeSpan ApprovalPoll { get; init; } = TimeSpan.FromSeconds(2);

    public TextReader Input { get; init; } = TextReader.Null;

    public TextWriter Output { get; init; } = TextWriter.Null;

    public TextWriter Error { get; init; } = TextWriter.Null;
}
