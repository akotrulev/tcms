-- =============================================================================
-- V45 — the two lookups that creating a company or a project repeats
--
-- tcms_seed_company_defaults asks classification_value for each default value by dimension and name, and
-- tcms_seed_project_defaults asks case_status for each default status by project and name. Neither had an
-- index that could answer: case_status had its primary key only, and the sibling-name index of
-- classification_value is partial (live rows), which those lookups do not ask for. So each one read the
-- whole table, every company's rows included. Measured on the integration suite's database on 2026-12-23:
-- 178,000 and 102,000 full reads, 24 billion rows; 100 of each lookup took 486 ms, and 5 ms with these.
--
-- Indexes only. Both tables hold configuration, a few rows a project, so a plain build is short.
-- company_id leads, as everywhere, and is the row-level policy's own comparison.
-- =============================================================================

CREATE INDEX classification_value_dimension_idx ON classification_value (company_id, dimension_id);

CREATE INDEX case_status_project_idx ON case_status (company_id, project_id);
