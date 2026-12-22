-- =============================================================================
-- V25 — issue sorting: Area, Audience and an issue's four values (plan 040 B1)
-- =============================================================================
--
-- 1. classification_dimension.applies_to says whether a dimension classifies test cases,
--    issues or both.
-- 2. tcms_seed_project_audiences and tcms_seed_project_defaults (RESTATED WHOLE from V22's
--    body; only its dimension block differs).
-- 3. Existing projects: the Feature dimension becomes Area, its tree is flattened to path
--    names, and the Audience dimension is added. Per company under app.current_company:
--    every classification table has FORCE ROW LEVEL SECURITY, so without it each statement
--    matches ZERO rows and reports success.
-- 4. The issue's columns, and execution_fact.feature_ids renamed area_ids.

ALTER TABLE classification_dimension
    ADD COLUMN applies_to TEXT NOT NULL DEFAULT 'CASE'
        CONSTRAINT ck_classification_dimension_applies_to CHECK (applies_to IN ('CASE','ISSUE','BOTH'));
COMMENT ON COLUMN classification_dimension.applies_to IS
    'What the dimension classifies: CASE, ISSUE or BOTH (plan 040).';
COMMENT ON COLUMN classification_dimension.project_id IS
    'NULL = COMPANY-level dimension, shared across that company''s projects. Test Type / Level / Phase '
    'are seeded company-level and locked so reporting is comparable across a client''s projects; '
    'Area and Audience are per-project. Company-level rather than instance-level is the multi-company '
    'correction: each client gets its own COPY of the seeded vocabulary, because one client renaming '
    '"Compatibility" must not rename it for another. Cross-company reporting is a non-goal, so '
    'nothing is lost.';

-- -----------------------------------------------------------------------------
-- The seed
-- -----------------------------------------------------------------------------

-- The three audiences are written only together with their dimension: from then on the
-- values belong to the project, and a re-run must not bring back one a Manager renamed.
CREATE FUNCTION tcms_seed_project_audiences(p_company_id UUID, p_project_id UUID)
    RETURNS void
    LANGUAGE plpgsql AS $$
DECLARE
    v_dimension_id UUID := gen_random_uuid();
BEGIN
    PERFORM tcms_assert_company_context(p_company_id);

    IF EXISTS (SELECT 1 FROM classification_dimension
                WHERE company_id = p_company_id AND project_id = p_project_id AND key = 'audience') THEN
        RETURN;
    END IF;

    INSERT INTO classification_dimension
        (id, company_id, project_id, key, name, cardinality, controlled, hierarchical, locked, position, applies_to)
    VALUES (v_dimension_id, p_company_id, p_project_id, 'audience', 'Audience',
            'SINGLE', true, false, false, 4, 'ISSUE');

    INSERT INTO classification_value
        (id, company_id, dimension_id, parent_id, path, name, color, position)
    SELECT gen_random_uuid(), p_company_id, v_dimension_id, NULL,
           tcms_ltree_label(a.name)::ltree, a.name, NULL, a.position
      FROM (VALUES ('Customer facing', 0), ('Operator facing', 1), ('Internal', 2)) AS a(name, position);
END $$;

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
    'Everything a new project gets: the Area and Audience dimensions, the seven execution statuses, a Default '
    'configuration, a documentation space, the issue-key counter, the six-status workflow (New, '
    'Refining, To do, Working, In review, Done — four with a role) with its thirty moves, the six '
    'types (Epic and Story needing refinement), two boards — Board and Refinement — and (V19) one '
    'stack, Main, with its open release 1.0.0. Called by every creation path, so a path added later '
    'gets all of it without its author remembering. Idempotent per name, and the board and stack '
    'blocks are guarded by NOT EXISTS, so an existing project keeps what it has.';

-- -----------------------------------------------------------------------------
-- Existing projects
-- -----------------------------------------------------------------------------

DO $$
DECLARE
    v_company UUID;
    v_project UUID;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V25 conversion: app.current_company did not take for company %', v_company;
        END IF;

        UPDATE classification_dimension
           SET key = 'area', name = 'Area', hierarchical = false, applies_to = 'BOTH'
         WHERE company_id = v_company AND project_id IS NOT NULL AND key = 'feature';

        -- One UPDATE: every full path is read from the tree before any parent is cleared.
        -- Ids stay, so a case keeps its classification.
        WITH RECURSIVE tree AS (
            SELECT v.id, v.name AS full_name
              FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE v.company_id = v_company AND d.key = 'area' AND v.parent_id IS NULL
            UNION ALL
            SELECT child.id, tree.full_name || ' › ' || child.name
              FROM classification_value child
              JOIN tree ON child.parent_id = tree.id
        )
        UPDATE classification_value v
           SET name = tree.full_name,
               parent_id = NULL,
               path = subpath(v.path, nlevel(v.path) - 1, 1)
          FROM tree
         WHERE v.id = tree.id AND v.parent_id IS NOT NULL;

        FOR v_project IN SELECT id FROM project WHERE company_id = v_company LOOP
            PERFORM tcms_seed_project_audiences(v_company, v_project);
        END LOOP;
    END LOOP;

    PERFORM set_config('app.current_company', '', true);
END $$;

-- -----------------------------------------------------------------------------
-- The issue's values
-- -----------------------------------------------------------------------------

ALTER TABLE issue
    ADD COLUMN area_id UUID REFERENCES classification_value(id) ON DELETE RESTRICT,
    ADD COLUMN audience_id UUID REFERENCES classification_value(id) ON DELETE RESTRICT,
    ADD COLUMN summary TEXT CONSTRAINT ck_issue_summary_length CHECK (char_length(summary) <= 200),
    ADD COLUMN proposed_area TEXT CONSTRAINT ck_issue_proposed_area_length CHECK (char_length(proposed_area) <= 100),
    ADD COLUMN area_confirmed BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN audience_confirmed BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN stack_confirmed BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN summary_confirmed BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN sort_requested_at TIMESTAMPTZ,
    ADD COLUMN sort_attempts SMALLINT NOT NULL DEFAULT 0;

COMMENT ON COLUMN issue.summary IS
    'One plain line saying what changes, written by sorting or by hand (plan 040).';
COMMENT ON COLUMN issue.proposed_area IS
    'A name sorting offers that is not yet in the Area list. Not an entity: a Manager accepts or dismisses the name.';
COMMENT ON COLUMN issue.area_confirmed IS
    'A signed-in person set or confirmed the value, an empty one included; sorting never changes it then. '
    'The same holds for audience_confirmed, stack_confirmed and summary_confirmed.';
COMMENT ON COLUMN issue.sort_requested_at IS
    'Set while the issue waits to be sorted; also the revision an apply echoes.';
COMMENT ON COLUMN issue.sort_attempts IS
    'Runs that took the issue without answering; reset by a new request.';

CREATE INDEX ix_issue_sort_queue ON issue (company_id, project_id, sort_requested_at)
    WHERE sort_requested_at IS NOT NULL;
CREATE INDEX ix_issue_proposed_area ON issue (company_id, project_id, lower(proposed_area))
    WHERE proposed_area IS NOT NULL;

ALTER TABLE execution_fact RENAME COLUMN feature_ids TO area_ids;
ALTER INDEX execution_fact_feature_idx RENAME TO execution_fact_area_idx;
