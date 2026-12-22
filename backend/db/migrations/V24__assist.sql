-- =============================================================================
-- V24 — connect AI (plan 039 B1; system plan 024 F6)
--
-- Additive: three tables, two columns, one seeded user and one schema. Design:
-- docs/specs/2026-12-20-connect-ai-design.md, "Data model".
--
-- THE VERSION IS V24 whatever lies below it: the directory held V1..V23 on 2026-12-21, and the plan
-- (D6) lets this file apply with or without V19..V23 under it. It touches nothing they create.
--
-- NO GRANT on the three tables: ALTER DEFAULT PRIVILEGES FOR ROLE tcms_owner
-- (deploy/postgres/initdb/10-tcms-roles.sql) gives tcms_app its rights on every table this role
-- creates in public. The gateway's schema below is the one place a grant is written.
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 1. api_token.purpose: which credential a row is, and which lists it stays out of
-- -----------------------------------------------------------------------------

ALTER TABLE api_token ADD COLUMN purpose TEXT NOT NULL DEFAULT 'API'
    CHECK (purpose IN ('API', 'IN_APP_ASSISTANT', 'SERVER_AGENT'));
COMMENT ON COLUMN api_token.purpose IS
    'API is what a person mints and sees. IN_APP_ASSISTANT and SERVER_AGENT rows have NO api_token_lookup '
    'row, so no secret opens them: the API signs a short credential for the first and the gateway holds the '
    'server agent''s. Both are left out of every token list and cannot be revoked from one.';

CREATE UNIQUE INDEX api_token_in_app_assistant_idx
    ON api_token (company_id, owner_id, project_id) NULLS NOT DISTINCT
    WHERE purpose = 'IN_APP_ASSISTANT' AND revoked_at IS NULL;
CREATE UNIQUE INDEX api_token_server_agent_idx
    ON api_token (company_id, project_id)
    WHERE purpose = 'SERVER_AGENT' AND revoked_at IS NULL;


-- -----------------------------------------------------------------------------
-- 2. app_user.kind, and the one user that is nobody's account
-- -----------------------------------------------------------------------------

ALTER TABLE app_user ADD COLUMN kind TEXT NOT NULL DEFAULT 'PERSON'
    CHECK (kind IN ('PERSON', 'SERVER_AGENT'));
COMMENT ON COLUMN app_user.kind IS
    'SERVER_AGENT marks the one seeded row AI work is attributed to when no person ran it. It cannot sign '
    'in (no password), be invited or be granted anything.';

INSERT INTO app_user (id, email, canonical_name, password_hash, status, kind)
VALUES ('10000000-0000-4000-8000-0000000000a1', 'server-agent@system.invalid', 'Server agent', NULL, 'ACTIVE', 'SERVER_AGENT')
ON CONFLICT (id) DO NOTHING;


-- -----------------------------------------------------------------------------
-- 3. server_agent: a project's AI settings and the key it runs on
-- -----------------------------------------------------------------------------

CREATE TABLE server_agent (
    id                   UUID        PRIMARY KEY,
    company_id           UUID        NOT NULL REFERENCES company(id),
    project_id           UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    provider             TEXT        NOT NULL CHECK (provider IN ('anthropic', 'openai', 'google', 'openrouter')),
    model                TEXT        NOT NULL,
    key_ciphertext       BYTEA       NOT NULL,
    key_hint             TEXT        NOT NULL,
    enabled              BOOLEAN     NOT NULL DEFAULT true,
    monthly_token_budget BIGINT      NOT NULL DEFAULT 2000000 CHECK (monthly_token_budget > 0),
    key_refused_at       TIMESTAMPTZ,
    key_refused_code     TEXT,
    created_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_by           UUID        NOT NULL REFERENCES app_user(id),
    lock_version         BIGINT      NOT NULL DEFAULT 0,
    CONSTRAINT uq_server_agent_project UNIQUE (company_id, project_id)
);
COMMENT ON TABLE server_agent IS
    'At most one a project: the model and key unattended AI work runs on. The unique constraint also serves '
    'the lookup by project.';
COMMENT ON COLUMN server_agent.key_ciphertext IS
    'AES-256-GCM through SecretCipher, the notification_channel way. Never exported: ExportRedactions drops it, '
    'and never returned by the API, which shows key_hint.';
COMMENT ON COLUMN server_agent.key_hint IS 'The last four characters of the key, for recognition only.';
COMMENT ON COLUMN server_agent.key_refused_at IS 'Set when the vendor refuses the key; a new key clears it.';

ALTER TABLE server_agent ENABLE ROW LEVEL SECURITY;
ALTER TABLE server_agent FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON server_agent USING
    (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 4. ai_job: one piece of AI work and what it cost
-- -----------------------------------------------------------------------------

CREATE TABLE ai_job (
    id                        UUID        PRIMARY KEY,
    company_id                UUID        NOT NULL REFERENCES company(id),
    project_id                UUID        NOT NULL REFERENCES project(id) ON DELETE CASCADE,
    kind                      TEXT        NOT NULL,
    title                     TEXT        NOT NULL CHECK (char_length(title) <= 200),
    input                     JSONB       NOT NULL DEFAULT '{}' CHECK (octet_length(input::text) <= 16384),
    dedupe_key                TEXT,
    status                    TEXT        NOT NULL DEFAULT 'PENDING'
                              CHECK (status IN ('PENDING', 'RUNNING', 'DONE', 'FAILED', 'CANCELLED')),
    unattended                BOOLEAN     NOT NULL,
    requested_by              UUID        REFERENCES app_user(id),
    payer                     TEXT        CHECK (payer IN ('SERVER_AGENT', 'PERSON')),
    paid_by                   UUID        REFERENCES app_user(id),
    provider                  TEXT,
    model                     TEXT,
    input_tokens              BIGINT      NOT NULL DEFAULT 0,
    output_tokens             BIGINT      NOT NULL DEFAULT 0,
    server_agent_tokens_month DATE,
    attempts                  INTEGER     NOT NULL DEFAULT 0,
    next_attempt_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    lease_until               TIMESTAMPTZ,
    error_code                TEXT,
    summary                   TEXT        CHECK (char_length(summary) <= 2000),
    created_at                TIMESTAMPTZ NOT NULL DEFAULT now(),
    started_at                TIMESTAMPTZ,
    finished_at               TIMESTAMPTZ,
    lock_version              BIGINT      NOT NULL DEFAULT 0
);
COMMENT ON TABLE ai_job IS
    'The record of who paid: kept with the project, never purged. WAITING and its reason are computed at '
    'read time from the server agent, the budget and the lease, never stored.';
COMMENT ON COLUMN ai_job.requested_by IS 'NULL is the product itself.';
COMMENT ON COLUMN ai_job.payer IS 'Set at claim: SERVER_AGENT, or PERSON when paid_by ran it on their own key.';
COMMENT ON COLUMN ai_job.server_agent_tokens_month IS
    'The first day of the month the server agent''s tokens count in; NULL when a person paid.';

CREATE INDEX ai_job_list_idx ON ai_job (company_id, project_id, created_at DESC, id DESC);
CREATE INDEX ai_job_claim_idx ON ai_job (company_id, next_attempt_at) WHERE status IN ('PENDING', 'RUNNING');
CREATE UNIQUE INDEX ai_job_dedupe_idx ON ai_job (company_id, project_id, kind, dedupe_key)
    WHERE status IN ('PENDING', 'RUNNING');
CREATE INDEX ai_job_month_idx ON ai_job (company_id, project_id, server_agent_tokens_month);

ALTER TABLE ai_job ENABLE ROW LEVEL SECURITY;
ALTER TABLE ai_job FORCE ROW LEVEL SECURITY;
CREATE POLICY company_isolation ON ai_job USING
    (company_id = nullif(current_setting('app.current_company', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- 5. ai_job_lease: which company a result report belongs to
-- -----------------------------------------------------------------------------

CREATE TABLE ai_job_lease (
    lease_id   UUID PRIMARY KEY,
    company_id UUID NOT NULL REFERENCES company(id),
    job_id     UUID NOT NULL REFERENCES ai_job(id) ON DELETE CASCADE,
    CONSTRAINT uq_ai_job_lease_job UNIQUE (job_id)
);
COMMENT ON TABLE ai_job_lease IS
    'Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers exactly one '
    'question — which company does this lease belong to — because the gateway''s result report carries a '
    'secret and a lease id and no session, so a company can only be found from here. Holds nothing else: the '
    'job, its project and its payer are read from the RLS-protected ai_job row once the context is open.';
COMMENT ON COLUMN ai_job_lease.company_id IS 'A target, never a discriminator.';


-- -----------------------------------------------------------------------------
-- 6. schema gateway: Anvil's own tables, and the one role that may create them
-- -----------------------------------------------------------------------------
--
-- The grant is written only when the role exists: an installation with AI off has no tcms_gateway, and
-- this migration must apply on it. Creating the role and setting its password is the operator's
-- (deploy/README.md). It is granted nothing on public, so it reads no table of this product.

CREATE SCHEMA IF NOT EXISTS gateway;
COMMENT ON SCHEMA gateway IS
    'The gateway''s own tables (OAuth, usage record, counters), created by it as tcms_gateway. No other '
    'module reads or writes here.';

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tcms_gateway') THEN
        GRANT USAGE, CREATE ON SCHEMA gateway TO tcms_gateway;
    END IF;
END
$$;
