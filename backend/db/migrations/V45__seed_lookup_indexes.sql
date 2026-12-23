-- =============================================================================
-- V45 — indexes for the lookups that grew with the number of companies
--
-- THE SEEDS. tcms_seed_company_defaults asks classification_value for each default value by dimension and
-- name, and tcms_seed_project_defaults asks case_status for each default status by project and name.
-- Neither had an index that could answer: case_status had its primary key only, and the sibling-name index
-- of classification_value is partial (live rows), which those lookups do not ask for. So each one read the
-- whole table, every company's rows included. Measured on the integration suite's database on 2026-12-23:
-- 178,000 and 102,000 full reads, 24 billion rows; 100 of each lookup took 486 ms, and 5 ms with these.
--
-- THE SAME FOR A PROJECT'S SPACE AND CONFIGURATIONS. tcms_seed_project_defaults and the page writer ask
-- doc_space by project, and the configuration list asks configuration by project (its one secondary index
-- holds the default row only). Both read every company's rows: 4,200 for one, on 4,200 projects.
--
-- THE OUTBOX. The dispatcher asks each company in turn for its due events, and a coalesced event first asks
-- whether one already waits. outbox_pending_idx led with next_attempt_at, so each of those read every
-- company's pending rows and threw away all but its own: 7,998 of 8,000 at 4,000 companies holding two
-- each, once per company per pass. outbox_due_idx replaces it.
--
-- company_id leads, as everywhere, and is the row-level policy's own comparison. Plain builds: a few rows a
-- project in the first four tables, and the outbox index holds the pending rows only, though building it
-- reads the whole table and holds off writes meanwhile. The drop comes last, so its exclusive lock is the
-- shortest.
-- =============================================================================

CREATE INDEX classification_value_dimension_idx ON classification_value (company_id, dimension_id);

CREATE INDEX case_status_project_idx ON case_status (company_id, project_id);

CREATE INDEX doc_space_project_idx ON doc_space (company_id, project_id);

CREATE INDEX configuration_project_idx ON configuration (company_id, project_id);

CREATE INDEX outbox_due_idx ON outbox (company_id, next_attempt_at) WHERE status = 'PENDING';

DROP INDEX outbox_pending_idx;
