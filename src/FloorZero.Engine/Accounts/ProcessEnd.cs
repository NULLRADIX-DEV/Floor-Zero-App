using FloorZero.Core.Events;

namespace FloorZero.Engine.Accounts;

internal abstract record ProcessEnd;

internal sealed record TurnDone(TurnEnded Turn, bool ProgramsStopped = false) : ProcessEnd
{
    public string Text => ProgramsStopped ? RunTexts.ProgramsStopped(Turn.Result) : Turn.Result;
}

// ResultUnread: only the turn that reads the result of a task is missing
internal sealed record AccountLost(string? Error = null, bool ResultUnread = false, bool LimitMayFollow = false) : ProcessEnd;

internal sealed record SessionLost : ProcessEnd;
