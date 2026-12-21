-- =============================================================================
-- V23 — cards follow pull requests (plan 038 B1)
--
-- Additive: three tables and one column. Design:
-- docs/specs/2026-12-20-cards-follow-pull-requests-design.md, "Data model".
--
-- THE VERSION IS V23: the directory held V1..V22 on 2026-12-21 (plan 037 took V21 and V22).
--
-- NO GRANT: ALTER DEFAULT PRIVILEGES FOR ROLE tcms_owner (deploy/postgres/initdb/
-- 10-tcms-roles.sql) gives tcms_app its rights on every table this role creates, so the
-- three tables below are tcms_owner's and tcms_app can read and write them.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. github_connection: one repository's webhook, and the secret that signs it
-- -----------------------------------------------------------------------------

CREATE TABLE github_connection (
    id                   UUID        PRIMARY KEY,
    company_id           UUID        NOT NULL REFERENCES company(id),
    project_id           UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    repository_id        UUID        NOT NULL REFERENCES project_repository(id) ON DELETE CASCADE,
    secret               BYTEA       NOT NULL,
    repository_full_name TEXT,
    last_delivery_at     TIMESTAMPTZ,
    last_refused_at      TIMESTAMPTZ,
    created_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by           UUID,
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_by           UUID,
    CONSTRAINT uq_github_connection_repository UNIQUE (company_id, repository_id)
);
COMMENT ON TABLE github_connection IS
    'One connected repository: the id doubles as the hook id in the delivery address, and the secret '
    'verifies each delivery''s signature. Disconnecting deletes the row; issue_pull_request keeps what '
    'already happened.';
COMMENT ON COLUMN github_connection.secret IS
    'AES-GCM through SecretCipher, the notification_channel way. Never exported: ExportRedactions drops it.';
COMMENT ON COLUMN github_connection.repository_full_name IS
    'owner/name as the last delivery said; NULL until one arrives.';

ALTER TABLE github_connection ENABLE ROW LEVEL SECURITY;
ALTER TABLE github_connection FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON github_connection USING
    (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 2. github_hook_lookup: which company a delivery's hook id belongs to
-- -----------------------------------------------------------------------------

CREATE TABLE github_hook_lookup (
    hook_id    UUID PRIMARY KEY REFERENCES github_connection(id) ON DELETE CASCADE,
    company_id UUID NOT NULL REFERENCES company(id)
);
COMMENT ON TABLE github_hook_lookup IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers '
    'exactly one question — which company does this hook id belong to — because a delivery arrives '
    'before any company context can exist. Holds nothing else: the secret, the project and the '
    'repository are read from the RLS-protected github_connection row once the context is open.';
COMMENT ON COLUMN github_hook_lookup.company_id IS
    'A target, never a discriminator.';


-- -----------------------------------------------------------------------------
-- 3. issue_pull_request: the pull requests an issue is linked to
-- -----------------------------------------------------------------------------

CREATE TABLE issue_pull_request (
    id                UUID        PRIMARY KEY,
    company_id        UUID        NOT NULL REFERENCES company(id),
    project_id        UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    issue_id          UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    url               TEXT        NOT NULL CHECK (char_length(url) <= 2000),
    repository_name   TEXT        NOT NULL,
    number            INTEGER     NOT NULL,
    title             TEXT        NOT NULL CHECK (char_length(title) <= 500),
    base_branch       TEXT        NOT NULL,
    author_login      TEXT        NOT NULL,
    state             TEXT        NOT NULL CHECK (state IN ('DRAFT','OPEN','CLOSED','MERGED')),
    delivers          BOOLEAN     NOT NULL,
    into_default      BOOLEAN     NOT NULL,
    from_fork         BOOLEAN     NOT NULL,
    merge_held        BOOLEAN     NOT NULL DEFAULT false,
    github_updated_at TIMESTAMPTZ NOT NULL,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_issue_pull_request_url UNIQUE (company_id, issue_id, url)
);
COMMENT ON TABLE issue_pull_request IS
    'A pull request as the last delivery described it, linked to one issue. NO FOREIGN KEY to '
    'github_connection: disconnecting a repository keeps what already happened.';
COMMENT ON COLUMN issue_pull_request.delivers IS
    'The pull request names this issue as the work it delivers, rather than only mentioning it.';
COMMENT ON COLUMN issue_pull_request.merge_held IS
    'Merged while another delivering pull request of the issue was open; cleared on completing.';
COMMENT ON COLUMN issue_pull_request.github_updated_at IS
    'GitHub''s updated_at for the event that wrote this row: an older event is ignored.';
CREATE INDEX idx_issue_pull_request_url ON issue_pull_request (company_id, project_id, url);

ALTER TABLE issue_pull_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE issue_pull_request FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON issue_pull_request USING
    (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 4. issue.merge_waiting: why a merged card has not moved
-- -----------------------------------------------------------------------------

ALTER TABLE issue ADD COLUMN merge_waiting TEXT
    CHECK (merge_waiting IN ('NEEDS_STACK','NEEDS_SECOND_PERSON','MOVE_NOT_ALLOWED'));
COMMENT ON COLUMN issue.merge_waiting IS
    'Set when a merged pull request could not complete the issue; cleared on entering any DONE-kind '
    'status, on include, and when a delivering pull request opens.';
