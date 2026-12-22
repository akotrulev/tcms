-- =============================================================================
-- V27 — issues that ship together: which issue needs which (plan 042 B1)
--
-- Schema only, and additive: nothing could say this before, so there is nothing to back-fill. It depends on V1 and V3
-- alone, so the numbers it sits between do not matter to it.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE NEED
-- -----------------------------------------------------------------------------

CREATE TABLE issue_dependency (
    company_id     UUID        NOT NULL REFERENCES company(id),
    issue_id       UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    needs_issue_id UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by     UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    PRIMARY KEY (company_id, issue_id, needs_issue_id),
    CONSTRAINT ck_issue_dependency_not_itself CHECK (issue_id <> needs_issue_id)
);
COMMENT ON TABLE issue_dependency IS
    'One issue needing another (plan 042): a row is added or removed, never edited. A soft-deleted issue keeps its rows '
    'and the reads hide them.';
COMMENT ON COLUMN issue_dependency.issue_id IS
    'The issue that needs the other.';
COMMENT ON COLUMN issue_dependency.needs_issue_id IS
    'The issue it needs.';

-- The primary key answers what these issues need; this answers what needs them.
CREATE INDEX ix_issue_dependency_needs ON issue_dependency (company_id, needs_issue_id, issue_id);


-- -----------------------------------------------------------------------------
-- 2. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates.
ALTER TABLE issue_dependency ENABLE ROW LEVEL SECURITY;
ALTER TABLE issue_dependency FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON issue_dependency
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
