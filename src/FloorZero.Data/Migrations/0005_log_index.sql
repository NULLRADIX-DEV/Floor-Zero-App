-- lets the log filter by kind, tool and person inside an index
ALTER TABLE events
    ADD COLUMN IF NOT EXISTS log_tool VARCHAR(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_nopad_bin AS (IF(kind = 'tool', LEFT(summary, 64), '')) VIRTUAL,
    ADD INDEX IF NOT EXISTS ix_events_log (company_id, kind, log_tool, person_id),
    ADD INDEX IF NOT EXISTS ix_events_log_person (company_id, person_id, kind, log_tool);
