-- =============================================================================
-- V19 — stacks, and a release that is Open, Cut or Closed (plan 036 B1)
--
-- Schema only. V20 deletes every release and makes release.stack_id NOT NULL
-- (plan 036 D7), because DDL and data are separate files.
--
-- A STACK IS A PROJECT'S BACKEND, FRONTEND OR MOBILE, and each active stack always
-- has exactly one OPEN release. The database holds the "at most one" half of that
-- (uq_release_open_per_stack); "at least one" is a service rule (the open release
-- is made in the same transaction as the stack), because no constraint can say
-- "a row must exist".
--
-- release.stack_id is NULLABLE HERE and the three new CHECKs on release are NOT
-- VALID, for one reason: an instance that kept data has PLANNED and RELEASED rows
-- that satisfy none of them. V20 deletes those rows, validates the CHECKs and
-- sets NOT NULL. A NOT VALID CHECK is enforced on every insert and update from
-- the moment it exists, so nothing written between the two files escapes it.
--
-- THE VERSION IS V19: V17 and V18 are plan 035's (system plan D19, D28) and the
-- directory was re-read on 2026-12-20 and held V1..V18.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE STACK
-- -----------------------------------------------------------------------------

CREATE TABLE stack (
    id           UUID        PRIMARY KEY,
    company_id   UUID        NOT NULL REFERENCES company(id),
    -- CASCADE: a stack lives and dies inside one project. Deleting a stack that
    -- ever carried an issue is refused by issue.stack_id RESTRICT below, but a
    -- project's own deletion takes its empty and its used stacks together.
    project_id   UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    name         TEXT        NOT NULL,
    "position"   INTEGER     NOT NULL,
    -- NULL = active. Archiving is the only way to retire a stack that has history,
    -- and a state of its own rather than is_active beside a second flag.
    archived_at  TIMESTAMPTZ,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by   UUID,
    updated_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_by   UUID,
    lock_version BIGINT      NOT NULL DEFAULT 0,
    CONSTRAINT ck_stack_name_length CHECK (char_length(name) BETWEEN 1 AND 40)
);
COMMENT ON TABLE stack IS
    'A named part of a project that ships on its own cadence — Backend, Frontend, Mobile (plan 036). '
    'A project''s releases belong to a stack, an issue carries at most one, and a repository may name '
    'one. Name 1 to 40 characters, unique per project in any case. Not a feature area: that is the '
    'classification dimension, and a stack is what gets versioned and released.';
COMMENT ON COLUMN stack."position" IS
    'Order in the project, from 0. Rewritten as a whole by the reorder operation, so it is never '
    'unique: two rows may tie mid-write and name breaks the tie, issue.rank''s reasoning.';
COMMENT ON COLUMN stack.archived_at IS
    'NULL while the stack is active. An archived stack has no open release, cannot be set on an issue '
    'and is kept because issues and releases of it still exist; unarchiving opens a release again.';

-- lower(name) so "backend" and "Backend" are one stack. company_id leads every index
-- (the RLS predicate is on it, and SchemaConventionTests checks it).
CREATE UNIQUE INDEX uq_stack_name ON stack (company_id, project_id, lower(name));
CREATE INDEX ix_stack_project ON stack (company_id, project_id, "position");


-- -----------------------------------------------------------------------------
-- 2. THE RELEASE: A STACK'S, AND OPEN, CUT OR CLOSED
-- -----------------------------------------------------------------------------

-- CASCADE: a release is one stack's. Deleting a stack is refused once an issue has
-- carried it, and a stack nothing ever carried has at most its empty open release.
ALTER TABLE release ADD COLUMN stack_id UUID REFERENCES stack(id) ON DELETE CASCADE;

-- V6 left the status CHECK inline, so Postgres named it release_status_check; the CHECK on
-- released_at was named there. Dropping the column would drop the second, but a drop that
-- names it fails loudly if it is ever not there.
ALTER TABLE release DROP CONSTRAINT release_status_check;
ALTER TABLE release DROP CONSTRAINT release_released_at_matches_status;
ALTER TABLE release DROP COLUMN released_at;
ALTER TABLE release ALTER COLUMN status SET DEFAULT 'OPEN';
ALTER TABLE release ADD COLUMN cut_at TIMESTAMPTZ;
ALTER TABLE release ADD COLUMN closed_at TIMESTAMPTZ;

ALTER TABLE release ADD CONSTRAINT release_status_check
    CHECK (status IN ('OPEN','CUT','CLOSED')) NOT VALID;
ALTER TABLE release ADD CONSTRAINT ck_release_cut_at
    CHECK ((status = 'OPEN') = (cut_at IS NULL)) NOT VALID;
ALTER TABLE release ADD CONSTRAINT ck_release_closed_at
    CHECK ((status = 'CLOSED') = (closed_at IS NOT NULL)) NOT VALID;

COMMENT ON COLUMN release.status IS
    'OPEN, CUT or CLOSED, one way. A stack has at most one OPEN release: it takes edits and issues '
    'being targeted or moved in. CUT freezes the release and awaits its tests; CLOSED is shipped. '
    'Replaces PLANNED and RELEASED (plan 036).';
COMMENT ON COLUMN release.stack_id IS
    'The stack this release belongs to. Nullable only between V19 and V20; V20 makes it NOT NULL once '
    'every old release is deleted (system plan 024 D5). Version uniqueness and the one-open-release '
    'rule are both per stack.';
COMMENT ON COLUMN release.cut_at IS
    'When the release left OPEN. Set exactly when status is not OPEN, so a CUT or CLOSED row always '
    'says when it was frozen.';
COMMENT ON COLUMN release.closed_at IS
    'When the release was closed. Set exactly when status is CLOSED. Replaces the old '
    'released column, which was the same moment under a name that said nothing about the cut.';

-- A version is unique within its stack, in any case: two stacks may both ship 1.0.0.
DROP INDEX uq_release_version;
CREATE UNIQUE INDEX uq_release_stack_version ON release (company_id, stack_id, lower(version));
-- The "exactly one" half the database can hold. The other half, "at least one", is made
-- true by the service creating the open release with its stack.
CREATE UNIQUE INDEX uq_release_open_per_stack ON release (company_id, stack_id) WHERE status = 'OPEN';


-- -----------------------------------------------------------------------------
-- 3. WHAT POINTS AT A STACK
-- -----------------------------------------------------------------------------

-- RESTRICT, not SET NULL: that an issue once carried a stack is the history that
-- makes a stack undeletable (stack-has-history), and SET NULL would erase it.
ALTER TABLE issue ADD COLUMN stack_id UUID REFERENCES stack(id) ON DELETE RESTRICT;
CREATE INDEX ix_issue_stack ON issue (company_id, project_id, stack_id);
ALTER TABLE issue ADD COLUMN release_included_at TIMESTAMPTZ;
-- A moment of inclusion without a release is meaningless, and release_id is SET NULL when
-- its release is deleted. No release holding an included issue is ever deleted: a stack with
-- an issue in it is archived, never deleted, and a CUT or CLOSED release is never deleted.
ALTER TABLE issue ADD CONSTRAINT ck_issue_release_included
    CHECK (release_included_at IS NULL OR release_id IS NOT NULL);

COMMENT ON COLUMN issue.stack_id IS
    'The stack this issue is worked in, or NULL. Epics carry none (they span stacks). RESTRICT on '
    'delete: once an issue, deleted or not, has carried a stack, the stack cannot be deleted.';
COMMENT ON COLUMN issue.release_included_at IS
    'NULL with a release_id means the issue TARGETS that release; set means its work is IN the '
    'release. Readiness and burn-up count both as scope and only the second as done.';

ALTER TABLE issue_fact ADD COLUMN stack_id UUID;
ALTER TABLE issue_fact ADD COLUMN release_included_at TIMESTAMPTZ;
COMMENT ON COLUMN issue_fact.stack_id IS
    'issue.stack_id, projected by IssueFactProjection, the one writer.';
COMMENT ON COLUMN issue_fact.release_included_at IS
    'issue.release_included_at, projected by IssueFactProjection: the done half of the counted set.';

-- SET NULL: a repository outlives the stack it was filed under, and loses only the filing.
ALTER TABLE project_repository ADD COLUMN stack_id UUID REFERENCES stack(id) ON DELETE SET NULL;
CREATE INDEX ix_project_repository_stack ON project_repository (company_id, stack_id);
COMMENT ON COLUMN project_repository.stack_id IS
    'The stack this repository builds, or NULL. Informational: it tells a developer or an assistant '
    'which stack''s release a change in this repository belongs to.';

ALTER TABLE test_run ADD COLUMN release_stack TEXT;
COMMENT ON COLUMN test_run.release_stack IS
    'The stack name CI posted with release_version, kept as text like release_version: CI passes a '
    'string. NULL when CI named only a version, which matches a release when exactly one stack has it.';


-- -----------------------------------------------------------------------------
-- 4. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK, because
-- SchemaConventionTests compares it and fails on a divergent or an explicit one.
-- FORCE so the policy applies to tcms_owner too. issue, release, issue_fact,
-- project_repository and test_run carry their own already.
--
-- NO GRANT: ALTER DEFAULT PRIVILEGES FOR ROLE tcms_owner (deploy/postgres/initdb/
-- 10-tcms-roles.sql) gives tcms_app its rights on every table this role creates.
DO $$
DECLARE
    t         TEXT;
    protected TEXT[] := ARRAY['stack'];
BEGIN
    FOREACH t IN ARRAY protected LOOP
        IF NOT EXISTS (SELECT 1 FROM information_schema.tables
                        WHERE table_schema = current_schema() AND table_name = t) THEN
            RAISE EXCEPTION 'the RLS list names a table that does not exist: %', t;
        END IF;
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t);
        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', t);
        EXECUTE format(
            'CREATE POLICY company_isolation ON %I USING '
            '(company_id = nullif(current_setting(''app.current_company'', true), '''')::uuid)', t);
    END LOOP;

    IF array_length(protected, 1) <> 1 THEN
        RAISE EXCEPTION 'expected 1 new company-isolated table, found %', array_length(protected, 1);
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- 5. tcms_seed_project_defaults, RESTATED WHOLE
-- -----------------------------------------------------------------------------
--
-- CREATE OR REPLACE replaces the BODY, so a block left out of this copy would silently
-- stop being seeded. This is V13's definition, the latest in the directory (V14 to V18
-- do not touch it), with one block added at the end: the "Main" stack and its OPEN
-- release 1.0.0.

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

    -- Feature is the one PROJECT-scoped dimension, and the only hierarchical and
    -- unlocked one: two client products have different feature trees, and the
    -- tree is meant to be edited (plan §6d). Seeded empty — inventing a client's
    -- feature taxonomy for them is how a controlled vocabulary gets worked around.
    INSERT INTO classification_dimension
        (id, company_id, project_id, key, name, cardinality, controlled, hierarchical, locked, position)
    SELECT gen_random_uuid(), p_company_id, p_project_id, 'feature', 'Feature',
           'MULTI', true, true, false, 3
     WHERE NOT EXISTS (
        SELECT 1 FROM classification_dimension
         WHERE company_id = p_company_id AND project_id = p_project_id AND key = 'feature');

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

    -- V13. The default workflow — ELEVEN STATUSES, NINE ON ONE LINE AND TWO OFF IT
    -- (021 §2.3), replacing V5's six.
    --
    --   New → Refining → Ready to develop → In progress → In review
    --       → Ready for test → In test → Ready to deploy → Done
    --   Rework    IN_PROGRESS, off the line: the tester's return path
    --   Blocked   IN_PROGRESS, off the line, and the project's blocking status
    --
    -- Ready to deploy sits between In test and Done because TESTED IS NOT SHIPPED
    -- (D-l): it is the tester's last word, and the move to Done is the deploy
    -- confirmation the PO makes — which is also the figure release readiness reads.
    --
    -- The kinds are V5's three and no more. Blocked is IN_PROGRESS for the reason
    -- V5 already gave and D-b restates: something blocked is started and not done,
    -- and a kind of its own would have to be given a meaning by every percentage in
    -- the product, which has none to give it.
    --
    -- Idempotent per NAME, like V5's and V3's. An existing project keeps its own
    -- workflow (D-l): this function only ever inserts a name the project does not
    -- already have, and the projects that have 'Blocked' already are the ones the
    -- back-fill at the foot of this file flags.
    FOR v_spec IN
        SELECT * FROM (VALUES
            ('New',              'NOT_STARTED', 0,  false),
            ('Refining',         'NOT_STARTED', 1,  false),
            ('Ready to develop', 'NOT_STARTED', 2,  false),
            ('In progress',      'IN_PROGRESS', 3,  false),
            ('In review',        'IN_PROGRESS', 4,  false),
            ('Ready for test',   'IN_PROGRESS', 5,  false),
            ('In test',          'IN_PROGRESS', 6,  false),
            ('Ready to deploy',  'IN_PROGRESS', 7,  false),
            ('Done',             'DONE',        8,  false),
            ('Rework',           'IN_PROGRESS', 9,  false),
            ('Blocked',          'IN_PROGRESS', 10, true)
        ) AS s(name, kind, position, blocking)
    LOOP
        INSERT INTO issue_status (id, company_id, project_id, name, kind, "position", blocking)
        SELECT gen_random_uuid(), p_company_id, p_project_id,
               v_spec.name, v_spec.kind, v_spec.position, v_spec.blocking
         WHERE NOT EXISTS (
            SELECT 1 FROM issue_status
             WHERE company_id = p_company_id AND project_id = p_project_id AND name = v_spec.name);
    END LOOP;

    -- THE LEGAL MOVES — TWENTY-ONE, AND STILL AN ALLOW-LIST: every pair not
    -- inserted here is refused.
    --
    --   8  along the line          position n → n + 1, for n = 0 .. 7
    --   3  into Rework             from In review, In test, Ready to deploy
    --   1  out of Rework           to In progress
    --   9  into Blocked            from every status that is neither DONE nor Blocked itself
    --
    -- TWENTY-ONE AND NOT THE TWENTY-TWO PLAN 021 COUNTS. The plan's tally reads
    -- "10 into Blocked" from §2.4's "into it from every non-done status", and there
    -- are ten non-done statuses — but one of them IS Blocked, and a self-pair is
    -- refused by ck_issue_transition_distinct and would mean nothing anyway. The
    -- RULE is what the plan states and this implements; only the arithmetic was off
    -- by the status counting itself as its own source.
    --
    -- OUT of Blocked is not a row. issue.blocked_from_status_id is the destination
    -- and TransitionService treats it as legal without a pair (D-c) — ten reverse
    -- pairs would make "back to where it was" indistinguishable from "to anywhere",
    -- which is the whole distinction the column buys.
    --
    -- OUT OF DONE IS NOT A ROW EITHER, AND THAT IS A CONSEQUENCE WORTH STATING
    -- RATHER THAN LEAVING TO BE DISCOVERED. The line runs one way, Rework is reached
    -- only from In review, In test and Ready to deploy, and Blocked is reached only
    -- from a non-DONE status — so in the SEEDED workflow Done is terminal and a
    -- finished issue cannot be reopened through the API at all. V5's six-status set
    -- allowed it (everything reached Backlog, so a mis-closed issue could be put
    -- back). 021 §2.3 enumerates the moves and lists none out of Done; this file
    -- implements what it enumerates. A project that wants a reopen adds the pair in
    -- Settings → Workflow, which already exists, and the decision to seed one is a
    -- product call rather than a thing this migration should make on its own.
    FOR v_spec IN
        SELECT f.id AS from_id, t.id AS to_id
          FROM issue_status f
          JOIN issue_status t
            ON t.company_id = f.company_id AND t.project_id = f.project_id AND t.id <> f.id
         WHERE f.company_id = p_company_id AND f.project_id = p_project_id
           AND (
                 (t."position" = f."position" + 1 AND f."position" <= 7)
              OR (t.name = 'Rework'  AND f.name IN ('In review', 'In test', 'Ready to deploy'))
              OR (f.name = 'Rework'  AND t.name = 'In progress')
              OR (t.name = 'Blocked' AND f.kind <> 'DONE' AND f.name <> 'Blocked')
           )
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
    FOR v_spec IN
        SELECT * FROM (VALUES
            ('Epic',     'EPIC',  false, 'E', 0),
            ('Story',    'STORY', true,  'S', 1),
            ('Task',     'STORY', true,  'T', 2),
            ('Bug',      'STORY', true,  'B', 3),
            ('Spike',    'STORY', false, '?', 4),
            ('Sub-task', 'TASK',  true,  'T', 5)
        ) AS s(name, level, counts, icon, position)
    LOOP
        INSERT INTO issue_type
            (id, company_id, project_id, name, level, counts_toward_completion, icon_code, "position")
        SELECT gen_random_uuid(), p_company_id, p_project_id, v_spec.name, v_spec.level,
               v_spec.counts, v_spec.icon, v_spec.position
         WHERE NOT EXISTS (
            SELECT 1 FROM issue_type
             WHERE company_id = p_company_id AND project_id = p_project_id AND name = v_spec.name);
    END LOOP;

    -- V13. THREE BOARDS OVER ONE WORKFLOW (021 §2.4), replacing V5's one Team
    -- board with one column per status.
    --
    -- A BOARD CLAIMS A SUBSET NOW (021 R7, D-e). V5's board showed the whole
    -- lifecycle because every status had to be claimed by every board; that rule
    -- is gone, so PM, Dev and QA each show the part of the line their reader works
    -- on and nothing else. The protection the rule gave — no card invisible
    -- everywhere — is a READ now, not a refusal: getBoardCoverage reports a status
    -- no board claims, and the three seeded here between them claim all eleven.
    --
    -- SHARED COLUMNS ARE THE HAND-OFFS, and that is the whole design: the same
    -- status is the last working column of one board and the first of the next, so
    -- a drag on one board IS the arrival on the other — no second action, nothing
    -- to notify. Ready to develop hands PM to Dev, Ready for test hands Dev to QA,
    -- Ready to deploy hands QA back to PM, Rework is QA's return path to Dev, and
    -- Blocked is the last column of all three because a blocked card is everyone's
    -- problem and should be visible wherever anyone looks.
    --
    -- Done is on the PM BOARD ONLY (D-l): shipping is the PO's call, so the board
    -- a developer or tester looks at does not fill with finished work.
    --
    -- The first status of a column's `statuses` list is that column's
    -- default_status_id — the status a drop into it MEANS — which is why the
    -- Dev board's In progress column lists In progress before Rework: dropping a
    -- card there means "somebody is working on it", never "it came back".
    --
    -- Guarded by NOT EXISTS on `board` like V5's single board was, and for the
    -- same reason: an existing project keeps the board it has (D-l), and re-running
    -- this function is how the create path and any later back-fill agree about what
    -- a seeded project contains.
    IF NOT EXISTS (SELECT 1 FROM board
                    WHERE company_id = p_company_id AND project_id = p_project_id) THEN
        FOR v_board IN
            SELECT * FROM (VALUES
                ('PM board', 0, '[
                    {"name": "New",              "statuses": ["New"]},
                    {"name": "Refining",         "statuses": ["Refining"]},
                    {"name": "Ready to develop", "statuses": ["Ready to develop"]},
                    {"name": "Ready to deploy",  "statuses": ["Ready to deploy"]},
                    {"name": "Done",             "statuses": ["Done"]},
                    {"name": "Blocked",          "statuses": ["Blocked"]}
                 ]'::jsonb),
                ('Dev board', 1, '[
                    {"name": "Ready to develop", "statuses": ["Ready to develop"]},
                    {"name": "In progress",      "statuses": ["In progress", "Rework"]},
                    {"name": "In review",        "statuses": ["In review"]},
                    {"name": "Ready for test",   "statuses": ["Ready for test"]},
                    {"name": "Blocked",          "statuses": ["Blocked"]}
                 ]'::jsonb),
                ('QA board', 2, '[
                    {"name": "Ready for test",   "statuses": ["Ready for test"]},
                    {"name": "In test",          "statuses": ["In test"]},
                    {"name": "Rework",           "statuses": ["Rework"]},
                    {"name": "Ready to deploy",  "statuses": ["Ready to deploy"]},
                    {"name": "Blocked",          "statuses": ["Blocked"]}
                 ]'::jsonb)
            ) AS b(name, pos, columns)
        LOOP
            v_board_id := gen_random_uuid();
            INSERT INTO board (id, company_id, project_id, name, swimlane_by, "position")
            VALUES (v_board_id, p_company_id, p_project_id, v_board.name, 'EPIC', v_board.pos);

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

COMMENT ON FUNCTION tcms_seed_project_defaults(UUID, UUID) IS
    'Everything a new project gets: the feature dimension, the seven execution statuses, a Default '
    'configuration, a documentation space, the issue-key counter, the eleven-status workflow with '
    'its twenty-one moves, the six types, three boards — PM, Dev and QA — and (V19) one stack, '
    'Main, with its open release 1.0.0. Called by every creation path, so a path added later gets '
    'all of it without its author remembering. Idempotent per name, and the board and stack blocks '
    'are guarded by NOT EXISTS, so an existing project keeps what it has.';
