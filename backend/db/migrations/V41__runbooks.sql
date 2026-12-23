-- =============================================================================
-- V41 — runbooks, and runbooks run by an assistant and reported back (plan 045 B1)
--
-- Schema only, and additive: nothing was kept or run before this feature, so there is nothing to back-fill. It alters
-- release_check and release_pack_entry, so it has to run after the testing and the area packs migrations.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE RUNBOOK: its notes, its tests and every saved text
-- -----------------------------------------------------------------------------

CREATE TABLE runbook (
    id                UUID        PRIMARY KEY,
    company_id        UUID        NOT NULL REFERENCES company(id),
    project_id        UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    -- NULL = "No area". RESTRICT, like release_area.area_id: a runbook still groups by the value.
    area_id           UUID        REFERENCES classification_value(id) ON DELETE RESTRICT,
    -- No foreign key: the revision points back at the runbook, and the two rows are written together.
    notes_revision_id UUID,
    next_test_number  INT         NOT NULL DEFAULT 1,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by        UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    CONSTRAINT ck_runbook_next_test_number CHECK (next_test_number >= 1)
);
COMMENT ON TABLE runbook IS
    'What a team runs to check one area of a project (plan 045): its notes and its tests, kept from release to release.';
COMMENT ON COLUMN runbook.area_id IS
    'The Area value the runbook is for, or NULL for the issues with no area.';
COMMENT ON COLUMN runbook.notes_revision_id IS
    'The runbook_revision that holds the current notes, or NULL when none were written.';
COMMENT ON COLUMN runbook.next_test_number IS
    'The number the next test takes. Numbers are never reused.';

-- NULLS NOT DISTINCT, or "No area" (area_id NULL) could hold two runbooks.
CREATE UNIQUE INDEX uq_runbook_area ON runbook (company_id, project_id, area_id) NULLS NOT DISTINCT;

CREATE TABLE runbook_test (
    id          UUID        PRIMARY KEY,
    company_id  UUID        NOT NULL REFERENCES company(id),
    runbook_id  UUID        NOT NULL REFERENCES runbook(id) ON DELETE CASCADE,
    number      INT         NOT NULL,
    -- No foreign key: the revision points back at the test, and the two rows are written together.
    revision_id UUID        NOT NULL,
    stack_id    UUID        REFERENCES stack(id) ON DELETE SET NULL,
    every_run   BOOLEAN     NOT NULL DEFAULT false,
    retired_at  TIMESTAMPTZ,
    CONSTRAINT ck_runbook_test_number CHECK (number >= 1)
);
COMMENT ON TABLE runbook_test IS
    'One check script of a runbook (plan 045). Not a test case. Retired rather than deleted.';
COMMENT ON COLUMN runbook_test.number IS
    'The n of the key T<n>, unique in its runbook.';
COMMENT ON COLUMN runbook_test.revision_id IS
    'The runbook_revision that holds the current text.';
COMMENT ON COLUMN runbook_test.stack_id IS
    'The stack whose releases it runs for, or NULL for all of them.';
COMMENT ON COLUMN runbook_test.every_run IS
    'A core flow, run at each cut whether or not an issue touched it.';
COMMENT ON COLUMN runbook_test.retired_at IS
    'When it stopped being run, or NULL while it is live.';

CREATE UNIQUE INDEX uq_runbook_test_number ON runbook_test (company_id, runbook_id, number);

CREATE TABLE runbook_revision (
    id         UUID        PRIMARY KEY,
    company_id UUID        NOT NULL REFERENCES company(id),
    runbook_id UUID        NOT NULL REFERENCES runbook(id) ON DELETE CASCADE,
    -- NULL = a text of the notes.
    test_id    UUID        REFERENCES runbook_test(id) ON DELETE CASCADE,
    title      TEXT,
    body       TEXT        NOT NULL,
    carries    JSONB       NOT NULL DEFAULT '[]',
    case_keys  JSONB       NOT NULL DEFAULT '[]',
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    by_token   BOOLEAN     NOT NULL,
    CONSTRAINT ck_runbook_revision_title CHECK ((test_id IS NULL) = (title IS NULL)),
    CONSTRAINT ck_runbook_revision_title_length CHECK (char_length(title) BETWEEN 1 AND 200),
    CONSTRAINT ck_runbook_revision_body_length CHECK (
        char_length(body) <= CASE WHEN test_id IS NULL THEN 50000 ELSE 10000 END),
    CONSTRAINT ck_runbook_revision_carries CHECK (jsonb_typeof(carries) = 'array'),
    CONSTRAINT ck_runbook_revision_case_keys CHECK (jsonb_typeof(case_keys) = 'array')
);
COMMENT ON TABLE runbook_revision IS
    'One saved text of a runbook''s notes or of one of its tests (plan 045). A row is added, never edited.';
COMMENT ON COLUMN runbook_revision.test_id IS
    'The test the text is of, or NULL for the notes.';
COMMENT ON COLUMN runbook_revision.carries IS
    'The conditions of issues the test carries out, an array of {issueId, checkId, checkText}.';
COMMENT ON COLUMN runbook_revision.case_keys IS
    'The keys of the test cases the test carries out, shown as links.';
COMMENT ON COLUMN runbook_revision.by_token IS
    'Written by an assistant or a script rather than in a signed-in session.';

-- The history of one test or of the notes, newest first.
CREATE INDEX ix_runbook_revision_history ON runbook_revision (company_id, runbook_id, test_id, id DESC);


-- -----------------------------------------------------------------------------
-- 2. THE RUN AND WHAT IT REPORTS
-- -----------------------------------------------------------------------------

CREATE TABLE runbook_run (
    id          UUID        PRIMARY KEY,
    company_id  UUID        NOT NULL REFERENCES company(id),
    project_id  UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    release_id  UUID        NOT NULL REFERENCES release(id) ON DELETE CASCADE,
    area_id     UUID        REFERENCES classification_value(id) ON DELETE RESTRICT,
    part        SMALLINT    NOT NULL,
    number      INT         NOT NULL,
    status      TEXT        NOT NULL,
    started_by  UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    assistant   TEXT,
    build       TEXT        NOT NULL,
    environment TEXT        NOT NULL,
    started_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    finished_at TIMESTAMPTZ,
    deviations  JSONB       NOT NULL DEFAULT '[]',
    left_behind TEXT,
    CONSTRAINT ck_runbook_run_part CHECK (part >= 1),
    CONSTRAINT ck_runbook_run_number CHECK (number >= 1),
    CONSTRAINT ck_runbook_run_status CHECK (status IN ('RUNNING', 'FINISHED', 'ABANDONED')),
    CONSTRAINT ck_runbook_run_finished CHECK (status <> 'FINISHED' OR finished_at IS NOT NULL),
    CONSTRAINT ck_runbook_run_assistant_length CHECK (char_length(assistant) <= 100),
    CONSTRAINT ck_runbook_run_build_length CHECK (char_length(build) <= 100),
    CONSTRAINT ck_runbook_run_environment_length CHECK (char_length(environment) <= 60),
    CONSTRAINT ck_runbook_run_deviations CHECK (jsonb_typeof(deviations) = 'array'),
    CONSTRAINT ck_runbook_run_left_behind_length CHECK (char_length(left_behind) <= 4000)
);
COMMENT ON TABLE runbook_run IS
    'One run of a runbook on one area or part of a cut release (plan 045).';
COMMENT ON COLUMN runbook_run.area_id IS
    'The area of the part that was run, as in release_area; NULL is "No area".';
COMMENT ON COLUMN runbook_run.number IS
    'The run''s number within its release, area and part, from 1.';
COMMENT ON COLUMN runbook_run.status IS
    'RUNNING, FINISHED or ABANDONED.';
COMMENT ON COLUMN runbook_run.assistant IS
    'The name of the connection that started it, or NULL for a signed-in session.';
COMMENT ON COLUMN runbook_run.environment IS
    'The name of the environment it ran on. No address is asked for.';
COMMENT ON COLUMN runbook_run.deviations IS
    'Where the run differed from the runbook, an array of {what, why}.';
COMMENT ON COLUMN runbook_run.left_behind IS
    'What stays changed on the environment, or NULL.';

CREATE UNIQUE INDEX uq_runbook_run_number ON runbook_run (company_id, release_id, area_id, part, number) NULLS NOT DISTINCT;

-- At most one running run of a part, "No area" included.
CREATE UNIQUE INDEX uq_runbook_run_running ON runbook_run (company_id, release_id, area_id, part) NULLS NOT DISTINCT
    WHERE status = 'RUNNING';

CREATE TABLE runbook_run_result (
    id          UUID        PRIMARY KEY,
    company_id  UUID        NOT NULL REFERENCES company(id),
    run_id      UUID        NOT NULL REFERENCES runbook_run(id) ON DELETE CASCADE,
    test_id     UUID        NOT NULL REFERENCES runbook_test(id),
    revision_id UUID        NOT NULL REFERENCES runbook_revision(id),
    outcome     TEXT        NOT NULL,
    checked     TEXT,
    observed    TEXT        NOT NULL,
    recorded_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT ck_runbook_run_result_outcome CHECK (outcome IN ('PASSED', 'FAILED', 'NOT_RUN')),
    CONSTRAINT ck_runbook_run_result_checked CHECK (
        CASE WHEN outcome IN ('PASSED', 'FAILED')
             THEN checked IS NOT NULL AND checked IN ('SCREEN', 'API_ONLY')
             ELSE checked IS NULL END),
    CONSTRAINT ck_runbook_run_result_observed_length CHECK (char_length(observed) BETWEEN 1 AND 4000)
);
COMMENT ON TABLE runbook_run_result IS
    'One test as one run ran it (plan 045). Replaced while the run is running.';
COMMENT ON COLUMN runbook_run_result.revision_id IS
    'The text of the test that was run.';
COMMENT ON COLUMN runbook_run_result.checked IS
    'SCREEN or API_ONLY: what was looked at. Set exactly for PASSED and FAILED.';
COMMENT ON COLUMN runbook_run_result.observed IS
    'What was seen; for NOT_RUN, why.';

CREATE UNIQUE INDEX uq_runbook_run_result_test ON runbook_run_result (company_id, run_id, test_id);

CREATE TABLE runbook_run_issue (
    id         UUID PRIMARY KEY,
    company_id UUID NOT NULL REFERENCES company(id),
    run_id     UUID NOT NULL REFERENCES runbook_run(id) ON DELETE CASCADE,
    issue_id   UUID NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    result     TEXT NOT NULL,
    checked    TEXT,
    note       TEXT,
    waiting    TEXT,
    check_id   UUID REFERENCES release_check(id),
    not_run    JSONB NOT NULL DEFAULT '[]',
    CONSTRAINT ck_runbook_run_issue_result CHECK (result IN ('PASS', 'FAIL', 'NOT_TESTED')),
    CONSTRAINT ck_runbook_run_issue_checked CHECK (checked IN ('SCREEN', 'API_ONLY', 'EVIDENCE')),
    CONSTRAINT ck_runbook_run_issue_note_length CHECK (char_length(note) <= 4000),
    CONSTRAINT ck_runbook_run_issue_not_run CHECK (jsonb_typeof(not_run) = 'array'),
    CONSTRAINT ck_runbook_run_issue_waiting CHECK (
        waiting IN ('MUST_TEST_SCREEN', 'FAILED', 'SCREEN_RETEST', 'PERSON_VERDICT', 'EARLIER_FAILURE'))
);
COMMENT ON TABLE runbook_run_issue IS
    'What one finished run found for one issue (plan 045). Written when the run is finished.';
COMMENT ON COLUMN runbook_run_issue.waiting IS
    'Why it was held for a person when the run finished, or NULL when it was not.';
COMMENT ON COLUMN runbook_run_issue.check_id IS
    'The release_check the run recorded for the issue, or NULL when it recorded none.';
COMMENT ON COLUMN runbook_run_issue.not_run IS
    'The check lines and test keys not run of a NOT_TESTED outcome, as they were when the run finished.';

CREATE UNIQUE INDEX uq_runbook_run_issue ON runbook_run_issue (company_id, run_id, issue_id);

-- The newest run that reports on an issue.
CREATE INDEX ix_runbook_run_issue_issue ON runbook_run_issue (company_id, issue_id, id DESC);

CREATE TABLE runbook_run_assumption (
    id           UUID        PRIMARY KEY,
    company_id   UUID        NOT NULL REFERENCES company(id),
    run_id       UUID        NOT NULL REFERENCES runbook_run(id) ON DELETE CASCADE,
    issue_id     UUID        REFERENCES issue(id) ON DELETE SET NULL,
    question     TEXT        NOT NULL,
    assumed      TEXT        NOT NULL,
    answer       TEXT,
    confirmed_by UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    confirmed_at TIMESTAMPTZ,
    correction   TEXT,
    CONSTRAINT ck_runbook_run_assumption_question_length CHECK (char_length(question) <= 500),
    CONSTRAINT ck_runbook_run_assumption_assumed_length CHECK (char_length(assumed) <= 500),
    CONSTRAINT ck_runbook_run_assumption_correction_length CHECK (char_length(correction) <= 500),
    CONSTRAINT ck_runbook_run_assumption_confirmed CHECK ((confirmed_by IS NULL) = (confirmed_at IS NULL))
);
COMMENT ON TABLE runbook_run_assumption IS
    'Something a run assumed to carry on, waiting for a person to confirm it (plan 045).';
COMMENT ON COLUMN runbook_run_assumption.issue_id IS
    'The issue whose sheet question it answers, or NULL.';
COMMENT ON COLUMN runbook_run_assumption.answer IS
    'What the tester told the assistant.';
COMMENT ON COLUMN runbook_run_assumption.correction IS
    'The person''s ruling when it differs from what was assumed.';

CREATE INDEX ix_runbook_run_assumption_run ON runbook_run_assumption (company_id, run_id, id);


-- -----------------------------------------------------------------------------
-- 3. WHAT A RUN ADDS TO WHAT EXISTS
-- -----------------------------------------------------------------------------

ALTER TABLE release_check
    ADD COLUMN run_id UUID REFERENCES runbook_run(id),
    ADD COLUMN by_run BOOLEAN NOT NULL DEFAULT false,
    ADD CONSTRAINT ck_release_check_by_run CHECK (NOT by_run OR run_id IS NOT NULL);
COMMENT ON TABLE release_check IS
    'One verdict on an issue of a cut release, or one smoke test of it, recorded by a person or by finishing a run '
    '(plans 043 and 045). A row is added, never edited: the one with the newest id is the current one.';
COMMENT ON COLUMN release_check.run_id IS
    'The runbook_run the verdict names, or NULL.';
COMMENT ON COLUMN release_check.by_run IS
    'Finishing that run recorded the verdict, rather than a person who named the run.';

ALTER TABLE release_pack_entry ADD COLUMN no_screen BOOLEAN NOT NULL DEFAULT false;
COMMENT ON COLUMN release_pack_entry.no_screen IS
    'The issue has nothing a person can see on a screen.';

-- A run result's files hang off the result.
ALTER TABLE attachment DROP CONSTRAINT attachment_owner_type_check;
ALTER TABLE attachment ADD CONSTRAINT attachment_owner_type_check
    CHECK (owner_type IN ('CASE','EXECUTION','STEP_RESULT','DOC_PAGE','ARTIFACT',
                          'ISSUE','ISSUE_COMMENT','DRAFT','RELEASE_CHECK','RUN_RESULT'));

-- A link for a run's evidence names a project and no issue.
ALTER TABLE upload_link ALTER COLUMN issue_id DROP NOT NULL;
COMMENT ON TABLE upload_link IS
    'One-time permission to send one file to one issue, or to one project when issue_id is NULL, for a caller that holds '
    'no session: a hosted assistant. The secret itself is stored nowhere; upload_link_lookup holds its digest.';


-- -----------------------------------------------------------------------------
-- 4. ROW LEVEL SECURITY — seven more forced policies
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates, and a table-level grant
-- covers a column added later.
ALTER TABLE runbook ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_test ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_test FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_test
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_revision ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_revision FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_revision
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_run FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_run
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_run_result ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_run_result FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_run_result
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_run_issue ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_run_issue FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_run_issue
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE runbook_run_assumption ENABLE ROW LEVEL SECURITY;
ALTER TABLE runbook_run_assumption FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON runbook_run_assumption
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
