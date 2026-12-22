-- =============================================================================
-- V38 — test and close a cut release: the checks, the production mark, must-test (plan 043 B1)
--
-- Schema only, and additive: nothing was cut or tested before this feature, so there is nothing to back-fill. It alters
-- release_area, so it has to run after the cut's migration.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE RELEASE CHECK
-- -----------------------------------------------------------------------------

CREATE TABLE release_check (
    id         UUID        PRIMARY KEY,
    company_id UUID        NOT NULL REFERENCES company(id),
    release_id UUID        NOT NULL REFERENCES release(id) ON DELETE CASCADE,
    -- NULL = the release's smoke test.
    issue_id   UUID        REFERENCES issue(id) ON DELETE CASCADE,
    result     TEXT        NOT NULL,
    checked    TEXT,
    note       TEXT,
    moved_at   TIMESTAMPTZ,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    CONSTRAINT ck_release_check_result CHECK (
        CASE WHEN issue_id IS NULL THEN result IN ('PASS', 'FAIL')
             ELSE result IN ('PASS', 'FAIL', 'NOT_TESTED', 'CLEARED') END),
    CONSTRAINT ck_release_check_checked CHECK (
        CASE WHEN issue_id IS NOT NULL AND result IN ('PASS', 'FAIL')
             THEN checked IS NOT NULL AND checked IN ('SCREEN', 'API_ONLY')
             ELSE checked IS NULL END),
    CONSTRAINT ck_release_check_note CHECK (
        result NOT IN ('FAIL', 'NOT_TESTED') OR (note IS NOT NULL AND btrim(note) <> '')),
    CONSTRAINT ck_release_check_note_length CHECK (char_length(note) <= 20000)
);
COMMENT ON TABLE release_check IS
    'One verdict on an issue of a cut release, or one smoke test of it, that a person recorded (plan 043). A row is '
    'added, never edited: the one with the newest id is the current one.';
COMMENT ON COLUMN release_check.issue_id IS
    'The issue the verdict is on, or NULL for the release''s smoke test.';
COMMENT ON COLUMN release_check.result IS
    'PASS, FAIL, NOT_TESTED or CLEARED; a smoke test is PASS or FAIL.';
COMMENT ON COLUMN release_check.checked IS
    'SCREEN or API_ONLY: what was looked at. Set exactly for the PASS or FAIL of an issue.';
COMMENT ON COLUMN release_check.moved_at IS
    'The issue.status_entered_at a FAIL gave the issue when it moved it, or NULL when it moved nothing.';

-- One release's current rows and their history; then one issue's, across releases. A smoke test's NULL issue_id is
-- indexed like any other value.
CREATE INDEX ix_release_check_current ON release_check (company_id, release_id, issue_id, id DESC);
CREATE INDEX ix_release_check_issue ON release_check (company_id, issue_id, id DESC);


-- -----------------------------------------------------------------------------
-- 2. WHAT TESTING WRITES ON WHAT EXISTS
-- -----------------------------------------------------------------------------

ALTER TABLE release
    ADD COLUMN production_at TIMESTAMPTZ,
    ADD COLUMN production_by UUID REFERENCES app_user(id),
    ADD COLUMN closed_by     UUID REFERENCES app_user(id),
    ADD CONSTRAINT ck_release_production_after_cut CHECK (production_at IS NULL OR status <> 'OPEN');
COMMENT ON COLUMN release.production_at IS
    'When a person marked the cut release as in production, or NULL. A release closed by import has none.';
COMMENT ON COLUMN release.production_by IS
    'Who marked it in production; NULL with release.production_at.';
COMMENT ON COLUMN release.closed_by IS
    'Who closed the release. NULL until then, and on a release no person closed, such as an imported one.';

ALTER TABLE release_area ADD COLUMN testing_started_at TIMESTAMPTZ;
COMMENT ON COLUMN release_area.testing_started_at IS
    'When a person started testing the area or part, or NULL.';

ALTER TABLE issue ADD COLUMN must_test BOOLEAN NOT NULL DEFAULT false;
COMMENT ON COLUMN issue.must_test IS
    'The release the issue is in cannot close until it has passed.';

-- A verdict's and a smoke test's files hang off the check.
ALTER TABLE attachment DROP CONSTRAINT attachment_owner_type_check;
ALTER TABLE attachment ADD CONSTRAINT attachment_owner_type_check
    CHECK (owner_type IN ('CASE','EXECUTION','STEP_RESULT','DOC_PAGE','ARTIFACT',
                          'ISSUE','ISSUE_COMMENT','DRAFT','RELEASE_CHECK'));


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates. release, release_area,
-- issue and attachment carry their own policy already.
ALTER TABLE release_check ENABLE ROW LEVEL SECURITY;
ALTER TABLE release_check FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON release_check
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
