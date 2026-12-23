-- =============================================================================
-- V46 — sign-in asks the companies that match, not every company
--
-- THREE QUESTIONS ARE ASKED BEFORE A COMPANY IS KNOWN: which companies an account may enter, which company an
-- identity provider belongs to, and which providers an email domain reaches. The rows that answer are under FORCE
-- ROW LEVEL SECURITY, so V1's functions walked every ACTIVE company, set app.current_company for each and asked the
-- policed question. That is one probe per company on the instance: 27 to 47 ms each at 4,200 companies (2026-12-23).
-- The last two are asked by a caller who has not signed in, so anybody could make the instance pay it.
--
-- V1 NAMED THE REPAIR where it accepted the cost: "an instance-level index of the membership fact, not a bypass".
-- These are the three indexes, decided as api_token_lookup and github_hook_lookup were (ERD §0.1).
--
-- A LOOKUP ONLY CHOOSES WHICH COMPANIES TO ASK. Each function still sets the company and reads the policed row, so
-- the membership's status and the provider's enabled flag are judged where they were, and a lookup row that should
-- not be there would cost a visit and answer nothing.
--
-- KEPT BY THE SCHEMA, NOT BY THE APPLICATION: a trigger writes the lookup on insert, and a foreign key deletes it, or
-- follows a renamed domain, with its row. No writer has to remember, and the release before this one, still serving
-- while the migration runs, keeps them right too.
--
-- NO GRANT: the default privileges of tcms_owner give tcms_app its rights on tables and functions, and the triggers
-- run as the caller. CREATE OR REPLACE keeps each function's own privileges.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. The lookups
-- -----------------------------------------------------------------------------

CREATE TABLE company_membership_lookup (
    user_id    UUID NOT NULL,
    company_id UUID NOT NULL,
    PRIMARY KEY (user_id, company_id),
    CONSTRAINT fk_company_membership_lookup FOREIGN KEY (company_id, user_id)
        REFERENCES company_membership (company_id, user_id) ON DELETE CASCADE ON UPDATE CASCADE
);
COMMENT ON TABLE company_membership_lookup IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers one '
    'question — which companies hold a membership of this account — because sign-in asks it before any '
    'company context can exist. Holds nothing else: the status is read from the RLS-protected '
    'company_membership row once the context is open.';
COMMENT ON COLUMN company_membership_lookup.company_id IS
    'A target, never a discriminator.';

CREATE TABLE identity_provider_lookup (
    provider_id UUID PRIMARY KEY REFERENCES identity_provider(id) ON DELETE CASCADE,
    company_id  UUID NOT NULL REFERENCES company(id)
);
COMMENT ON TABLE identity_provider_lookup IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers one '
    'question — which company does this provider id belong to — because a sign-in starts before any '
    'company context can exist. Holds nothing else: the issuer, the client and whether it is enabled are '
    'read from the RLS-protected identity_provider row once the context is open.';
COMMENT ON COLUMN identity_provider_lookup.company_id IS
    'A target, never a discriminator.';

CREATE TABLE company_email_domain_lookup (
    domain     CITEXT NOT NULL,
    company_id UUID   NOT NULL,
    PRIMARY KEY (domain, company_id),
    CONSTRAINT fk_company_email_domain_lookup FOREIGN KEY (company_id, domain)
        REFERENCES company_email_domain (company_id, domain) ON DELETE CASCADE ON UPDATE CASCADE
);
COMMENT ON TABLE company_email_domain_lookup IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers one '
    'question — which companies claim this email domain — because sign-in discovery asks it before any '
    'company context can exist. Never served: discovery answers with providers, and names no company.';
COMMENT ON COLUMN company_email_domain_lookup.company_id IS
    'A target, never a discriminator.';


-- -----------------------------------------------------------------------------
-- 2. Written with the row. Before the back-fill: creating a trigger holds off writers until this file commits, so no
--    row lands between the two.
-- -----------------------------------------------------------------------------

CREATE FUNCTION tcms_company_membership_lookup() RETURNS trigger
    LANGUAGE plpgsql
    SET search_path = pg_catalog, public
AS $$
BEGIN
    INSERT INTO company_membership_lookup (user_id, company_id) VALUES (NEW.user_id, NEW.company_id);
    RETURN NULL;
END;
$$;

CREATE TRIGGER company_membership_lookup_insert
    AFTER INSERT ON company_membership
    FOR EACH ROW EXECUTE FUNCTION tcms_company_membership_lookup();

CREATE FUNCTION tcms_identity_provider_lookup() RETURNS trigger
    LANGUAGE plpgsql
    SET search_path = pg_catalog, public
AS $$
BEGIN
    INSERT INTO identity_provider_lookup (provider_id, company_id) VALUES (NEW.id, NEW.company_id);
    RETURN NULL;
END;
$$;

CREATE TRIGGER identity_provider_lookup_insert
    AFTER INSERT ON identity_provider
    FOR EACH ROW EXECUTE FUNCTION tcms_identity_provider_lookup();

CREATE FUNCTION tcms_company_email_domain_lookup() RETURNS trigger
    LANGUAGE plpgsql
    SET search_path = pg_catalog, public
AS $$
BEGIN
    INSERT INTO company_email_domain_lookup (domain, company_id) VALUES (NEW.domain, NEW.company_id);
    RETURN NULL;
END;
$$;

CREATE TRIGGER company_email_domain_lookup_insert
    AFTER INSERT ON company_email_domain
    FOR EACH ROW EXECUTE FUNCTION tcms_company_email_domain_lookup();


-- -----------------------------------------------------------------------------
-- 3. The rows that were already there: V15's loop, for V15's reason. The migrator is subject to the policies, so one
--    INSERT ... SELECT with no company set would copy nothing and report success.
-- -----------------------------------------------------------------------------

DO $$
DECLARE
    v_company UUID;
BEGIN
    FOR v_company IN SELECT id FROM company LOOP
        PERFORM set_config('app.current_company', v_company::text, true);
        IF current_setting('app.current_company', true) IS DISTINCT FROM v_company::text THEN
            RAISE EXCEPTION 'V46 back-fill: app.current_company did not take for company %', v_company;
        END IF;

        INSERT INTO company_membership_lookup (user_id, company_id)
        SELECT user_id, company_id FROM company_membership WHERE company_id = v_company;

        INSERT INTO identity_provider_lookup (provider_id, company_id)
        SELECT id, company_id FROM identity_provider WHERE company_id = v_company;

        INSERT INTO company_email_domain_lookup (domain, company_id)
        SELECT domain, company_id FROM company_email_domain WHERE company_id = v_company;
    END LOOP;
    PERFORM set_config('app.current_company', '', true);
END
$$;


-- -----------------------------------------------------------------------------
-- 4. The three questions. Only the loop's source changes: the matching companies in place of all of them. Still
--    VOLATILE, SECURITY INVOKER and restoring the caller's company, for the reasons V1 gives.
-- -----------------------------------------------------------------------------

CREATE OR REPLACE FUNCTION tcms_companies_for_user(p_user_id uuid)
    RETURNS TABLE (company_id uuid, accepted_at timestamptz)
    LANGUAGE plpgsql
    VOLATILE
    SECURITY INVOKER
    SET search_path = pg_catalog, public
AS $$
DECLARE
    previous text := nullif(current_setting('app.current_company', true), '');
    candidate record;
BEGIN
    FOR candidate IN
        SELECT c.id
          FROM company_membership_lookup l
          JOIN company c ON c.id = l.company_id
         WHERE l.user_id = p_user_id AND c.status = 'ACTIVE'
         ORDER BY c.id
    LOOP
        PERFORM set_config('app.current_company', candidate.id::text, true);

        RETURN QUERY
            SELECT m.company_id, m.accepted_at
              FROM company_membership m
             WHERE m.company_id = candidate.id
               AND m.user_id = p_user_id
               AND m.status = 'ACTIVE';
    END LOOP;

    PERFORM set_config('app.current_company', coalesce(previous, ''), true);
END;
$$;

CREATE OR REPLACE FUNCTION tcms_resolve_identity_provider(p_provider_id UUID)
    RETURNS TABLE (company_id UUID, issuer_uri TEXT, client_id TEXT, enabled BOOLEAN)
    LANGUAGE plpgsql
    VOLATILE
    SECURITY INVOKER
    SET search_path = pg_catalog, public
AS $$
DECLARE
    previous text := nullif(current_setting('app.current_company', true), '');
    candidate record;
BEGIN
    FOR candidate IN
        SELECT c.id
          FROM identity_provider_lookup l
          JOIN company c ON c.id = l.company_id
         WHERE l.provider_id = p_provider_id AND c.status = 'ACTIVE'
    LOOP
        PERFORM set_config('app.current_company', candidate.id::text, true);

        RETURN QUERY
            SELECT p.company_id, p.issuer_uri, p.client_id, p.enabled
              FROM identity_provider p
             WHERE p.id = p_provider_id;
    END LOOP;

    PERFORM set_config('app.current_company', coalesce(previous, ''), true);
END;
$$;

CREATE OR REPLACE FUNCTION tcms_resolve_providers_for_domain(p_domain TEXT)
    RETURNS TABLE (provider_id UUID, display_name TEXT, kind TEXT)
    LANGUAGE plpgsql
    VOLATILE
    SECURITY INVOKER
    SET search_path = pg_catalog, public
AS $$
DECLARE
    previous text := nullif(current_setting('app.current_company', true), '');
    candidate record;
BEGIN
    FOR candidate IN
        SELECT c.id
          FROM company_email_domain_lookup l
          JOIN company c ON c.id = l.company_id
         WHERE l.domain = p_domain::citext AND c.status = 'ACTIVE'
         ORDER BY c.id
    LOOP
        PERFORM set_config('app.current_company', candidate.id::text, true);

        RETURN QUERY
            SELECT p.id, p.display_name, p.kind
              FROM identity_provider p
             WHERE p.company_id = candidate.id
               AND p.enabled
             ORDER BY p.display_name;
    END LOOP;

    PERFORM set_config('app.current_company', coalesce(previous, ''), true);
END;
$$;

COMMENT ON FUNCTION tcms_companies_for_user(p_user_id uuid) IS
    'Which companies an account may open a session in — ids only, ACTIVE memberships of ACTIVE '
    'companies. Runs as the CALLER with RLS fully in force: company_membership_lookup names the '
    'companies to ask, and each is asked the ordinary policed question, rather than bypassing the '
    'policy. Callers must pass an already-authenticated account''s id, never one taken from a request.';
