using FloorZero.Core.Events;

namespace FloorZero.Data;

internal enum JournalFileState { Ready, Locked, Gone, Young }

internal sealed record JournalRead(JournalFileState State, IReadOnlyList<FloorEvent> Events, int BadLines)
{
    public static JournalRead Of(JournalFileState state) => new(state, [], 0);
}
