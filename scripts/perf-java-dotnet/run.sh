#!/usr/bin/env bash
# Java against .NET, on the last commit that held both backends (c7824cd8, plan 033 Q2).
#
#   scripts/perf-java-dotnet/run.sh           # build if needed, seed once, measure, print the table
#   scripts/perf-java-dotnet/run.sh report    # print the table of the last run again
#   scripts/perf-java-dotnet/run.sh clean     # remove the containers, volumes, network and images
#
# Settable in the environment: ROUNDS (java dotnet dotnet java java dotnet), WARMUP (seconds),
# SECONDS_EACH (seconds per endpoint), VUS, BULK_CASES (read only when seeding: `clean` first), and
# DOTNET_DB_OPTIONS (added to the .NET connection string, e.g. "Max Auto Prepare=200").
# README.md says what is held equal, what was measured and what the numbers do not say.
set -euo pipefail

COMMIT=c7824cd8
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(git -C "$HERE" rev-parse --show-toplevel)"
P=tcms-perf
K6=grafana/k6:2.4.0
ROUNDS="${ROUNDS:-java dotnet dotnet java java dotnet}"
VUS="${VUS:-16}"
WARMUP="${WARMUP:-30}"
SECONDS_EACH="${SECONDS_EACH:-5}"
BULK_CASES="${BULK_CASES:-2000}"

# Local throw-away credentials, as in .env.example. No port is published to the host.
JWT=local-performance-signing-key-not-for-any-server
KEY_A=bG9jYWwtZGV2ZWxvcG1lbnQta2V5LW5vdC1hLXNydnI=
KEY_B=bG9jYWwtZGV2LWlkZW50aXR5LWtleS0zMi1ieXRlcyE=

say() { printf '==> %s\n' "$*" >&2; }
stop_all() { docker rm -f $P-java $P-dotnet $P-postgres >/dev/null 2>&1 || true; }

build() {
  docker image inspect $P-java $P-dotnet >/dev/null 2>&1 && return
  local src java dotnet
  src="$(mktemp -d)"
  say "building both images from $COMMIT"
  git -C "$REPO" archive "$COMMIT" backend backend-dotnet docs/specs/openapi.yaml | tar x -C "$src"
  # YamlDotNet 18.1.1 has had an advisory since, and a warning is an error there. This image only ever
  # runs on this machine, so the audit is off for it; master is on a fixed version.
  sed -i.bak 's|^FROM \(.*\) AS build$|&\
ENV NuGetAudit=false|' "$src/backend-dotnet/Dockerfile"
  docker build -q -t $P-java "$src/backend" >&2 & java=$!
  docker build -q -t $P-dotnet -f "$src/backend-dotnet/Dockerfile" "$src" >&2 & dotnet=$!
  wait $java
  wait $dotnet
  rm -rf "${src:?}"
}

# CPUs 0-1 belong to the backend, 2-5 to Postgres, 6-9 to k6, so none of them steals from another.
postgres() { # <volume>
  docker run -d --name $P-postgres --network $P --cpuset-cpus 2-5 --shm-size 256m \
    -e POSTGRES_PASSWORD=perf -e TCMS_OWNER_PASSWORD=perf -e TCMS_APP_PASSWORD=perf \
    -e TCMS_GATEWAY_DB_PASSWORD= \
    -v "$1:/var/lib/postgresql/data" -v "$REPO/deploy/postgres/initdb:/docker-entrypoint-initdb.d:ro" \
    postgres:17 >/dev/null
  # Over TCP: during initdb the server listens on the socket only.
  local tries=0
  until docker exec $P-postgres psql "postgresql://postgres:perf@127.0.0.1/tcms" -tAc 'SELECT 1' >/dev/null 2>&1; do
    tries=$((tries + 1))
    [ $tries -lt 200 ] || { docker logs --tail 40 $P-postgres >&2; exit 1; }
    sleep 0.3
  done
}

# The limits and the JVM flags are the ones production ran with (deploy/compose.prod.yaml at $COMMIT).
backend() { # <java|dotnet>
  local limits=(--network $P --cpuset-cpus 0-1 --cpus 2 --memory 1536m --memory-swap 1536m)
  if [ "$1" = java ]; then
    docker run -d --name $P-java "${limits[@]}" \
      -e JDK_JAVA_OPTIONS='-Xms256m -Xmx1g -XX:+UseSerialGC -XX:MaxMetaspaceSize=192m' \
      -e DB_HOST=$P-postgres -e DB_USER=tcms_app -e DB_PASSWORD=perf \
      -e DB_MIGRATION_USER=tcms_owner -e DB_MIGRATION_PASSWORD=perf \
      -e TCMS_JWT_SECRET=$JWT -e TCMS_INTEGRATION_SECRET_KEY=$KEY_A -e TCMS_IDENTITY_SECRET_KEY=$KEY_B \
      -e TCMS_RATE_LIMIT_ENABLED=false $P-java >/dev/null
  else
    docker run -d --name $P-dotnet "${limits[@]}" \
      -e ConnectionStrings__App="Host=$P-postgres;Database=tcms;Username=tcms_app;Password=perf;${DOTNET_DB_OPTIONS:-}" \
      -e Tcms__Auth__Jwt__Secret=$JWT -e Tcms__Integration__SecretKey=$KEY_A \
      -e Tcms__Auth__ProviderSecretKey=$KEY_B \
      -e Tcms__RateLimit__Enabled=false $P-dotnet >/dev/null
  fi
}

# Polls readiness from inside the network every 50 ms, then prints the time it answered (Unix ms, on
# Docker's own clock, the one StartedAt is on).
wait_ready() { # <java|dotnet>
  docker run --rm --network $P --cpuset-cpus 6-9 postgres:17 bash -c "
    for ((i = 0; i < 1200; i++)); do
      if exec 3<>/dev/tcp/$P-$1/8080; then
        printf 'GET /actuator/health/readiness HTTP/1.0\r\nHost: perf\r\n\r\n' >&3
        if grep -q UP <&3; then date +%s%3N; exit 0; fi
      fi 2>/dev/null
      sleep 0.05
    done
    exit 1" 2>/dev/null || { docker logs --tail 40 $P-"$1" >&2; exit 1; }
}

k6() { # <java|dotnet> [-e NAME=value ...]
  local target="$1"
  shift
  docker run --rm -i --network $P --cpuset-cpus 6-9 $K6 run --quiet \
    -e TARGET="http://$P-$target:8080" -e VUS="$VUS" -e WARMUP="$WARMUP" -e SECONDS="$SECONDS_EACH" "$@" - <"$HERE/load.js"
}

copy() { # <from> <to>: the target volume is replaced
  docker volume rm "$2" >/dev/null 2>&1 || true
  docker volume create "$2" >/dev/null
  docker run --rm -v "$1:/from:ro" -v "$2:/to" postgres:17 cp -a /from/. /to/
}

# One database, filled once and copied for every pass, so that each pass starts from the same bytes.
seed() {
  docker volume inspect $P-seed >/dev/null 2>&1 && return
  say "migrating, seeding the demo companies and adding $BULK_CASES cases"
  docker volume rm $P-filling >/dev/null 2>&1 || true
  postgres $P-filling
  backend java # Java migrates at start-up; V1-V15 are byte-identical in both trees
  wait_ready java >/dev/null
  # .NET fills it, because the Java seeder fails at this commit (plan 033 D20: an issue without a rank).
  docker run --rm --network $P \
    -e ConnectionStrings__App="Host=$P-postgres;Database=tcms;Username=tcms_app;Password=perf" \
    -e Tcms__Auth__Jwt__Secret=$JWT -e Tcms__Integration__SecretKey=$KEY_A \
    -e Tcms__Auth__ProviderSecretKey=$KEY_B $P-dotnet seed-demo-data >&2
  k6 java -e BULK_CASES="$BULK_CASES" >&2
  docker exec $P-postgres psql -q -U postgres -d tcms -c 'VACUUM ANALYZE' -c CHECKPOINT
  docker stop $P-postgres >/dev/null
  stop_all
  copy $P-filling $P-seed
  docker volume rm $P-filling >/dev/null
}

memory_mb() { docker exec "$1" cat /sys/fs/cgroup/memory.stat | awk '/^anon /{printf "%.0f", $2/1048576}'; }

pass() { # <number> <java|dotnet> <results folder>
  say "pass $1: $2"
  stop_all
  copy $P-seed $P-data
  postgres $P-data
  local started ready idle load
  backend "$2"
  started="$(docker inspect -f '{{.State.StartedAt}}' $P-"$2")"
  ready="$(wait_ready "$2")"
  idle="$(memory_mb $P-"$2")"
  # k6 exits 99 when a request failed; the figures are still written, and the report says so.
  load="$(k6 "$2" 2>"$3/$1-$2.log")" || [ $? -eq 99 ]
  node -e 'const [backend, started, ready, idle, loaded, load] = process.argv.slice(1);
    console.log(JSON.stringify({ backend, readyMs: ready - Date.parse(started), idleMb: +idle, loadedMb: +loaded, load: JSON.parse(load) }))' \
    "$2" "$started" "$ready" "$idle" "$(memory_mb $P-"$2")" "$load" >"$3/$1-$2.json"
  stop_all
}

case "${1:-run}" in
  run)
    trap stop_all EXIT
    build
    docker network inspect $P >/dev/null 2>&1 || docker network create $P >/dev/null
    stop_all
    seed
    out="$HERE/results/$(date +%Y%m%d-%H%M%S)"
    mkdir -p "$out"
    n=0
    for b in $ROUNDS; do
      n=$((n + 1))
      pass $n "$b" "$out"
    done
    node "$HERE/report.mjs" "$out"
    ;;
  report) node "$HERE/report.mjs" "$(find "$HERE/results" -mindepth 1 -maxdepth 1 -type d | sort | tail -1)" ;;
  clean)
    stop_all
    docker volume rm $P-seed $P-data $P-filling >/dev/null 2>&1 || true
    docker network rm $P >/dev/null 2>&1 || true
    docker image rm $P-java $P-dotnet >/dev/null 2>&1 || true
    ;;
  *)
    echo "usage: $0 [run|report|clean]" >&2
    exit 2
    ;;
esac
