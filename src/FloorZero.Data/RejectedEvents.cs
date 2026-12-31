using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed class RejectedEvents(OutboxJournal journal, ProblemSink sink)
{
    private readonly HashSet<Guid> _stuck = [];

    public bool TryMove(FloorEvent floorEvent)
    {
        bool known;
        try
        {
            known = journal.IsRejected(floorEvent.Uid);
            journal.Reject(floorEvent);
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            if (_stuck.Add(floorEvent.Uid))
            {
                sink.Report($"Die Datenbank hat ein Ereignis abgelehnt und es ließ sich nicht beiseitelegen. Floor Zero versucht es später noch einmal. (Ereignis {floorEvent.Uid:N})");
            }

            return false;
        }

        if (_stuck.Remove(floorEvent.Uid) || !known)
        {
            sink.Report($"Die Datenbank hat ein Ereignis abgelehnt. Es liegt jetzt im Ordner \"rejected\" und wird nicht erneut gesendet. (Ereignis {floorEvent.Uid:N})");
        }

        return true;
    }
}
