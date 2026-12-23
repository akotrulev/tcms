-- =============================================================================
-- V42 — test cases for an issue: a suggested existing case, and the issue a proposed one is for (plan 047 B1)
--
-- Additive: links made by hand stay as they are, so there is nothing to back-fill. It was written as V32 and moved past
-- V41 (plan 045) when plan 047 was integrated.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE SUGGESTION
-- -----------------------------------------------------------------------------

CREATE TABLE issue_case_suggestion (
    id               UUID        PRIMARY KEY,
    company_id       UUID        NOT NULL REFERENCES company(id),
    project_id       UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    issue_id         UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    case_id          UUID        NOT NULL,
    reason           TEXT        NOT NULL,
    status           TEXT        NOT NULL DEFAULT 'PENDING',
    created_at       TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by       UUID        NOT NULL REFERENCES app_user(id),
    created_token_id UUID        REFERENCES api_token(id) ON DELETE SET NULL,
    decided_at       TIMESTAMPTZ,
    decided_by       UUID        REFERENCES app_user(id),
    CONSTRAINT uq_issue_case_suggestion UNIQUE (company_id, issue_id, case_id),
    CONSTRAINT ck_issue_case_suggestion_reason_length CHECK (char_length(reason) BETWEEN 1 AND 500),
    CONSTRAINT ck_issue_case_suggestion_status CHECK (status IN ('PENDING', 'ACCEPTED', 'REJECTED')),
    CONSTRAINT ck_issue_case_suggestion_decided CHECK (
        (status = 'PENDING' AND decided_at IS NULL AND decided_by IS NULL)
        OR (status <> 'PENDING' AND decided_at IS NOT NULL AND decided_by IS NOT NULL))
);
COMMENT ON TABLE issue_case_suggestion IS
    'An existing test case put forward for an issue (plan 047), decided once. A rejected row stays: it is why the case is '
    'not suggested for that issue again.';
COMMENT ON COLUMN issue_case_suggestion.case_id IS
    'The suggested test case. No foreign key, as issue_link.target_id has none: a deleted case leaves the row, and the '
    'reads hide it.';
COMMENT ON COLUMN issue_case_suggestion.reason IS
    'Which behaviour of the issue the case checks.';
COMMENT ON COLUMN issue_case_suggestion.created_by IS
    'Who the suggestion was filed as; the owner of the token when one filed it.';
COMMENT ON COLUMN issue_case_suggestion.created_token_id IS
    'Which credential filed it, or NULL for a signed-in person. Revoking a token keeps what it filed.';


-- -----------------------------------------------------------------------------
-- 2. A PROPOSED CASE NAMES ITS ISSUE
-- -----------------------------------------------------------------------------

ALTER TABLE ai_proposal
    ADD COLUMN issue_id UUID REFERENCES issue(id) ON DELETE SET NULL,
    ADD COLUMN reason   TEXT CONSTRAINT ck_ai_proposal_reason_length CHECK (char_length(reason) <= 500);
COMMENT ON COLUMN ai_proposal.issue_id IS
    'The issue the case is proposed for (plan 047), or NULL. Accepting links the case to it.';
COMMENT ON COLUMN ai_proposal.reason IS
    'Why the case is proposed, or NULL.';
CREATE INDEX ix_ai_proposal_issue ON ai_proposal (company_id, issue_id, status)
    WHERE issue_id IS NOT NULL;

-- Since plan 047 (its D29) every verdict's own card move writes release_check.moved_at, not a FAIL's alone as V38 says.
COMMENT ON COLUMN release_check.moved_at IS
    'The issue.status_entered_at a verdict gave the issue when it moved its card (pass, fail, clear or not tested), or '
    'NULL where it moved none. A FAIL''s move is told apart by result = ''FAIL''. A move to Done that a verdict made '
    'cuts no test result off (plan 047).';


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates, and a table-level grant
-- covers a column added later. ai_proposal carries its own policy already.
ALTER TABLE issue_case_suggestion ENABLE ROW LEVEL SECURITY;
ALTER TABLE issue_case_suggestion FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON issue_case_suggestion
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
