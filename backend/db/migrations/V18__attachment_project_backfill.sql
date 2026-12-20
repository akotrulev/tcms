-- =============================================================================
-- V18 — every attachment names its project (plan 035 B1)
--
-- Data, then the constraint it makes true. V17 added attachment.project_id.
--
-- COMPANY BY COMPANY, because attachment and every owner table carry FORCE ROW
-- LEVEL SECURITY and the migrator holds no BYPASSRLS: one UPDATE with
-- app.current_company unset matches ZERO rows and reports success. set_config's
-- third argument is transaction-local, and a migration runs in one transaction.
--
-- A ROW WHOSE OWNER IS GONE HAS NO PROJECT, and this script does not delete it:
-- it stops, naming the company and the count, and nothing of V18 is applied. No
-- operation of the application leaves such a row behind, so one is something an
-- operator has to look at.
-- =============================================================================

DO $$
DECLARE
    v_company UUID;
    v_missing BIGINT;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V18 back-fill: app.current_company did not take for company %', v_company;
        END IF;

        UPDATE attachment a SET project_id = c.project_id
          FROM test_case c
         WHERE a.company_id = v_company AND a.owner_type = 'CASE' AND c.id = a.owner_id;

        UPDATE attachment a SET project_id = e.project_id
          FROM test_execution e
         WHERE a.company_id = v_company AND a.owner_type = 'EXECUTION' AND e.id = a.owner_id;

        UPDATE attachment a SET project_id = e.project_id
          FROM step_result s
          JOIN test_execution e ON e.id = s.execution_id
         WHERE a.company_id = v_company AND a.owner_type = 'STEP_RESULT' AND s.id = a.owner_id;

        UPDATE attachment a SET project_id = p.project_id
          FROM doc_page p
         WHERE a.company_id = v_company AND a.owner_type = 'DOC_PAGE' AND p.id = a.owner_id;

        -- A PLAN-scoped artifact need not name a project (ck_artifact_scope): it is its plan's.
        UPDATE attachment a SET project_id = coalesce(r.project_id, t.project_id)
          FROM artifact r
          LEFT JOIN test_plan t ON t.id = r.plan_id
         WHERE a.company_id = v_company AND a.owner_type = 'ARTIFACT' AND r.id = a.owner_id;

        SELECT count(*) INTO v_missing
          FROM attachment WHERE company_id = v_company AND project_id IS NULL;
        IF v_missing <> 0 THEN
            RAISE EXCEPTION 'V18 back-fill: % attachment(s) of company % have no owner to take a project from',
                v_missing, v_company;
        END IF;
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END
$$;

ALTER TABLE attachment ALTER COLUMN project_id SET NOT NULL;

COMMENT ON COLUMN attachment.project_id IS
    'The project of the owner, set at insert and never changed: what the storage sums group by.';
COMMENT ON COLUMN attachment.owner_id IS
    'The owner of the kind owner_type names. For DRAFT it is the uploader''s user id, until a save '
    'claims the file for an issue or a comment.';
