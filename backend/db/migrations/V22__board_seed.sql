-- =============================================================================
-- V22 — the three-column board's seed, the conversion of every existing project, and
-- the removal of the blocking status (plan 037 B2)
--
-- Data and the drops; V21 added the columns this fills (plan 037 D7). Three parts:
--
--   1. tcms_seed_project_defaults RESTATED WHOLE from V19's body: six statuses with roles,
--      all thirty moves, needs_refinement on Epic and Story, boards "Board" and "Refinement".
--   2. Every existing project converted, company by company.
--   3. issue_status.blocking and issue.blocked_from_status_id dropped.
--
-- THE VERSION IS V22: the directory held V1..V21 on 2026-12-20.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. tcms_seed_project_defaults, RESTATED WHOLE
-- -----------------------------------------------------------------------------
--
-- CREATE OR REPLACE replaces the BODY, so a block left out of this copy would silently stop
-- being seeded. This is V19's definition, the latest in the directory (V20 and V21 do not
-- touch it); only the status, move, type and board blocks differ.
--
-- A role is given to a seeded status only when the project holds no status with that role yet:
-- re-running this on a project whose Manager renamed "To do" must not insert a second TO_DO
-- status and trip uq_issue_status_role.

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
            ('Epic',     'EPIC',  false, 'E', 0, true),
            ('Story',    'STORY', true,  'S', 1, true),
            ('Task',     'STORY', true,  'T', 2, false),
            ('Bug',      'STORY', true,  'B', 3, false),
            ('Spike',    'STORY', false, '?', 4, false),
            ('Sub-task', 'TASK',  true,  'T', 5, false)
        ) AS s(name, level, counts, icon, position, needs_refinement)
    LOOP
        INSERT INTO issue_type
            (id, company_id, project_id, name, level, counts_toward_completion, icon_code, "position", needs_refinement)
        SELECT gen_random_uuid(), p_company_id, p_project_id, v_spec.name, v_spec.level,
               v_spec.counts, v_spec.icon, v_spec.position, v_spec.needs_refinement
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

COMMENT ON FUNCTION tcms_seed_project_defaults(UUID, UUID) IS
    'Everything a new project gets: the feature dimension, the seven execution statuses, a Default '
    'configuration, a documentation space, the issue-key counter, the six-status workflow (New, '
    'Refining, To do, Working, In review, Done — four with a role) with its thirty moves, the six '
    'types (Epic and Story needing refinement), two boards — Board and Refinement — and (V19) one '
    'stack, Main, with its open release 1.0.0. Called by every creation path, so a path added later '
    'gets all of it without its author remembering. Idempotent per name, and the board and stack '
    'blocks are guarded by NOT EXISTS, so an existing project keeps what it has.';


-- -----------------------------------------------------------------------------
-- 2. EVERY EXISTING PROJECT, CONVERTED
-- -----------------------------------------------------------------------------
--
-- V13's and V15's loop, and the trap it names is the reason: issue, issue_status, issue_transition,
-- issue_fact, board and issue_type carry FORCE ROW LEVEL SECURITY and the migrator is tcms_owner,
-- which holds no BYPASSRLS, so one statement with app.current_company unset matches ZERO rows and
-- reports success. `company` carries no policy and can be walked; setting the GUC per company
-- makes that company's rows visible. set_config's third argument is transaction-local and DbUp
-- runs a script in one transaction, so the setting is gone when this file ends.
--
-- Per project, in this order:
--
--   a. delete every board (board_column.default_status_id references a status without cascade,
--      so the boards go before the statuses they point at);
--   b. the seed function: adds whichever of the six statuses the project lacks (To do and
--      Working, nearly always), the thirty moves, the types it lacks and the two boards;
--   c. the six names are made what the spec says: kind, position, role. A project's own New,
--      Refining, In review and Done are reused, so their ids, and everything pointing at them,
--      survive. A status that already carried one of the six names is reused whatever it was;
--   d. every issue is moved: In progress and Rework to Working; Ready to develop to To do; Ready
--      for test, In test and Ready to deploy to Done; the blocking status (by the flag, and by the
--      name Blocked, because a workflow save since V21 clears the flag — plan 037 D15) to Working
--      WITH THE MARK, blocked_at = status_entered_at, the reason "Blocked before the upgrade";
--      any other status by its kind (NOT_STARTED to To do, IN_PROGRESS to Working, DONE to Done).
--      `release_included_at` is never written: an issue sent to Done is in no release, one that
--      was already in one keeps it. done_at is filled from status_entered_at where a Done issue
--      has none, because a done-kind status with no done_at breaks cycle time;
--   e. issue_fact's status snapshot follows;
--   f. every status that is not one of the six goes (its moves cascade);
--   g. Epic and Story are flagged.
--
-- ASSERTED PER COMPANY, UNDER THE SAME CONTEXT: the GUC took; the issue count is the one it was
-- before; no issue is left in a status outside the six; each project has six statuses, two boards
-- and thirty moves. A global count taken before the loop would itself read zero under RLS.

DO $$
DECLARE
    v_company UUID;
    v_project UUID;
    v_before BIGINT;
    v_after BIGINT;
    v_stranded BIGINT;
    v_statuses INT;
    v_boards INT;
    v_moves INT;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V22 conversion: app.current_company did not take for company %', v_company;
        END IF;

        SELECT count(*) INTO v_before FROM issue WHERE company_id = v_company;

        FOR v_project IN SELECT id FROM project WHERE company_id = v_company LOOP
            DELETE FROM board WHERE company_id = v_company AND project_id = v_project;

            PERFORM tcms_seed_project_defaults(v_company, v_project);

            UPDATE issue_status s
               SET kind = d.kind, "position" = d.pos, role = d.role
              FROM (VALUES
                    ('New',       'NOT_STARTED', 0, NULL),
                    ('Refining',  'NOT_STARTED', 1, NULL),
                    ('To do',     'NOT_STARTED', 2, 'TO_DO'),
                    ('Working',   'IN_PROGRESS', 3, 'WORKING'),
                    ('In review', 'IN_PROGRESS', 4, 'IN_REVIEW'),
                    ('Done',      'DONE',        5, 'DONE')
                   ) AS d(name, kind, pos, role)
             WHERE s.company_id = v_company AND s.project_id = v_project AND s.name = d.name;

            WITH mapped AS (
                SELECT o.id AS old_id,
                       t.id AS new_id,
                       t.kind AS new_kind,
                       (o.blocking OR o.name = 'Blocked') AS blocked
                  FROM issue_status o
                  JOIN issue_status t
                    ON t.company_id = o.company_id AND t.project_id = o.project_id
                   AND t.name = CASE
                        WHEN o.blocking OR o.name = 'Blocked' THEN 'Working'
                        WHEN o.name IN ('In progress', 'Rework') THEN 'Working'
                        WHEN o.name = 'Ready to develop' THEN 'To do'
                        WHEN o.name IN ('Ready for test', 'In test', 'Ready to deploy') THEN 'Done'
                        WHEN o.kind = 'NOT_STARTED' THEN 'To do'
                        WHEN o.kind = 'IN_PROGRESS' THEN 'Working'
                        ELSE 'Done'
                       END
                 WHERE o.company_id = v_company AND o.project_id = v_project
                   AND o.name NOT IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done')
            )
            UPDATE issue i
               SET status_id = m.new_id,
                   blocked_at = CASE WHEN m.blocked THEN i.status_entered_at END,
                   blocked_reason = CASE WHEN m.blocked THEN 'Blocked before the upgrade' END,
                   done_at = CASE WHEN m.new_kind = 'DONE' THEN COALESCE(i.done_at, i.status_entered_at) ELSE i.done_at END
              FROM mapped m
             WHERE i.company_id = v_company AND i.project_id = v_project AND i.status_id = m.old_id;

            UPDATE issue_fact f
               SET status_name = s.name, status_kind = s.kind, done_at = i.done_at
              FROM issue i
              JOIN issue_status s ON s.id = i.status_id
             WHERE f.issue_id = i.id AND f.company_id = v_company AND i.company_id = v_company
               AND i.project_id = v_project
               AND (f.status_name <> s.name OR f.status_kind <> s.kind OR f.done_at IS DISTINCT FROM i.done_at);

            DELETE FROM issue_status
             WHERE company_id = v_company AND project_id = v_project
               AND name NOT IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done');

            UPDATE issue_type SET needs_refinement = true
             WHERE company_id = v_company AND project_id = v_project AND name IN ('Epic', 'Story');

            SELECT count(*) INTO v_statuses
              FROM issue_status WHERE company_id = v_company AND project_id = v_project;
            SELECT count(*) INTO v_boards
              FROM board WHERE company_id = v_company AND project_id = v_project;
            SELECT count(*) INTO v_moves
              FROM issue_transition WHERE company_id = v_company AND project_id = v_project;
            IF v_statuses <> 6 OR v_boards <> 2 OR v_moves <> 30 THEN
                RAISE EXCEPTION 'V22 conversion: project % of company % has % statuses, % boards and % moves (want 6, 2, 30)',
                    v_project, v_company, v_statuses, v_boards, v_moves;
            END IF;
        END LOOP;

        SELECT count(*) INTO v_after FROM issue WHERE company_id = v_company;
        IF v_after <> v_before THEN
            RAISE EXCEPTION 'V22 conversion: company % had % issues and has %', v_company, v_before, v_after;
        END IF;

        SELECT count(*) INTO v_stranded
          FROM issue i
          JOIN issue_status s ON s.id = i.status_id
         WHERE i.company_id = v_company
           AND s.name NOT IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done');
        IF v_stranded <> 0 THEN
            RAISE EXCEPTION 'V22 conversion: % issue(s) of company % are left in a status outside the six',
                v_stranded, v_company;
        END IF;
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END
$$;


-- -----------------------------------------------------------------------------
-- 3. THE BLOCKING STATUS, REMOVED
-- -----------------------------------------------------------------------------
--
-- Blocked is a mark (issue.blocked_at) and no status is "the one work waits in", so neither the
-- flag nor the remembered origin means anything. Dropping the column drops
-- uq_issue_status_one_blocking with it. The restated function above no longer names either.

DROP INDEX uq_issue_status_one_blocking;
ALTER TABLE issue_status DROP COLUMN blocking;
ALTER TABLE issue DROP COLUMN blocked_from_status_id;
