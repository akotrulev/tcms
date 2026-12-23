-- =============================================================================
-- V34 — Home: the project digest, the daily-digest switch, the baseline day (plan 049 B1)
--
-- Design: docs/specs/2026-12-20-what-happened-design.md, "Data model". Additive: one table, two columns with a
-- default and one index. Nothing is back-filled beyond the column defaults.
--
-- THE VERSION IS V34 whatever lies around it: it was pre-assigned (plan 049 D2), and it depends on V1 and V24 alone,
-- so it applies before or after the V35 to V43 files.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. project_digest: the latest AI-written account of a project
-- -----------------------------------------------------------------------------

CREATE TABLE project_digest (
    id          UUID        PRIMARY KEY,
    company_id  UUID        NOT NULL REFERENCES company(id),
    project_id  UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    body        TEXT        NOT NULL,
    period_from TIMESTAMPTZ NOT NULL,
    period_to   TIMESTAMPTZ NOT NULL,
    payer       TEXT        NOT NULL,
    written_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    written_by  UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    CONSTRAINT uq_project_digest_project UNIQUE (company_id, project_id),
    CONSTRAINT ck_project_digest_body_length CHECK (char_length(body) BETWEEN 1 AND 2000),
    CONSTRAINT ck_project_digest_period CHECK (period_from < period_to),
    CONSTRAINT ck_project_digest_payer CHECK (payer IN ('SERVER_AGENT', 'PERSON'))
);
COMMENT ON TABLE project_digest IS
    'At most one a project (plan 049): a later write replaces it. The unique constraint also serves the read.';
COMMENT ON COLUMN project_digest.body IS 'Plain text: no markup or link is made from it.';
COMMENT ON COLUMN project_digest.period_from IS 'The start of the period the text is about.';
COMMENT ON COLUMN project_digest.period_to IS 'The end of that period.';
COMMENT ON COLUMN project_digest.payer IS 'SERVER_AGENT, or PERSON when somebody ran it on their own key.';
COMMENT ON COLUMN project_digest.written_by IS 'The user of the credential that wrote it.';

-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates.
ALTER TABLE project_digest ENABLE ROW LEVEL SECURITY;
ALTER TABLE project_digest FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON project_digest
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 2. The switch and the baseline day
-- -----------------------------------------------------------------------------

ALTER TABLE server_agent ADD COLUMN daily_digest BOOLEAN NOT NULL DEFAULT true;
COMMENT ON COLUMN server_agent.daily_digest IS 'Whether a digest of this project is queued each day.';

ALTER TABLE project ADD COLUMN ai_share_from DATE NOT NULL DEFAULT CURRENT_DATE;
COMMENT ON COLUMN project.ai_share_from IS
    'The first day of the AI share baseline. A project that existed before this column has the day of the upgrade.';


-- -----------------------------------------------------------------------------
-- 3. audit_event by project: the done list, the AI share and the daily queue
-- -----------------------------------------------------------------------------

CREATE INDEX audit_event_project_idx ON audit_event (company_id, project_id, occurred_at DESC);
