-- =============================================================================
-- V17 — files on issues and comments (plan 035 B1; system plan 024 F2)
--
-- DDL only. The backfill of attachment.project_id and its SET NOT NULL are V18.
-- Design: docs/specs/2026-12-12-media-on-issues-and-comments-design.md, "Data
-- model".
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. attachment: its project, three more owners, the sweeper's index
-- -----------------------------------------------------------------------------
--
-- project_id is what the storage sums group by. It is NOT derivable at read time:
-- owner_id is polymorphic, so a sum per project would be one join per owner type
-- and would reach into six modules' tables.
ALTER TABLE attachment ADD COLUMN project_id UUID REFERENCES project(id) ON DELETE CASCADE;

CREATE INDEX idx_attachment_project ON attachment (company_id, project_id);

-- ISSUE and ISSUE_COMMENT are what a saved file hangs off. DRAFT is a file that
-- is uploaded and not yet saved anywhere: its owner_id is the uploader, and a
-- save claims it by moving both columns.
ALTER TABLE attachment DROP CONSTRAINT attachment_owner_type_check;
ALTER TABLE attachment ADD CONSTRAINT attachment_owner_type_check
    CHECK (owner_type IN ('CASE','EXECUTION','STEP_RESULT','DOC_PAGE','ARTIFACT',
                          'ISSUE','ISSUE_COMMENT','DRAFT'));

CREATE INDEX idx_attachment_owner_created ON attachment (company_id, owner_type, created_at);


-- -----------------------------------------------------------------------------
-- 2. upload_link: one-time permission to send one file to one issue
-- -----------------------------------------------------------------------------

CREATE TABLE upload_link (
    id         UUID        PRIMARY KEY,
    company_id UUID        NOT NULL REFERENCES company(id),
    project_id UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    issue_id   UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    created_by UUID        NOT NULL REFERENCES app_user(id),
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at TIMESTAMPTZ NOT NULL,
    used_at    TIMESTAMPTZ
);
COMMENT ON TABLE upload_link IS
    'One-time permission to send one file to one issue, for a caller that holds no session: a '
    'hosted assistant. The secret itself is stored nowhere; upload_link_lookup holds its digest.';
COMMENT ON COLUMN upload_link.created_by IS
    'Who issued the link, and so whose draft the uploaded file becomes.';
COMMENT ON COLUMN upload_link.used_at IS
    'Set once, in the transaction that stores the file. A link with a value here is spent.';
CREATE INDEX idx_upload_link_issue ON upload_link (company_id, issue_id);

ALTER TABLE upload_link ENABLE ROW LEVEL SECURITY;
ALTER TABLE upload_link FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON upload_link USING
    (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 3. upload_link_lookup: which company a presented secret belongs to
-- -----------------------------------------------------------------------------

CREATE TABLE upload_link_lookup (
    token_hash TEXT PRIMARY KEY,
    link_id    UUID NOT NULL REFERENCES upload_link(id) ON DELETE CASCADE,
    company_id UUID NOT NULL REFERENCES company(id)
);
COMMENT ON TABLE upload_link_lookup IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers '
    'exactly one question — which company does this digest belong to — because a link is presented '
    'before any company context can exist. Holds no issue, project or user: expiry and use are '
    'read from the RLS-protected upload_link row once the context is open.';
COMMENT ON COLUMN upload_link_lookup.token_hash IS
    'SHA-256 of the secret in the link''s URL.';
CREATE UNIQUE INDEX upload_link_lookup_link_idx ON upload_link_lookup (link_id);
