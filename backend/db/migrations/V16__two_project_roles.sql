-- =============================================================================
-- V16 — a project has a Manager and Members (plan 034 B1; system plan 024 F1)
--
-- Viewer, Test Engineer, Test Lead and Project Manager retire, and the 59 PROJECT
-- keys become 11: a key exists only where a role or a credential differs on it
-- (roles spec §A3, and §A8 for the old-to-new map).
--
-- NO GRANT IS CARRIED OVER (system plan 024 D5). Which of the two roles somebody
-- should now hold is a decision about a person, not something the old name says.
-- An instance that had grants is re-granted or re-seeded after this.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE RETIRED ROLES: THEIR GRANTS AND TOKENS, THEN THE ROLES
-- -----------------------------------------------------------------------------
--
-- Company by company, because role_assignment, api_token and invoice_line carry
-- FORCE ROW LEVEL SECURITY and the migrator holds no BYPASSRLS: one DELETE with
-- app.current_company unset removes ZERO rows, reports success, and leaves the
-- DELETE FROM role below to fail on their foreign keys.
--
-- TWO THINGS OUTLIVE A ROLE. An invoice line keeps its label and its money and
-- loses only role_id, the copy V12 says may go stale. A token that a result or an
-- audit row names cannot be deleted without losing who acted, so it is revoked and
-- parked on the CI credential's role, where it authenticates nobody.
DO $$
DECLARE
    v_company UUID;
    v_retired CONSTANT UUID[] := ARRAY[
        '10000000-0000-4000-8000-000000000003',   -- Test Lead
        '10000000-0000-4000-8000-000000000004',   -- Test Engineer
        '10000000-0000-4000-8000-000000000006',   -- Viewer
        '10000000-0000-4000-8000-000000000009'    -- Project Manager
    ]::UUID[];
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V16: app.current_company did not take for company %', v_company;
        END IF;

        DELETE FROM role_assignment WHERE company_id = v_company AND role_id = ANY (v_retired);

        UPDATE invoice_line SET role_id = NULL WHERE company_id = v_company AND role_id = ANY (v_retired);

        UPDATE api_token t
           SET role_id    = '10000000-0000-4000-8000-000000000005',
               revoked_at = COALESCE(t.revoked_at, now())
         WHERE t.company_id = v_company AND t.role_id = ANY (v_retired)
           AND (EXISTS (SELECT 1 FROM test_execution e WHERE e.executed_by_token = t.id)
                OR EXISTS (SELECT 1 FROM audit_event a WHERE a.actor_token_id = t.id));

        DELETE FROM api_token WHERE company_id = v_company AND role_id = ANY (v_retired);
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END
$$;

-- A rate card's rung for a retired role goes with the role (ON DELETE CASCADE):
-- it priced work by a role nobody holds any more.
DELETE FROM role_permission WHERE role_id IN (
    '10000000-0000-4000-8000-000000000003', '10000000-0000-4000-8000-000000000004',
    '10000000-0000-4000-8000-000000000006', '10000000-0000-4000-8000-000000000009');

DELETE FROM role WHERE id IN (
    '10000000-0000-4000-8000-000000000003', '10000000-0000-4000-8000-000000000004',
    '10000000-0000-4000-8000-000000000006', '10000000-0000-4000-8000-000000000009');


-- -----------------------------------------------------------------------------
-- 2. THE 51 RETIRED KEYS
-- -----------------------------------------------------------------------------
--
-- Every role's rows first, the surviving roles' included: permission is referenced
-- by role_permission. Listed rather than derived, because the catalogue has no
-- scope column to derive "PROJECT key" from, and COMPANY and SYSTEM keys stay.
CREATE TEMPORARY TABLE retired_permission (key TEXT PRIMARY KEY) ON COMMIT DROP;

INSERT INTO retired_permission (key) VALUES
    -- now project:read
    ('case:read'), ('issue:read'), ('board:read'),
    -- now result:submit
    ('run:create'), ('evidence:attach'),
    -- now issue:write
    ('issue:create'), ('issue:edit'), ('issue:comment'), ('defect:create'),
    -- now project:contribute
    ('case:edit'), ('case:delete'), ('case:comment'), ('case:review'), ('case:approve'),
    ('suite:manage'), ('suite:delete'), ('suite:review'), ('suite:approve'), ('library:manage'),
    ('plan:create'), ('plan:edit'), ('plan:delete'), ('plan:review'), ('plan:approve'),
    ('run:execute'), ('run:close'), ('result:amend'), ('evidence:delete'),
    ('report:view'), ('report:export'),
    ('doc:read'), ('doc:edit'), ('doc:review'), ('doc:publish'),
    ('artifact:read'), ('artifact:edit'), ('artifact:delete'),
    ('issue:delete'), ('issue:import'), ('board:rank'), ('release:read'), ('release:manage'),
    -- now project:settings
    ('integration:manage'), ('board:configure'), ('issue:workflow'),
    -- now release:cut
    ('release:publish'),
    -- now time:approve
    ('time:read'), ('time:edit'), ('staffing:read'), ('staffing:allocate'),
    -- read by nothing
    ('workitem:manage');

DELETE FROM role_permission WHERE permission_key IN (SELECT key FROM retired_permission);
DELETE FROM permission WHERE key IN (SELECT key FROM retired_permission);


-- -----------------------------------------------------------------------------
-- 3. THE THREE NEW KEYS, AND WHAT THE SURVIVORS NOW COVER
-- -----------------------------------------------------------------------------
INSERT INTO permission (key, area, description) VALUES
    ('issue:write',        'tracker',  'Create, edit, move and comment on issues; file defects'),
    ('project:contribute', 'project',  'Edit, review, approve and delete the project''s cases, suites, plans, documents and issues; run and report'),
    ('release:cut',        'releases', 'Cut a release');

-- The roles screen renders these sentences, and four kept keys now gate more than
-- the sentence they were seeded with says.
UPDATE permission SET description = 'See the project, its test cases, issues and board'
 WHERE key = 'project:read';
UPDATE permission SET description = 'Start runs, post results, attach evidence'
 WHERE key = 'result:submit';
UPDATE permission SET description = 'Change project settings, integrations, board columns and workflow'
 WHERE key = 'project:settings';
UPDATE permission SET description = 'Add, invite, promote and remove the project''s people; issue its CI credentials'
 WHERE key = 'project:members';
UPDATE permission SET description = 'See and edit everyone''s time, approve timesheets, allocate the project''s staffing'
 WHERE key = 'time:approve';


-- -----------------------------------------------------------------------------
-- 4. MANAGER AND MEMBER
-- -----------------------------------------------------------------------------
--
-- Fixed ids continuing the series, for V1's reason. That Manager goes to a person
-- on one project only is RoleGrantService's rule: a constraint would have to name
-- a role id, which the schema avoids.
INSERT INTO role (id, scope, name, description, built_in, assignable) VALUES
    ('10000000-0000-4000-8000-000000000012', 'PROJECT', 'Manager',
     'Runs the project: everything a Member does, plus its settings, its people and CI credentials, its audit '
     'trail, cutting releases and approving time. Given to a person, on one project.',
     true, true),
    ('10000000-0000-4000-8000-000000000013', 'PROJECT', 'Member',
     'Does the project''s work: cases, runs and results, issues, documents and their own time. Given to a person '
     'or a team, on one project or on every project of the company.',
     true, true);

-- The two ceilings were described against the retired roles.
UPDATE role SET description =
    'Non-human, carried by API tokens only: the ceiling for an AI assistant acting for the person who issued '
    'the token. A Member''s permissions exactly, and never more than that person holds.'
 WHERE id = '10000000-0000-4000-8000-000000000008';

UPDATE role SET description =
    'Non-human, the CI credential: see the project, add quarantine cases, post results and write issues. '
    'Deliberately small, because a leaked CI token is the realistic breach.'
 WHERE id = '10000000-0000-4000-8000-000000000005';


-- -----------------------------------------------------------------------------
-- 5. MANAGER, MEMBER AND THE TWO ADMINS
-- -----------------------------------------------------------------------------
INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000012', key
  FROM (VALUES
    ('project:read'), ('case:create'), ('result:submit'), ('issue:write'), ('project:contribute'), ('time:log'),
    ('project:settings'), ('project:members'), ('project:audit'), ('release:cut'), ('time:approve')
  ) AS granted(key);

INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000013', key
  FROM (VALUES
    ('project:read'), ('case:create'), ('result:submit'), ('issue:write'), ('project:contribute'), ('time:log')
  ) AS granted(key);

-- Company Admin holds every project key, which is Manager's set over every
-- project; derived so the two cannot disagree. It already holds eight of them.
INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000002', rp.permission_key
  FROM role_permission rp
 WHERE rp.role_id = '10000000-0000-4000-8000-000000000012'
ON CONFLICT DO NOTHING;

-- Instance Admin, derived from the catalogue as V1 and V2 derive it.
INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000001', key FROM permission
ON CONFLICT DO NOTHING;


-- -----------------------------------------------------------------------------
-- 6. AGENT IS MEMBER
-- -----------------------------------------------------------------------------
--
-- Replaced rather than topped up, and derived from Member's rows: an assistant does
-- Member work only, and a second hand-written list is a second thing to drift.
DELETE FROM role_permission WHERE role_id = '10000000-0000-4000-8000-000000000008';

INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000008', rp.permission_key
  FROM role_permission rp
 WHERE rp.role_id = '10000000-0000-4000-8000-000000000013';


-- -----------------------------------------------------------------------------
-- 7. AUTOMATION SERVICE: FOUR KEYS
-- -----------------------------------------------------------------------------
--
-- issue:write is what joined: a pipeline files and updates the issue for what it
-- found. The quarantine rule on case:create stays a rule in code.
DELETE FROM role_permission WHERE role_id = '10000000-0000-4000-8000-000000000005';

INSERT INTO role_permission (role_id, permission_key)
SELECT '10000000-0000-4000-8000-000000000005', key
  FROM (VALUES
    ('project:read'), ('case:create'), ('result:submit'), ('issue:write')
  ) AS granted(key);


-- -----------------------------------------------------------------------------
-- 8. ONE DIRECT GRANT PER PERSON OR TEAM PER PROJECT
-- -----------------------------------------------------------------------------
--
-- V1's two unique indexes include role_id, so one grantee could hold several roles
-- on a project. With two roles, where Manager contains Member, a second grant can
-- only hide which one applies. Company-wide grants (project_id NULL) are not
-- covered: there one grantee may hold a company role and Member together.
CREATE UNIQUE INDEX uq_role_assignment_project_user ON role_assignment (company_id, project_id, user_id)
    WHERE project_id IS NOT NULL AND user_id IS NOT NULL;
COMMENT ON INDEX uq_role_assignment_project_user IS
    'One direct grant per person per project: a change of role updates the row, it never adds a second.';

CREATE UNIQUE INDEX uq_role_assignment_project_team ON role_assignment (company_id, project_id, team_id)
    WHERE project_id IS NOT NULL AND team_id IS NOT NULL;
COMMENT ON INDEX uq_role_assignment_project_team IS
    'The same, for a team''s grant.';


-- -----------------------------------------------------------------------------
-- The two comments that listed the retired roles and keys
-- -----------------------------------------------------------------------------
COMMENT ON TABLE role IS
    'Seeded built-ins only, no custom roles: Instance Admin (SYSTEM); Company Admin, Company Member, Account '
    'Manager and Finance (COMPANY); Manager and Member (PROJECT), with Agent and Automation Service as the two '
    'ceilings a token carries. V16 retired the four project roles that came before Manager and Member. See '
    'docs/specs/2026-07-30-tcms-roles-permissions-naming.md, authoritative for the grants.';

COMMENT ON COLUMN api_token.role_id IS
    'A token carries a ROLE, never the full rights of the issuing user (plan §6b). A CI token holds Automation '
    'Service and nothing more: project:read, case:create restricted to the quarantine folder, result:submit and '
    'issue:write. A leaked one can post results, add quarantine stubs and write issues, and cannot edit or '
    'delete a real case, close a run or cut a release, or reach another company.';
