-- =============================================================================
-- V26 — cutting a release: its areas, their owners and parts, and the limit (plan 041 B1)
--
-- Schema only, and additive: no release is cut before this feature, so there is nothing to back-fill. An imported closed
-- release has no release_area row and reads as one part per area with no owner.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. THE RELEASE AREA
-- -----------------------------------------------------------------------------

CREATE TABLE release_area (
    id           UUID        PRIMARY KEY,
    company_id   UUID        NOT NULL REFERENCES company(id),
    release_id   UUID        NOT NULL REFERENCES release(id) ON DELETE CASCADE,
    -- NULL = "No area". RESTRICT, like issue.area_id: a cut release still groups by the value.
    area_id      UUID        REFERENCES classification_value(id) ON DELETE RESTRICT,
    part         SMALLINT    NOT NULL,
    name         TEXT,
    owner_id     UUID        REFERENCES app_user(id) ON DELETE RESTRICT,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by   UUID,
    updated_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_by   UUID,
    lock_version BIGINT      NOT NULL DEFAULT 0,
    CONSTRAINT ck_release_area_part CHECK (part >= 1),
    CONSTRAINT ck_release_area_name_length CHECK (char_length(name) BETWEEN 1 AND 60)
);
COMMENT ON TABLE release_area IS
    'One area, or one part of a large area, of one cut release, with its owner (plan 041). Written by the cut; only its '
    'name and owner, and which parts exist, change afterwards.';
COMMENT ON COLUMN release_area.area_id IS
    'The Area value of the issues in it, or NULL for those with no area.';
COMMENT ON COLUMN release_area.part IS
    'The part within the area, from 1. Numbers are never reused by renumbering: a part that empties leaves a gap.';
COMMENT ON COLUMN release_area.owner_id IS
    'Who tests this part, or NULL. The cut carries it over from the same area and part of the stack''s latest earlier '
    'release.';

-- NULLS NOT DISTINCT, or "No area" (area_id NULL) could hold two part 1 rows. It serves every read, all by release.
CREATE UNIQUE INDEX uq_release_area ON release_area (company_id, release_id, area_id, part) NULLS NOT DISTINCT;


-- -----------------------------------------------------------------------------
-- 2. WHAT THE CUT WRITES ON WHAT EXISTS
-- -----------------------------------------------------------------------------

ALTER TABLE release ADD COLUMN cut_by UUID REFERENCES app_user(id);
COMMENT ON COLUMN release.cut_by IS
    'Who cut the release. NULL while it is OPEN, and on a release no person cut, such as an imported one.';

ALTER TABLE issue
    ADD COLUMN release_part SMALLINT CONSTRAINT ck_issue_release_part CHECK (release_part >= 1),
    ADD COLUMN release_part_area_id UUID;
COMMENT ON COLUMN issue.release_part IS
    'The part of its area the cut, or a person, gave the issue; NULL until one did.';
COMMENT ON COLUMN issue.release_part_area_id IS
    'The area the issue had when release_part was written. No foreign key: it is compared with issue.area_id and never '
    'joined, so that a part given under another area is ignored.';

ALTER TABLE project_settings
    ADD COLUMN release_area_limit SMALLINT DEFAULT 9
        CONSTRAINT ck_project_settings_release_area_limit CHECK (release_area_limit BETWEEN 1 AND 100);
COMMENT ON COLUMN project_settings.release_area_limit IS
    'The most issues one part of an area holds when a release is cut; NULL means an area is never split. A project with '
    'no settings row reads as 9.';


-- -----------------------------------------------------------------------------
-- 3. ROW LEVEL SECURITY — one more forced policy
-- -----------------------------------------------------------------------------
--
-- The predicate is byte-identical to V1's, with no WITH CHECK (SchemaConventionTests compares it). NO GRANT: the default
-- privileges of 10-tcms-roles.sql give tcms_app its rights on every table tcms_owner creates. issue, release and
-- project_settings carry their own policy already.
ALTER TABLE release_area ENABLE ROW LEVEL SECURITY;
ALTER TABLE release_area FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON release_area
    USING (company_id = nullif(current_setting('app.current_company', true), '')::uuid);
