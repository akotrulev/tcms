-- =============================================================================
-- V39 — area packs: the sheet entry, the tester note, a stack's test procedure, an AI job's subject (plan 044 B1)
--
-- Schema only, and additive: a release cut before this feature has no entry until somebody asks for one. It alters
-- release_area and release_check, so it has to run after the cut's and the testing migrations.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE SHEET ENTRY
-- -----------------------------------------------------------------------------

CREATE TABLE release_pack_entry (
    id                   UUID        PRIMARY KEY,
    company_id           UUID        NOT NULL REFERENCES company(id),
    project_id           UUID        NOT NULL,
    release_id           UUID        NOT NULL REFERENCES release(id) ON DELETE CASCADE,
    issue_id             UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    body                 TEXT        NOT NULL,
    questions            JSONB       NOT NULL DEFAULT '[]',
    evidence_only        BOOLEAN     NOT NULL DEFAULT false,
    material_version     TEXT        NOT NULL,
    written_by_id        UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    written_at           TIMESTAMPTZ NOT NULL,
    edited_by_id         UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    redraft_requested_at TIMESTAMPTZ,
    lock_version         BIGINT      NOT NULL DEFAULT 0,
    CONSTRAINT uq_release_pack_entry UNIQUE (company_id, release_id, issue_id),
    CONSTRAINT ck_release_pack_entry_body_length CHECK (char_length(body) <= 20000),
    CONSTRAINT ck_release_pack_entry_questions CHECK (jsonb_typeof(questions) = 'array')
);
COMMENT ON TABLE release_pack_entry IS
    'What to check for one issue of one cut release (plan 044): one sheet entry, rewritten in place.';
COMMENT ON COLUMN release_pack_entry.questions IS
    'The open questions, an array of {question, assume}.';
COMMENT ON COLUMN release_pack_entry.material_version IS
    'A hash of the material the entry was written from.';
COMMENT ON COLUMN release_pack_entry.written_by_id IS
    'Who the write acted as.';
COMMENT ON COLUMN release_pack_entry.edited_by_id IS
    'The person whose signed-in save holds the entry; NULL when it is not held.';
COMMENT ON COLUMN release_pack_entry.redraft_requested_at IS
    'When a redraft was asked for: it lets one token write through a hold. NULL when none is waiting.';

CREATE INDEX ix_release_pack_entry_issue ON release_pack_entry (company_id, issue_id);


-- -----------------------------------------------------------------------------
-- 2. WHAT THE PACK ADDS TO WHAT EXISTS
-- -----------------------------------------------------------------------------

ALTER TABLE release_area
    ADD COLUMN note TEXT CONSTRAINT ck_release_area_note_length CHECK (char_length(note) <= 2000);
COMMENT ON COLUMN release_area.note IS
    'The tester note on this area or part''s pack, or NULL.';

ALTER TABLE stack
    ADD COLUMN test_procedure TEXT
        CONSTRAINT ck_stack_test_procedure_length CHECK (char_length(test_procedure) <= 10000);
COMMENT ON COLUMN stack.test_procedure IS
    'What the stack''s pack prompts tell a tester''s assistant to do; NULL means the built-in procedure.';

ALTER TABLE ai_job
    ADD COLUMN subject_id  UUID,
    ADD COLUMN subject_key TEXT;
COMMENT ON COLUMN ai_job.subject_id IS
    'What the job is about, such as a release, or NULL. No foreign key: the job is another module''s record.';
COMMENT ON COLUMN ai_job.subject_key IS
    'Which piece of the subject, such as one area''s part, or NULL.';
CREATE INDEX ai_job_subject_idx ON ai_job (company_id, project_id, kind, subject_id);

-- A verdict may now rest on evidence alone, with nothing on screen or behind an API to look at.
ALTER TABLE release_check DROP CONSTRAINT ck_release_check_checked;
ALTER TABLE release_check ADD CONSTRAINT ck_release_check_checked CHECK (
    CASE WHEN issue_id IS NOT NULL AND result IN ('PASS', 'FAIL')
         THEN checked IS NOT NULL AND checked IN ('SCREEN', 'API_ONLY', 'EVIDENCE')
         ELSE checked IS NULL END);
COMMENT ON COLUMN release_check.checked IS
    'SCREEN, API_ONLY or EVIDENCE: what was looked at. Set exactly for the PASS or FAIL of an issue.';


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates, and a table-level grant
-- covers a column added later. release_area, stack, ai_job and release_check carry their own policy already.
ALTER TABLE release_pack_entry ENABLE ROW LEVEL SECURITY;
ALTER TABLE release_pack_entry FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON release_pack_entry
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
