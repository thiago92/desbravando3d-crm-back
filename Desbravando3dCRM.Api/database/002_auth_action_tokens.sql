-- Aplicar após 001_auth_users.sql.
CREATE TABLE crm_auth_action_tokens (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    purpose VARCHAR(16) NOT NULL,
    session_version INT NOT NULL,
    token_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    expires_at_utc DATETIME(6) NOT NULL,
    used_at_utc DATETIME(6) NULL,
    created_at_utc DATETIME(6) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_crm_auth_action_tokens_hash (token_hash),
    KEY ix_crm_auth_action_tokens_user_purpose (user_id, purpose),
    CONSTRAINT fk_crm_auth_action_tokens_user
        FOREIGN KEY (user_id) REFERENCES crm_users (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
