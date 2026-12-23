-- =============================================================================
-- V43 — findings verified before they are logged (plan 046 B1)
--
-- Additive: no finding exists before this feature. The one back-fill is issue_type.is_defect. It alters release_check
-- and restates the attachment owners, so it has to run after the testing and the runbooks migrations.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE FINDING AND ITS NOTES
-- -----------------------------------------------------------------------------

CREATE TABLE release_finding (
    id                      UUID        PRIMARY KEY,
    company_id              UUID        NOT NULL REFERENCES company(id),
    project_id              UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    release_id              UUID        NOT NULL REFERENCES release(id) ON DELETE CASCADE,
    run_id                  UUID        NOT NULL REFERENCES runbook_run(id) ON DELETE CASCADE,
    test_id                 UUID        REFERENCES runbook_test(id),
    number                  INT         NOT NULL,
    kind                    TEXT        NOT NULL,
    severity                TEXT        NOT NULL DEFAULT 'MEDIUM',
    title                   TEXT        NOT NULL,
    steps                   TEXT,
    expected                TEXT,
    decided_by              TEXT,
    actual                  TEXT,
    environment             TEXT,
    build                   TEXT,
    account                 TEXT,
    no_file_reason          TEXT,
    found_in_issue_id       UUID        REFERENCES issue(id) ON DELETE SET NULL,
    still_fails             BOOLEAN     NOT NULL DEFAULT false,
    stack_id                UUID        REFERENCES stack(id) ON DELETE SET NULL,
    same_as_issue_id        UUID        REFERENCES issue(id) ON DELETE SET NULL,
    owner_id                UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    status                  TEXT        NOT NULL DEFAULT 'OPEN',
    outcome                 TEXT,
    -- No action rather than restrict: a project's deletion takes the issue and the finding in one statement.
    issue_id                UUID        REFERENCES issue(id),
    verified_by             UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    verified_at             TIMESTAMPTZ,
    ruled_by                UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    ruled_at                TIMESTAMPTZ,
    close_reason            TEXT,
    close_note              TEXT,
    duplicate_of_id         UUID        REFERENCES release_finding(id),
    closed_by               UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    closed_at               TIMESTAMPTZ,
    row_version             INT         NOT NULL DEFAULT 1,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by              UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    updated_at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    by_token                BOOLEAN     NOT NULL,
    created_idempotency_key TEXT,
    CONSTRAINT ck_release_finding_number CHECK (number >= 1),
    CONSTRAINT ck_release_finding_kind CHECK (kind IN ('BUG', 'QUESTION')),
    CONSTRAINT ck_release_finding_severity CHECK (severity IN ('CRITICAL', 'HIGH', 'MEDIUM', 'LOW')),
    CONSTRAINT ck_release_finding_status CHECK (status IN ('OPEN', 'LOGGED', 'CLOSED')),
    CONSTRAINT ck_release_finding_outcome CHECK (outcome IN ('NEW_BUG', 'RETURNED', 'EXISTING')),
    CONSTRAINT ck_release_finding_close_reason CHECK (close_reason IN ('NOT_A_BUG', 'CANNOT_REPRODUCE', 'DUPLICATE')),
    CONSTRAINT ck_release_finding_title_length CHECK (char_length(title) BETWEEN 1 AND 200),
    CONSTRAINT ck_release_finding_steps_length CHECK (char_length(steps) <= 10000),
    CONSTRAINT ck_release_finding_expected_length CHECK (char_length(expected) <= 4000),
    CONSTRAINT ck_release_finding_decided_by_length CHECK (char_length(decided_by) <= 2000),
    CONSTRAINT ck_release_finding_actual_length CHECK (char_length(actual) <= 10000),
    CONSTRAINT ck_release_finding_environment_length CHECK (char_length(environment) <= 60),
    CONSTRAINT ck_release_finding_build_length CHECK (char_length(build) <= 100),
    CONSTRAINT ck_release_finding_account_length CHECK (char_length(account) <= 500),
    CONSTRAINT ck_release_finding_no_file_reason_length CHECK (char_length(no_file_reason) <= 500),
    CONSTRAINT ck_release_finding_close_note_length CHECK (char_length(close_note) <= 2000),
    -- Each of the four is set exactly when the finding is logged, so none of them can be left behind by a reopen.
    CONSTRAINT ck_release_finding_logged CHECK (
        CASE WHEN status = 'LOGGED'
             THEN outcome IS NOT NULL AND issue_id IS NOT NULL AND verified_by IS NOT NULL AND verified_at IS NOT NULL
             ELSE outcome IS NULL AND issue_id IS NULL AND verified_by IS NULL AND verified_at IS NULL END),
    CONSTRAINT ck_release_finding_closed CHECK (
        CASE WHEN status = 'CLOSED'
             THEN close_reason IS NOT NULL AND closed_by IS NOT NULL AND closed_at IS NOT NULL
             ELSE close_reason IS NULL AND closed_by IS NULL AND closed_at IS NULL END),
    CONSTRAINT ck_release_finding_duplicate CHECK (
        (duplicate_of_id IS NOT NULL) = (close_reason IS NOT DISTINCT FROM 'DUPLICATE'))
);
COMMENT ON TABLE release_finding IS
    'One thing a run found in a cut release, kept as a report until a person logs or closes it (plan 046). Not an issue.';
COMMENT ON COLUMN release_finding.test_id IS
    'The test whose result in this run the finding cites, or NULL.';
COMMENT ON COLUMN release_finding.number IS
    'The finding''s number in its release, from 1.';
COMMENT ON COLUMN release_finding.kind IS
    'BUG when something written decides what was expected, QUESTION when nothing does.';
COMMENT ON COLUMN release_finding.decided_by IS
    'The criterion, comment, page or ruling that decides the expected result.';
COMMENT ON COLUMN release_finding.account IS
    'The test user and record ids, or that there was no sign-in. Never a password, PIN or secret.';
COMMENT ON COLUMN release_finding.no_file_reason IS
    'Why there is no evidence file.';
COMMENT ON COLUMN release_finding.found_in_issue_id IS
    'The issue of the release whose test found it, or NULL.';
COMMENT ON COLUMN release_finding.still_fails IS
    'The reporter says the found-in bug''s own expected result still fails.';
COMMENT ON COLUMN release_finding.stack_id IS
    'The stack the fix lies on, or NULL when the reporter is not sure.';
COMMENT ON COLUMN release_finding.same_as_issue_id IS
    'An issue the reporter thinks already describes it.';
COMMENT ON COLUMN release_finding.status IS
    'OPEN (to verify), LOGGED or CLOSED.';
COMMENT ON COLUMN release_finding.outcome IS
    'What logging made of it: NEW_BUG, RETURNED or EXISTING.';
COMMENT ON COLUMN release_finding.issue_id IS
    'The issue it became or was added to.';
COMMENT ON COLUMN release_finding.ruled_by IS
    'Who ruled a question a bug, or NULL.';
COMMENT ON COLUMN release_finding.row_version IS
    'The number every change raises, checked before a change is made.';
COMMENT ON COLUMN release_finding.by_token IS
    'Recorded by an assistant or a script rather than in a signed-in session.';

CREATE UNIQUE INDEX uq_release_finding_number ON release_finding (company_id, release_id, number);

CREATE UNIQUE INDEX uq_release_finding_idempotency ON release_finding (company_id, release_id, created_idempotency_key)
    WHERE created_idempotency_key IS NOT NULL;

-- The release's list and counts.
CREATE INDEX ix_release_finding_release ON release_finding (company_id, release_id, status, number);
-- The project's list, and an area's past findings.
CREATE INDEX ix_release_finding_project ON release_finding (company_id, project_id, status, id DESC);
-- An issue's page, and similar findings.
CREATE INDEX ix_release_finding_found_in ON release_finding (company_id, found_in_issue_id);
-- A logged issue's page and files.
CREATE INDEX ix_release_finding_issue ON release_finding (company_id, issue_id);

CREATE TABLE release_finding_note (
    id         UUID        PRIMARY KEY,
    company_id UUID        NOT NULL REFERENCES company(id),
    finding_id UUID        NOT NULL REFERENCES release_finding(id) ON DELETE CASCADE,
    body       TEXT        NOT NULL,
    run_id     UUID        REFERENCES runbook_run(id),
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    by_token   BOOLEAN     NOT NULL,
    CONSTRAINT ck_release_finding_note_body_length CHECK (char_length(body) BETWEEN 1 AND 10000)
);
COMMENT ON TABLE release_finding_note IS
    'One remark on a finding (plan 046). A row is added, never edited.';
COMMENT ON COLUMN release_finding_note.run_id IS
    'A later run that saw the same thing again, or NULL.';
COMMENT ON COLUMN release_finding_note.by_token IS
    'Written by an assistant or a script rather than in a signed-in session.';

CREATE INDEX ix_release_finding_note_finding ON release_finding_note (company_id, finding_id, id);


-- -----------------------------------------------------------------------------
-- 2. WHAT A FINDING ADDS TO WHAT EXISTS
-- -----------------------------------------------------------------------------

ALTER TABLE release_check ADD COLUMN finding_id UUID REFERENCES release_finding(id) ON DELETE SET NULL;
COMMENT ON COLUMN release_check.finding_id IS
    'The release_finding the verdict was recorded from, or NULL.';

-- A finding's own files hang off the finding.
ALTER TABLE attachment DROP CONSTRAINT attachment_owner_type_check;
ALTER TABLE attachment ADD CONSTRAINT attachment_owner_type_check
    CHECK (owner_type IN ('CASE','EXECUTION','STEP_RESULT','DOC_PAGE','ARTIFACT',
                          'ISSUE','ISSUE_COMMENT','DRAFT','RELEASE_CHECK','RUN_RESULT','FINDING'));

ALTER TABLE issue_type ADD COLUMN is_defect BOOLEAN NOT NULL DEFAULT false;
COMMENT ON COLUMN issue_type.is_defect IS
    'True for the type that records a defect (Bug in the seed): what logging a finding creates, and what can be '
    'returned by one.';

-- issue_type is under forced row level security, which binds the owner too: one company at a time.
DO $$
DECLARE
    v_company UUID;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        UPDATE issue_type SET is_defect = true WHERE company_id = v_company AND name = 'Bug';
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END $$;


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — two more forced policies
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates.
ALTER TABLE release_finding ENABLE ROW LEVEL SECURITY;
ALTER TABLE release_finding FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON release_finding
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE release_finding_note ENABLE ROW LEVEL SECURITY;
ALTER TABLE release_finding_note FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON release_finding_note
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 4. A NEW PROJECT'S Bug TYPE IS MARKED
--
-- V25's function body, restated with one change: issue_type.is_defect on the seeded types.
-- -----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tcms_seed_project_defaults(p_company_id UUID, p_project_id UUID)
    RETURNS void
    LANGUAGE plpgsql AS $$
DECLARE
    v_spec RECORD;
    v_board RECORD;
    v_col RECORD;
    v_board_id UUID;
    v_column_id UUID;
    v_written INT;
    v_stack_id UUID;
BEGIN
    PERFORM tcms_assert_company_context(p_company_id);

    IF NOT EXISTS (SELECT 1 FROM project WHERE id = p_project_id) THEN
        RAISE EXCEPTION 'project % is not visible in company %', p_project_id, p_company_id
            USING ERRCODE = '23503';
    END IF;

    -- V25. TWO PROJECT-SCOPED DIMENSIONS. Area (V25; Feature until then) is the one list of
    -- a project's functional areas, shared by test cases and issues, and is seeded empty:
    -- inventing a client's areas for them is how a controlled vocabulary gets worked around.
    INSERT INTO classification_dimension
        (id, company_id, project_id, key, name, cardinality, controlled, hierarchical, locked, position, applies_to)
    SELECT gen_random_uuid(), p_company_id, p_project_id, 'area', 'Area',
           'MULTI', true, false, false, 3, 'BOTH'
     WHERE NOT EXISTS (
        SELECT 1 FROM classification_dimension
         WHERE company_id = p_company_id AND project_id = p_project_id AND key = 'area');

    PERFORM tcms_seed_project_audiences(p_company_id, p_project_id);

    -- The seven default execution statuses. `kind` is what lets reporting aggregate
    -- a project's custom statuses without knowing their names, and counts_as_pass
    -- is separate from kind because a project may add a "Passed with comment".
    -- Colours match the frontend design tokens deliberately: status colour is
    -- load-bearing data in a TCMS and is NOT brandable (§6u).
    FOR v_spec IN
        SELECT * FROM (VALUES
            ('Passed',   'PASSED',   '#2e7d5b', true,  true,  0),
            ('Failed',   'FAILED',   '#c0392b', true,  false, 1),
            ('Blocked',  'BLOCKED',  '#b7791f', true,  false, 2),
            ('Skipped',  'SKIPPED',  '#6b7280', true,  false, 3),
            ('Retest',   'RETEST',   '#7c5cbf', false, false, 4),
            ('Untested', 'UNTESTED', '#9ca3af', false, false, 5),
            ('WIP',      'WIP',      '#2563eb', false, false, 6)
        ) AS s(name, kind, color, is_final, counts_as_pass, position)
    LOOP
        INSERT INTO case_status
            (id, company_id, project_id, name, kind, color, is_final, counts_as_pass, position)
        SELECT gen_random_uuid(), p_company_id, p_project_id, v_spec.name, v_spec.kind,
               v_spec.color, v_spec.is_final, v_spec.counts_as_pass, v_spec.position
         WHERE NOT EXISTS (
            SELECT 1 FROM case_status
             WHERE company_id = p_company_id AND project_id = p_project_id AND name = v_spec.name);
    END LOOP;

    -- Every project gets a Default configuration so test_run.configuration_id can
    -- stay NOT NULL all the way through the rollup read models — suite_run_summary
    -- and plan_snapshot key on it, and a nullable PK column is not expressible.
    INSERT INTO configuration (id, company_id, project_id, name, attributes, is_default)
    SELECT gen_random_uuid(), p_company_id, p_project_id, 'Default', '{}'::jsonb, true
     WHERE NOT EXISTS (
        SELECT 1 FROM configuration WHERE project_id = p_project_id AND is_default);

    -- V18. One documentation space, for the same structural reason as the
    -- configuration above: doc_page.space_id is NOT NULL, so without this row the
    -- project cannot hold a page at all.
    --
    -- It is NOT the "inventing the client's structure" mistake that keeps a
    -- Default *suite* from being seeded here. A suite is a decision about how
    -- somebody's tests are organised and appears in their tree; the space is a
    -- container the API does not expose, has no name anybody reads, and holds
    -- every page whatever its shape. The tree the client actually organises is
    -- doc_page.parent_id, and this seeds none of that.
    INSERT INTO doc_space (id, company_id, project_id, name)
    SELECT gen_random_uuid(), p_company_id, p_project_id, 'Documentation'
     WHERE NOT EXISTS (
        SELECT 1 FROM doc_space WHERE project_id = p_project_id);

    -- V2. The per-project issue-key counter. Structural, like the configuration
    -- and the doc space above: without this row ProjectKeys.allocate matches
    -- nothing and the first issue in the project cannot be numbered. Its absence
    -- is an EMPTY RESULT rather than an error — an UPDATE ... RETURNING that
    -- matches no row is not a failure — which is exactly why the row is created
    -- here, once, rather than repaired by an INSERT ... ON CONFLICT on the hot
    -- path of every issue creation forever.
    INSERT INTO project_key_sequence (company_id, project_id, next_value)
    VALUES (p_company_id, p_project_id, 1)
    ON CONFLICT (company_id, project_id) DO NOTHING;

    -- V22. THE WORKFLOW — SIX STATUSES (plan 037, spec "Reference and seed data"), replacing
    -- V13's eleven.
    --
    --   New → Refining → To do → Working → In review → Done
    --
    -- New and Refining are the refinement board's first two columns and carry no role: the
    -- mover and automation bind to a ROLE, never to a name, so a Manager may rename any of
    -- the four that have one. Blocked is no status any more: it is a mark on the issue
    -- (issue.blocked_at), so a blocked card keeps its place in the flow.
    --
    -- Idempotent per NAME, like V13's: an existing project keeps its own workflow and this
    -- only inserts a name it does not hold.
    FOR v_spec IN
        SELECT * FROM (VALUES
            ('New',       'NOT_STARTED', 0, NULL),
            ('Refining',  'NOT_STARTED', 1, NULL),
            ('To do',     'NOT_STARTED', 2, 'TO_DO'),
            ('Working',   'IN_PROGRESS', 3, 'WORKING'),
            ('In review', 'IN_PROGRESS', 4, 'IN_REVIEW'),
            ('Done',      'DONE',        5, 'DONE')
        ) AS s(name, kind, position, role)
    LOOP
        INSERT INTO issue_status (id, company_id, project_id, name, kind, "position", role)
        SELECT gen_random_uuid(), p_company_id, p_project_id, v_spec.name, v_spec.kind, v_spec.position,
               CASE WHEN v_spec.role IS NOT NULL AND NOT EXISTS (
                        SELECT 1 FROM issue_status
                         WHERE company_id = p_company_id AND project_id = p_project_id AND role = v_spec.role)
                    THEN v_spec.role END
         WHERE NOT EXISTS (
            SELECT 1 FROM issue_status
             WHERE company_id = p_company_id AND project_id = p_project_id AND name = v_spec.name);
    END LOOP;

    -- EVERY MOVE BETWEEN TWO DIFFERENT STATUSES — THIRTY (6 × 5). Still an allow-list, so a
    -- Manager can remove a move; the seed simply starts with all of them, a small team's
    -- Kanban. A pair is inserted only when the project does not hold it, so a re-run keeps a
    -- Manager's choices among the pairs that exist and restores none that were removed only
    -- for a status that is itself gone.
    FOR v_spec IN
        SELECT f.id AS from_id, t.id AS to_id
          FROM issue_status f
          JOIN issue_status t
            ON t.company_id = f.company_id AND t.project_id = f.project_id AND t.id <> f.id
         WHERE f.company_id = p_company_id AND f.project_id = p_project_id
           AND f.name IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done')
           AND t.name IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done')
    LOOP
        INSERT INTO issue_transition (company_id, project_id, from_status_id, to_status_id)
        SELECT p_company_id, p_project_id, v_spec.from_id, v_spec.to_id
         WHERE NOT EXISTS (
            SELECT 1 FROM issue_transition
             WHERE from_status_id = v_spec.from_id AND to_status_id = v_spec.to_id);
    END LOOP;

    -- SIX TYPES ACROSS THREE LEVELS, and note that TWO of them are named for a
    -- task.
    --
    -- D29: the depth rule stands — a TASK-level issue needs a story-level parent —
    -- but the catalogue seeds a STORY-level type called Task, so a solo or
    -- internal project never needs an Epic and a Story before "a thing to do".
    -- D12 amended: migrated work_item rows become the STORY-level one, so a user
    -- who typed "task" still sees "task". Orphan TASK-level issues stay refused.
    --
    -- settings-general.html lists FIVE — Epic, Story, Task, Bug, Spike — and
    -- story.html calls a story's children "Sub-tasks" while issue-new.html offers
    -- "Add sub-task". Those cannot both be true with one Task type once D29 puts
    -- Task at STORY level, so there are six rows and two of them render as `T`.
    -- RECORDED AS A DISAGREEMENT WITH THE MOCKUP, resolved in the direction the
    -- depth rule requires; the settings screen lists all six.
    --
    -- Spike is counts_toward_completion = false (D8). Epic is false because an
    -- epic is what completion is computed FOR, never a member of the count.
    --
    -- V22: Epic and Story needs_refinement — they start on the refinement board.
    FOR v_spec IN
        SELECT * FROM (VALUES
            ('Epic',     'EPIC',  false, 'E', 0, true,  false),
            ('Story',    'STORY', true,  'S', 1, true,  false),
            ('Task',     'STORY', true,  'T', 2, false, false),
            ('Bug',      'STORY', true,  'B', 3, false, true),
            ('Spike',    'STORY', false, '?', 4, false, false),
            ('Sub-task', 'TASK',  true,  'T', 5, false, false)
        ) AS s(name, level, counts, icon, position, needs_refinement, is_defect)
    LOOP
        INSERT INTO issue_type
            (id, company_id, project_id, name, level, counts_toward_completion, icon_code, "position", needs_refinement,
             is_defect)
        SELECT gen_random_uuid(), p_company_id, p_project_id, v_spec.name, v_spec.level,
               v_spec.counts, v_spec.icon, v_spec.position, v_spec.needs_refinement, v_spec.is_defect
         WHERE NOT EXISTS (
            SELECT 1 FROM issue_type
             WHERE company_id = p_company_id AND project_id = p_project_id AND name = v_spec.name);
    END LOOP;

    -- V22. TWO BOARDS OVER ONE WORKFLOW, replacing V13's PM, Dev and QA boards.
    --
    --   Board        BUILDING     To do · Working · In review · In release (the Done status)
    --   Refinement   REFINEMENT   New · Refining · Ready (the To do status)
    --
    -- The first status of a column's `statuses` list is its default_status_id — what a drop
    -- into it means. "In release" is a Done column called for what a card there is: Done work
    -- is in its stack's open release (plan 037 D11); the board shows the release groups for
    -- whichever column claims the DONE-role status, whatever it is called. "Ready" hands a
    -- refined story to the building board: it is the same To do status.
    --
    -- Guarded by NOT EXISTS on `board`, as V13's was: an existing project keeps the boards it
    -- has, and the conversion below deletes them first when it wants these.
    IF NOT EXISTS (SELECT 1 FROM board
                    WHERE company_id = p_company_id AND project_id = p_project_id) THEN
        FOR v_board IN
            SELECT * FROM (VALUES
                ('Board', 'BUILDING', 0, '[
                    {"name": "To do",       "statuses": ["To do"]},
                    {"name": "Working",     "statuses": ["Working"]},
                    {"name": "In review",   "statuses": ["In review"]},
                    {"name": "In release",  "statuses": ["Done"]}
                 ]'::jsonb),
                ('Refinement', 'REFINEMENT', 1, '[
                    {"name": "New",         "statuses": ["New"]},
                    {"name": "Refining",    "statuses": ["Refining"]},
                    {"name": "Ready",       "statuses": ["To do"]}
                 ]'::jsonb)
            ) AS b(name, kind, pos, columns)
        LOOP
            v_board_id := gen_random_uuid();
            INSERT INTO board (id, company_id, project_id, name, swimlane_by, "position", kind)
            VALUES (v_board_id, p_company_id, p_project_id, v_board.name, 'NONE', v_board.pos, v_board.kind);

            FOR v_col IN
                SELECT value AS spec, ordinality - 1 AS pos
                  FROM jsonb_array_elements(v_board.columns) WITH ORDINALITY
            LOOP
                v_column_id := gen_random_uuid();
                INSERT INTO board_column
                    (id, company_id, board_id, name, "position", wip_limit, default_status_id)
                SELECT v_column_id, p_company_id, v_board_id, v_col.spec ->> 'name',
                       v_col.pos, NULL, s.id
                  FROM issue_status s
                 WHERE s.company_id = p_company_id AND s.project_id = p_project_id
                   AND s.name = (v_col.spec -> 'statuses' ->> 0);

                -- LOUD RATHER THAN DANGLING. The SELECT above matches nothing if the
                -- project renamed the status this column defaults to, and the claim
                -- INSERT below would then name a column_id no row has — a foreign key
                -- violation whose message names neither the board nor the status. The
                -- layout above is this file's own, so a miss is a typo in it.
                GET DIAGNOSTICS v_written = ROW_COUNT;
                IF v_written <> 1 THEN
                    RAISE EXCEPTION 'seeding % for project %: no status named % to default to',
                        v_board.name, p_project_id, (v_col.spec -> 'statuses' ->> 0);
                END IF;

                INSERT INTO board_column_status (company_id, board_id, column_id, status_id)
                SELECT p_company_id, v_board_id, v_column_id, s.id
                  FROM issue_status s
                 WHERE s.company_id = p_company_id AND s.project_id = p_project_id
                   AND s.name IN (
                        SELECT jsonb_array_elements_text(v_col.spec -> 'statuses'));
            END LOOP;
        END LOOP;
    END IF;

    -- V19. A NEW PROJECT STARTS WITH ONE STACK, "Main", AND ITS OPEN RELEASE 1.0.0
    -- (plan 036 D12). Structural like the configuration and the doc space above:
    -- every stack always has exactly one open release, so the two rows are made
    -- together or not at all, and a project that had the stack without the release
    -- would break the rule the moment somebody tried to target it.
    --
    -- Guarded by "the project has no stack row AT ALL", archived ones included, so a
    -- project whose Manager archived Main is not given a second one by a re-run of
    -- provision-company. A project whose Manager DELETED every stack does get Main
    -- back from such a re-run; that is the operator verb's idempotence and is the
    -- only path that calls this function on an existing project.
    --
    -- sort_key is ReleaseSortKey.Of("1.0.0") spelled out, because SQL cannot call it.
    IF NOT EXISTS (SELECT 1 FROM stack
                    WHERE company_id = p_company_id AND project_id = p_project_id) THEN
        v_stack_id := gen_random_uuid();
        INSERT INTO stack (id, company_id, project_id, name, "position")
        VALUES (v_stack_id, p_company_id, p_project_id, 'Main', 0);
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status)
        VALUES (gen_random_uuid(), p_company_id, p_project_id, v_stack_id,
                '1.0.0', '00001.00000.00000.1', 'OPEN');
    END IF;
END $$;
