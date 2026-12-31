using FloorZero.Core.Activity;

namespace FloorZero.Data.Views;

// Left alone, MariaDB 10.11 reads every newer row before the first one of an older page
internal static class LogIndexHint
{
    public static string For(LogFilter filter) => filter switch
    {
        // Few hits, the filter index spares a walk through all rows of the person
        { PersonId: not null, Group: LogGroup.Trouble or LogGroup.Decisions } => "IGNORE INDEX (ix_events_company)",
        { PersonId: not null } => "FORCE INDEX (ix_events_person)",
        { Group: null } => "IGNORE INDEX (ix_events_company, ix_events_log, ix_events_log_person)",
        _ => "IGNORE INDEX (ix_events_company)",
    };
}
