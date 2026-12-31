using FloorZero.Core.Events;

namespace FloorZero.Engine.Accounts;

internal abstract record LoopSignal;

internal sealed record EventSignal(ClaudeEvent Event) : LoopSignal;

internal sealed record WakeSignal : LoopSignal;

internal sealed record DeadlineSignal : LoopSignal;

internal sealed record SendDoneSignal : LoopSignal;
