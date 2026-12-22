-- O banco legado é de uma única empresa. Não aplicar a bases já compartilhadas
-- por empresas distintas sem mapear os usuários previamente.
CREATE TABLE crm_companies (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL PRIMARY KEY
) ENGINE=InnoDB;

INSERT INTO crm_companies (id) SELECT UUID() WHERE EXISTS (SELECT 1 FROM crm_users);

ALTER TABLE crm_users ADD COLUMN empresa_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL;
UPDATE crm_users SET empresa_id = (SELECT id FROM crm_companies) WHERE empresa_id IS NULL;
ALTER TABLE crm_users
    MODIFY empresa_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    ADD UNIQUE KEY ux_crm_users_company_id (empresa_id, id),
    ADD CONSTRAINT fk_crm_users_company FOREIGN KEY (empresa_id) REFERENCES crm_companies (id);

CREATE TABLE crm_logs (
    id BIGINT NOT NULL AUTO_INCREMENT,
    empresa_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    area VARCHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    tipo_referencia VARCHAR(40) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    id_referencia VARCHAR(128) COLLATE utf8mb4_bin NOT NULL,
    autor_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    autor_nome VARCHAR(120) NOT NULL,
    occurred_at_utc DATETIME(6) NOT NULL,
    summary TEXT NOT NULL,
    changes_json JSON NOT NULL,
    PRIMARY KEY (id),
    KEY ix_logs_screen (empresa_id, area, occurred_at_utc, id),
    KEY ix_logs_record (empresa_id, tipo_referencia, id_referencia, occurred_at_utc, id),
    CONSTRAINT fk_logs_author FOREIGN KEY (empresa_id, autor_id) REFERENCES crm_users (empresa_id, id),
    CONSTRAINT ck_logs_reference CHECK (CHAR_LENGTH(TRIM(id_referencia)) > 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TRIGGER crm_logs_no_update BEFORE UPDATE ON crm_logs
    FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Historico imutavel';
CREATE TRIGGER crm_logs_no_delete BEFORE DELETE ON crm_logs
    FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Historico imutavel';
