using FloorZero.Core.Events;
using FloorZero.Core.Guarding;

namespace FloorZero.Core.Firm;

public enum LoopKind { SameFailure, NoProgress }

public sealed class LoopWatch(DateTimeOffset start)
{
    private const int FailuresInARow = 10;
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(60);

    private readonly Dictionary<string, (string Call, bool Subagent)> open = [];
    // Main agent and subagents, each in its own row
    private readonly Dictionary<bool, (string Call, int Count)> failures = [];
    private readonly HashSet<string> fingerprints = [];
    private DateTimeOffset progressAt = start;
    private bool failureReported;
    private bool quietReported;

    public LoopKind? See(ClaudeEvent claudeEvent)
    {
        switch (claudeEvent)
        {
            case ToolCalled called:
                open[called.ToolUseId] = (CallHash.Of(Guid.Empty, called.Tool, string.Empty, called.Input, []), called.FromSubagent);
                return null;
            case ToolFinished finished when open.Remove(finished.ToolUseId, out var call):
                return Count(call.Call, call.Subagent, finished.IsError);
            case TurnEnded:
                open.Clear();
                return null;
            default:
                return null;
        }
    }

    public LoopKind? Tick(string fingerprint, DateTimeOffset now)
    {
        // The first one is where the work starts, not progress
        if (fingerprints.Add(fingerprint) && fingerprints.Count > 1)
        {
            Reported(now);
        }

        if (quietReported || now - progressAt < Quiet)
        {
            return null;
        }

        quietReported = true;
        return LoopKind.NoProgress;
    }

    public void Reported(DateTimeOffset now)
    {
        progressAt = now;
        quietReported = false;
        if (failureReported)
        {
            failureReported = false;
            failures.Clear();
        }
    }

    private LoopKind? Count(string call, bool subagent, bool failed)
    {
        var row = failures.GetValueOrDefault(subagent);
        var count = !failed ? 0 : call == row.Call ? row.Count + 1 : 1;
        failures[subagent] = (call, count);
        if (failureReported || count < FailuresInARow)
        {
            return null;
        }

        failureReported = true;
        return LoopKind.SameFailure;
    }
}
