-- Operations modules a company can switch off (plan 050, spec 2026-12-20-operations-modules-design.md).
-- A switch says whether the company has a part of the product. It grants and removes no permission, and switching one off
-- deletes nothing.
--
-- The two defaults are deliberate. ADD COLUMN with DEFAULT true gives every company that exists now all four, so nothing
-- disappears from anybody on upgrade; the default is then moved to false, which is what a company created later gets.

ALTER TABLE company
    ADD COLUMN time_enabled     BOOLEAN NOT NULL DEFAULT true,
    ADD COLUMN staffing_enabled BOOLEAN NOT NULL DEFAULT true,
    ADD COLUMN clients_enabled  BOOLEAN NOT NULL DEFAULT true,
    ADD COLUMN billing_enabled  BOOLEAN NOT NULL DEFAULT true;

ALTER TABLE company
    ALTER COLUMN time_enabled     SET DEFAULT false,
    ALTER COLUMN staffing_enabled SET DEFAULT false,
    ALTER COLUMN clients_enabled  SET DEFAULT false,
    ALTER COLUMN billing_enabled  SET DEFAULT false;

-- An invoice is drafted from approved hours for a client.
ALTER TABLE company
    ADD CONSTRAINT ck_company_billing_needs CHECK (NOT billing_enabled OR (time_enabled AND clients_enabled));

COMMENT ON COLUMN company.time_enabled IS 'Whether the company has the Time module: timesheets, approvals and hours logged on issues.';
COMMENT ON COLUMN company.staffing_enabled IS 'Whether the company has the Staffing module: directory, capacity, allocations and absences.';
COMMENT ON COLUMN company.clients_enabled IS 'Whether the company has the Clients module: client companies, their contacts and a project''s client.';
COMMENT ON COLUMN company.billing_enabled IS 'Whether the company has the Billing module: rate cards, budgets and invoices. Needs Time and Clients.';
