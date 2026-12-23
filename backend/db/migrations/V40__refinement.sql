-- =============================================================================
-- V40 — story refinement: a filed proposal and its items (plan 048 B1)
--
-- Schema only, and additive: nothing was proposed before this feature, so there is nothing to back-fill. It depends on
-- V1, V3 and V19, so the numbers it sits between do not matter to it.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE PROPOSAL
-- -----------------------------------------------------------------------------

CREATE TABLE refinement_proposal (
    id               UUID        PRIMARY KEY,
    company_id       UUID        NOT NULL REFERENCES company(id),
    project_id       UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    issue_id         UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    round            INTEGER     NOT NULL,
    summary          TEXT,
    questions        JSONB       NOT NULL DEFAULT '[]',
    created_at       TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by       UUID        NOT NULL REFERENCES app_user(id) ON DELETE RESTRICT,
    created_token_id UUID        REFERENCES api_token(id) ON DELETE SET NULL,
    CONSTRAINT uq_refinement_proposal_round UNIQUE (company_id, issue_id, round),
    CONSTRAINT ck_refinement_proposal_round CHECK (round >= 1),
    CONSTRAINT ck_refinement_proposal_summary_length CHECK (char_length(summary) <= 1000),
    CONSTRAINT ck_refinement_proposal_questions CHECK (
        CASE WHEN jsonb_typeof(questions) = 'array' THEN jsonb_array_length(questions) <= 10 ELSE false END)
);
COMMENT ON TABLE refinement_proposal IS
    'One filing of proposed criteria and tasks for one issue (plan 048). A row is added, never edited: a later round follows it.';
COMMENT ON COLUMN refinement_proposal.issue_id IS
    'The issue being refined.';
COMMENT ON COLUMN refinement_proposal.round IS
    'Which filing for this issue this is, from 1.';
COMMENT ON COLUMN refinement_proposal.questions IS
    'The open questions, an array of strings.';
COMMENT ON COLUMN refinement_proposal.created_token_id IS
    'The token that filed it, or NULL for a signed-in person or a token since deleted.';


-- -----------------------------------------------------------------------------
-- 2. THE ITEM
-- -----------------------------------------------------------------------------

CREATE TABLE refinement_item (
    id               UUID        PRIMARY KEY,
    company_id       UUID        NOT NULL REFERENCES company(id),
    proposal_id      UUID        NOT NULL REFERENCES refinement_proposal(id) ON DELETE CASCADE,
    issue_id         UUID        NOT NULL REFERENCES issue(id) ON DELETE CASCADE,
    kind             TEXT        NOT NULL,
    "position"       INTEGER     NOT NULL,
    title            TEXT        NOT NULL,
    description      TEXT,
    -- NO ACTION, not RESTRICT: it is checked at the end of the statement, so one cascade may remove the type and the item.
    type_id          UUID        REFERENCES issue_type(id) ON DELETE NO ACTION,
    stack_id         UUID        REFERENCES stack(id) ON DELETE SET NULL,
    criteria         JSONB       NOT NULL DEFAULT '[]',
    needs            JSONB       NOT NULL DEFAULT '[]',
    status           TEXT        NOT NULL DEFAULT 'PENDING',
    edited           BOOLEAN     NOT NULL DEFAULT false,
    created_issue_id UUID        REFERENCES issue(id) ON DELETE SET NULL,
    decided_at       TIMESTAMPTZ,
    decided_by       UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    CONSTRAINT ck_refinement_item_kind CHECK (kind IN ('CRITERION', 'ISSUE')),
    CONSTRAINT ck_refinement_item_title_length CHECK (char_length(title) BETWEEN 1 AND 500),
    CONSTRAINT ck_refinement_item_description CHECK (
        description IS NULL OR (kind = 'ISSUE' AND char_length(description) <= 4000)),
    CONSTRAINT ck_refinement_item_type CHECK ((type_id IS NOT NULL) = (kind = 'ISSUE')),
    CONSTRAINT ck_refinement_item_criteria CHECK (
        CASE WHEN jsonb_typeof(criteria) = 'array' THEN jsonb_array_length(criteria) <= 8 ELSE false END),
    CONSTRAINT ck_refinement_item_needs CHECK (jsonb_typeof(needs) = 'array'),
    CONSTRAINT ck_refinement_item_status CHECK (status IN ('PENDING', 'ACCEPTED', 'REJECTED', 'SUPERSEDED')),
    CONSTRAINT ck_refinement_item_decided CHECK (
        (decided_at IS NOT NULL) = (status IN ('ACCEPTED', 'REJECTED'))
        AND (decided_by IS NOT NULL) = (decided_at IS NOT NULL))
);
COMMENT ON TABLE refinement_item IS
    'One proposed acceptance criterion or child issue (plan 048). It waits until a person accepts or rejects it, or a '
    'later round replaces it.';
COMMENT ON COLUMN refinement_item.issue_id IS
    'The issue being refined, the same as its proposal''s.';
COMMENT ON COLUMN refinement_item."position" IS
    'The order within its round.';
COMMENT ON COLUMN refinement_item.title IS
    'The criterion''s text, or the proposed issue''s title.';
COMMENT ON COLUMN refinement_item.type_id IS
    'The proposed issue''s type; NULL for a criterion.';
COMMENT ON COLUMN refinement_item.stack_id IS
    'The proposed issue''s stack, or NULL.';
COMMENT ON COLUMN refinement_item.criteria IS
    'The proposed issue''s acceptance criteria, an array of strings.';
COMMENT ON COLUMN refinement_item.needs IS
    'What the proposed issue needs: an array of {itemId} or {issueKey}.';
COMMENT ON COLUMN refinement_item.edited IS
    'A person changed it as they accepted it.';
COMMENT ON COLUMN refinement_item.created_issue_id IS
    'The issue accepting it created, or NULL.';

-- One issue's items by state (what waits, what was decided); then one round's items in filing order.
CREATE INDEX ix_refinement_item_issue ON refinement_item (company_id, issue_id, status);
CREATE INDEX ix_refinement_item_proposal ON refinement_item (company_id, proposal_id, "position");


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — two more forced policies
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates.
ALTER TABLE refinement_proposal ENABLE ROW LEVEL SECURITY;
ALTER TABLE refinement_proposal FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON refinement_proposal
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);

ALTER TABLE refinement_item ENABLE ROW LEVEL SECURITY;
ALTER TABLE refinement_item FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON refinement_item
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
