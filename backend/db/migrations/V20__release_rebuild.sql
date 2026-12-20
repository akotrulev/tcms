-- =============================================================================
-- V20 — every release is rebuilt as a stack's (plan 036 B1)
--
-- Data, then the constraints it makes true. V19 added release.stack_id nullable and
-- three CHECKs NOT VALID.
--
-- NO RELEASE IS CARRIED OVER (system plan 024 D5). A release used to belong to a
-- project and be PLANNED or RELEASED; it now belongs to a stack and is OPEN, CUT or
-- CLOSED, and no mapping between the two is honest: a RELEASED row has no cut, a
-- PLANNED one has no stack. Deleting them takes issue.release_id to NULL (ON DELETE
-- SET NULL) and test_run.release_id likewise; test runs keep their release_version
-- text, which is what CI matches on. An instance that kept data loses its releases,
-- by decision (plan 036 D7).
--
-- COMPANY BY COMPANY, because release, stack and every table here carry FORCE ROW
-- LEVEL SECURITY and the migrator holds no BYPASSRLS: one statement with
-- app.current_company unset matches ZERO rows and reports success. set_config's
-- third argument is transaction-local, and a migration runs in one transaction.
--
-- EVERY PROJECT GETS "Main" AND ITS OPEN RELEASE 1.0.0, the same two rows
-- tcms_seed_project_defaults gives a new project (plan 036 D12). sort_key is
-- ReleaseSortKey.Of("1.0.0") spelled out, because SQL cannot call it.
-- =============================================================================

DO $$
DECLARE
    v_company  UUID;
    v_project  UUID;
    v_stack    UUID;
    v_projects BIGINT;
    v_stacks   BIGINT;
    v_releases BIGINT;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V20 back-fill: app.current_company did not take for company %', v_company;
        END IF;

        DELETE FROM release WHERE company_id = v_company;
        -- issue_fact is a projection without a foreign key, so it does not follow the SET NULL
        -- on issue; its release columns are cleared here to say what issue now says.
        UPDATE issue_fact SET release_id = NULL, release_assigned_at = NULL
         WHERE company_id = v_company AND (release_id IS NOT NULL OR release_assigned_at IS NOT NULL);

        FOR v_project IN SELECT id FROM project WHERE company_id = v_company LOOP
            v_stack := gen_random_uuid();
            INSERT INTO stack (id, company_id, project_id, name, "position")
            VALUES (v_stack, v_company, v_project, 'Main', 0);
            INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status)
            VALUES (gen_random_uuid(), v_company, v_project, v_stack,
                    '1.0.0', '00001.00000.00000.1', 'OPEN');
        END LOOP;

        SELECT count(*) INTO v_projects FROM project WHERE company_id = v_company;
        SELECT count(*) INTO v_stacks   FROM stack   WHERE company_id = v_company;
        SELECT count(*) INTO v_releases FROM release WHERE company_id = v_company;
        IF v_stacks <> v_projects OR v_releases <> v_projects THEN
            RAISE EXCEPTION 'V20 back-fill: company % has % projects, % stacks and % releases',
                v_company, v_projects, v_stacks, v_releases;
        END IF;
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END
$$;

-- Every row now satisfies the three CHECKs V19 left NOT VALID, so they are validated
-- here, and stack_id can be NOT NULL.
ALTER TABLE release VALIDATE CONSTRAINT release_status_check;
ALTER TABLE release VALIDATE CONSTRAINT ck_release_cut_at;
ALTER TABLE release VALIDATE CONSTRAINT ck_release_closed_at;
ALTER TABLE release ALTER COLUMN stack_id SET NOT NULL;
