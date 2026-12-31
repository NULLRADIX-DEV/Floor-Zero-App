CREATE TABLE IF NOT EXISTS standing_approvals (
    id BINARY(16) NOT NULL PRIMARY KEY,
    company_id BINARY(16) NOT NULL,
    kind VARCHAR(500) CHARACTER SET utf8mb4 COLLATE utf8mb4_nopad_bin NOT NULL,
    content_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NULL,
    approval_id BINARY(16) NOT NULL,
    created_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    UNIQUE KEY ux_standing_approvals_kind (company_id, kind),
    CONSTRAINT fk_standing_approvals_company FOREIGN KEY (company_id) REFERENCES companies (id),
    CONSTRAINT fk_standing_approvals_approval FOREIGN KEY (approval_id) REFERENCES approvals (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
