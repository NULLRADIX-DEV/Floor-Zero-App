CREATE TABLE IF NOT EXISTS companies (
    id BINARY(16) NOT NULL PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6))
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS users (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    name VARCHAR(200) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    CONSTRAINT fk_users_company FOREIGN KEY (company_id) REFERENCES companies (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS devices (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    name VARCHAR(200) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    CONSTRAINT fk_devices_company FOREIGN KEY (company_id) REFERENCES companies (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS people (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    name VARCHAR(200) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    CONSTRAINT fk_people_company FOREIGN KEY (company_id) REFERENCES companies (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS accounts (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    name VARCHAR(200) NOT NULL,
    kind VARCHAR(32) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    CONSTRAINT fk_accounts_company FOREIGN KEY (company_id) REFERENCES companies (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS sessions (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    device_id BINARY(16) NOT NULL,
    person_id BINARY(16) NULL,
    account_id BINARY(16) NULL,
    claude_session_id VARCHAR(64) CHARACTER SET ascii COLLATE ascii_bin NULL,
    work_folder TEXT NOT NULL,
    state ENUM('running', 'sleeping', 'parked', 'ended') NOT NULL,
    last_seen_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    KEY ix_sessions_device_state (device_id, state),
    CONSTRAINT fk_sessions_company FOREIGN KEY (company_id) REFERENCES companies (id),
    CONSTRAINT fk_sessions_device FOREIGN KEY (device_id) REFERENCES devices (id),
    CONSTRAINT fk_sessions_person FOREIGN KEY (person_id) REFERENCES people (id),
    CONSTRAINT fk_sessions_account FOREIGN KEY (account_id) REFERENCES accounts (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- no foreign keys: buffered events may arrive before their rows
CREATE TABLE IF NOT EXISTS events (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    uid BINARY(16) NOT NULL,
    company_id BINARY(16) NOT NULL,
    device_id BINARY(16) NOT NULL,
    person_id BINARY(16) NULL,
    order_id BINARY(16) NULL,
    session_id BINARY(16) NULL,
    kind VARCHAR(64) NOT NULL,
    summary MEDIUMTEXT NOT NULL,
    detail MEDIUMTEXT NULL,
    at DATETIME(6) NOT NULL,
    UNIQUE KEY ux_events_uid (uid),
    KEY ix_events_company (company_id, id),
    KEY ix_events_person (person_id),
    KEY ix_events_order (order_id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS approvals (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    session_id BINARY(16) NOT NULL,
    call_hash VARCHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    summary MEDIUMTEXT NOT NULL,
    state ENUM('open', 'granted', 'refused', 'used') NOT NULL DEFAULT 'open',
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    decided_at DATETIME(6) NULL,
    used_at DATETIME(6) NULL,
    KEY ix_approvals_call (session_id, call_hash),
    KEY ix_approvals_company_state (company_id, state),
    CONSTRAINT fk_approvals_company FOREIGN KEY (company_id) REFERENCES companies (id),
    CONSTRAINT fk_approvals_session FOREIGN KEY (session_id) REFERENCES sessions (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `usage` (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    account_id BINARY(16) NULL,
    session_id BINARY(16) NOT NULL,
    cost_usd DECIMAL(12, 6) NOT NULL,
    at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    KEY ix_usage_company_at (company_id, at),
    CONSTRAINT fk_usage_company FOREIGN KEY (company_id) REFERENCES companies (id),
    CONSTRAINT fk_usage_account FOREIGN KEY (account_id) REFERENCES accounts (id),
    CONSTRAINT fk_usage_session FOREIGN KEY (session_id) REFERENCES sessions (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
