#!/usr/bin/env bash
# Scaffold one module's tables into house-style EF Core entities and configurations (plan 025 D16).
#
#   tools/scaffold.sh <Module> <table…>        e.g. tools/scaffold.sh Tenancy company audit_event
#
# Starts a throwaway postgres:17 on a free loopback port, creates the roles and the database with
# deploy/postgres/initdb/10-tcms-roles.sql as the superuser (the image's initdb step, exactly as
# compose does), migrates it as tcms_owner with `Tcms.Server migrate` (TcmsMigrator, V1…Vn), then runs
# `dotnet ef dbcontext scaffold` through tools/Tcms.Scaffold's templates. The entity and configuration
# files land in src/Tcms.<Module>/Persistence/ in namespace Tcms.<Module>.Persistence, overwriting the
# previous scaffold of the same tables; nothing else there is touched, so a behaviour partial
# (<Entity>.Behaviour.cs) survives every re-run. The container is removed on exit, failure included.
#
# Name every table of the module in one run: EF relates only the tables it is given, so a foreign key
# to a table of another run (or another module) stays a scalar id.
#
# Requires Docker and the .NET SDK. Run from backend-dotnet/ or anywhere — paths are resolved here.
set -euo pipefail

usage() {
    echo "usage: tools/scaffold.sh <Module> <table…>   (Module: an existing src/Tcms.<Module> project)" >&2
    exit 2
}

[[ $# -ge 2 ]] || usage
module="$1"
shift
[[ "$module" =~ ^[A-Z][A-Za-z]*$ ]] || usage
for table in "$@"; do
    [[ "$table" =~ ^[a-z][a-z0-9_]*$ ]] || { echo "scaffold: '$table' is not a table name" >&2; exit 2; }
done

backend="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
repo="$(cd "$backend/.." && pwd)"
project="$backend/src/Tcms.$module/Tcms.$module.csproj"
target="$backend/src/Tcms.$module/Persistence"
roles="$repo/deploy/postgres/initdb/10-tcms-roles.sql"
work_rel="obj/scaffold/$module"
work="$backend/tools/Tcms.Scaffold/$work_rel"
context="ScaffoldContext"

[[ -f "$project" ]] || { echo "scaffold: no project $project" >&2; exit 2; }
[[ -f "$roles" ]] || { echo "scaffold: no role script $roles" >&2; exit 2; }

owner_password="$(openssl rand -hex 24)"
app_password="$(openssl rand -hex 24)"
container="tcms-scaffold-$module-$$"

cleanup() {
    docker rm -f "$container" >/dev/null 2>&1 || true
}
trap cleanup EXIT INT TERM

echo "scaffold: starting postgres:17 ($container)" >&2
docker run -d --rm --name "$container" \
    -e POSTGRES_PASSWORD="$(openssl rand -hex 24)" \
    -e TCMS_OWNER_PASSWORD="$owner_password" \
    -e TCMS_APP_PASSWORD="$app_password" \
    -v "$roles:/docker-entrypoint-initdb.d/10-tcms-roles.sql:ro" \
    -p 127.0.0.1::5432 \
    postgres:17 >/dev/null

port="$(docker port "$container" 5432/tcp | head -n1 | sed 's/.*://')"
[[ -n "$port" ]] || { echo "scaffold: no published port" >&2; exit 1; }

# initdb's temporary server listens on no TCP port, so a TCP login as tcms_owner succeeds only once
# the role script has run and the real server is up.
for _ in $(seq 1 60); do
    if docker exec -e PGPASSWORD="$owner_password" "$container" \
        psql -h 127.0.0.1 -U tcms_owner -d tcms -tAc 'SELECT 1' >/dev/null 2>&1; then
        break
    fi
    sleep 1
done
docker exec -e PGPASSWORD="$owner_password" "$container" \
    psql -h 127.0.0.1 -U tcms_owner -d tcms -tAc 'SELECT 1' >/dev/null \
    || { echo "scaffold: postgres did not come up" >&2; exit 1; }

owner="Host=127.0.0.1;Port=$port;Database=tcms;Username=tcms_owner;Password=$owner_password"

cd "$backend"
echo "scaffold: migrating as tcms_owner" >&2
ConnectionStrings__Owner="$owner" dotnet run --project src/Tcms.Server --no-launch-profile -- migrate >&2

# ICompanyOwned follows RLS, not the column alone (plan 026 D10): the template reads this set.
TCMS_SCAFFOLD_RLS_TABLES="$(docker exec -e PGPASSWORD="$owner_password" "$container" \
    psql -h 127.0.0.1 -U tcms_owner -d tcms -tAc \
    "SELECT string_agg(relname, ',' ORDER BY relname) FROM pg_class WHERE relnamespace = 'public'::regnamespace AND relkind IN ('r', 'p') AND relforcerowsecurity")"
[[ -n "$TCMS_SCAFFOLD_RLS_TABLES" ]] || { echo "scaffold: no table carries FORCE ROW LEVEL SECURITY" >&2; exit 1; }
export TCMS_SCAFFOLD_RLS_TABLES

dotnet tool restore >/dev/null
rm -rf "$work"
table_args=()
for table in "$@"; do
    table_args+=(--table "$table")
done

echo "scaffold: scaffolding $* into Tcms.$module" >&2
dotnet ef dbcontext scaffold "$owner" Npgsql.EntityFrameworkCore.PostgreSQL \
    --project tools/Tcms.Scaffold \
    --startup-project tools/Tcms.Scaffold \
    --output-dir "$work_rel" \
    --context "$context" \
    --namespace "Tcms.$module.Persistence" \
    --context-namespace "Tcms.$module.Persistence" \
    --no-onconfiguring \
    --force \
    "${table_args[@]}" >&2

mkdir -p "$target"
written=()
for file in "$work"/*.cs; do
    name="$(basename "$file")"
    [[ "$name" == "$context.cs" ]] && continue
    cp "$file" "$target/$name"
    written+=("src/Tcms.$module/Persistence/$name")
done
[[ ${#written[@]} -gt 0 ]] || { echo "scaffold: EF wrote no entity files" >&2; exit 1; }

dotnet format whitespace "$project" --include "${written[@]}" >&2

printf '%s\n' "${written[@]}"
