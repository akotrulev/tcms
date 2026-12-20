-- =============================================================================
-- V21 — the three-column board's columns: a status role, the Blocked mark, a type
-- flag and a board kind (plan 037 B1)
--
-- Schema only, and ADDITIVE: nothing is dropped. issue_status.blocking and
-- issue.blocked_from_status_id (V13) stay until V22, which seeds the new statuses,
-- converts every existing project and then drops them (plan 037 D7). Splitting DDL
-- from data lets the code build against these columns before any behaviour changes.
--
-- THE VERSION IS V21: plan 036 took V19 and V20 (plan 037 D6), and the directory was
-- read on 2026-12-20 and held V1..V20.
--
-- No new table, so no new RLS policy; each column below is under the policy of the
-- table it joins. No new index beyond the one partial unique the role needs: blocked
-- and Done-window reads are within one project's issues, already indexed.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. A STATUS ROLE
-- -----------------------------------------------------------------------------
--
-- Automation finds "the status a card is in review in" by role, whatever the project
-- called it. NULL = no role (New, Refining). At most one status per role per project,
-- as a partial unique index: the mover reads "the DONE-role status" to decide what a
-- move into it does to a release, so two of them would make that read pick one at
-- random — the reasoning V13's uq_issue_status_one_blocking makes, over the non-null
-- rows only.

ALTER TABLE issue_status ADD COLUMN role TEXT;
ALTER TABLE issue_status ADD CONSTRAINT ck_issue_status_role
    CHECK (role IN ('TO_DO', 'WORKING', 'IN_REVIEW', 'DONE'));
CREATE UNIQUE INDEX uq_issue_status_role
    ON issue_status (company_id, project_id, role) WHERE role IS NOT NULL;
COMMENT ON COLUMN issue_status.role IS
    'What automation means by this status — TO_DO, WORKING, IN_REVIEW or DONE — whatever the project '
    'named it; NULL when it has none. At most one status per role per project '
    '(uq_issue_status_role). Read-only through the API, and a status with a role cannot be removed '
    '(plan 037 D13).';


-- -----------------------------------------------------------------------------
-- 2. THE BLOCKED MARK
-- -----------------------------------------------------------------------------
--
-- Blocked becomes a mark on a card, not a place it sits. blocked_at and blocked_reason
-- are set together or not at all, and the reason is 1 to 500 characters. blocked_by is
-- a plain uuid, as every other *_by column is: the actor's row is not a reason to refuse
-- a write.

ALTER TABLE issue ADD COLUMN blocked_at TIMESTAMPTZ;
ALTER TABLE issue ADD COLUMN blocked_reason TEXT;
ALTER TABLE issue ADD COLUMN blocked_by UUID;
ALTER TABLE issue ADD CONSTRAINT ck_issue_blocked_pair
    CHECK ((blocked_at IS NULL) = (blocked_reason IS NULL));
ALTER TABLE issue ADD CONSTRAINT ck_issue_blocked_reason_length
    CHECK (blocked_reason IS NULL OR char_length(blocked_reason) BETWEEN 1 AND 500);
COMMENT ON COLUMN issue.blocked_at IS
    'When the issue was marked Blocked; NULL = not blocked. Set exactly when blocked_reason is.';
COMMENT ON COLUMN issue.blocked_reason IS
    'Why the issue is blocked, 1 to 500 characters; NULL = not blocked.';
COMMENT ON COLUMN issue.blocked_by IS
    'Who marked it blocked; NULL when not blocked.';


-- -----------------------------------------------------------------------------
-- 3. A TYPE THAT STARTS ON THE REFINEMENT BOARD
-- -----------------------------------------------------------------------------

ALTER TABLE issue_type ADD COLUMN needs_refinement BOOLEAN NOT NULL DEFAULT false;
COMMENT ON COLUMN issue_type.needs_refinement IS
    'True for a type whose issues are refined before they are built (Epic, Story in the seed): a new '
    'issue of it starts in the first status by position and is listed on the REFINEMENT board.';


-- -----------------------------------------------------------------------------
-- 4. A BOARD KIND
-- -----------------------------------------------------------------------------
--
-- DEFAULT 'BUILDING' so every existing board is a building board until V22 replaces
-- them.

ALTER TABLE board ADD COLUMN kind TEXT NOT NULL DEFAULT 'BUILDING';
ALTER TABLE board ADD CONSTRAINT ck_board_kind CHECK (kind IN ('BUILDING', 'REFINEMENT'));
COMMENT ON COLUMN board.kind IS
    'BUILDING lists non-epic issues; REFINEMENT lists issues whose type needs_refinement. Read-only '
    'through the API: a created board is BUILDING (plan 037 D13).';
