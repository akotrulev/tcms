#!/usr/bin/env bash
# Integrate master into a plan branch before its whole-set gate (G1), when plans run in parallel
# worktrees under Plan Queue. See docs/specs/parallel-work-rules.md, "Plans in parallel".
#
#   scripts/plan-integrate.sh <NNN> start   record the plan's own diff, merge master, renumber the
#                                           plan's migrations if needed
#   scripts/plan-integrate.sh <NNN> lock    take the machine-wide stack lock, before the steps that
#                                           bring the compose stack up on fixed ports (the walk, the
#                                           telemetry smoke); the test runs need no lock
#   scripts/plan-integrate.sh <NNN> done    release the lock and drop the recorded refs
#
# `start` is safe to run again: after a conflict you resolved, or after a fix, it carries on from
# where it stopped. Exit 0 = integrated; 3 = conflicts wait for you.
set -euo pipefail

plan="${1:?usage: plan-integrate.sh <NNN> start|lock|done}"
cmd="${2:?usage: plan-integrate.sh <NNN> start|lock|done}"
[[ "$plan" =~ ^[0-9]{3}$ ]] || { echo "plan must be three digits, got '$plan'" >&2; exit 2; }

root="$(git rev-parse --show-toplevel)"
cd "$root"
common="$(cd "$(git rev-parse --git-common-dir)" && pwd)"
lock="$common/plan-queue-stack.lock"
base_ref="refs/plan-queue/$plan/base"
head_ref="refs/plan-queue/$plan/head"
mig_dir="backend/db/migrations"

holder() { cat "$lock/owner" 2>/dev/null || true; }

acquire() {
  while ! mkdir "$lock" 2>/dev/null; do
    local h; h="$(holder)"
    if [[ -z "$h" ]]; then sleep 5; continue; fi            # being written this instant
    local hplan hpath hsince
    read -r hplan hpath hsince <<<"$h"
    if [[ "$hplan" == "$plan" ]]; then echo "stack lock: already held by $plan"; return 0; fi
    local age=$(( $(date +%s) - ${hsince:-0} ))
    if [[ ! -d "$hpath" || $age -gt 28800 ]]; then
      echo "stack lock: stale (plan $hplan, $hpath, ${age}s old), taking it over"
      rm -rf "$lock"; continue
    fi
    echo "stack lock: held by plan $hplan for ${age}s; waiting"
    sleep 120
  done
  echo "$plan $root $(date +%s)" >"$lock/owner"
  echo "stack lock: held by $plan"
}

release() {
  local h; h="$(holder)"
  if [[ "${h%% *}" == "$plan" ]]; then rm -rf "$lock"; echo "stack lock: released"; fi
}

vnum() { sed -E 's#.*/V([0-9]+)__.*#\1#' <<<"$1"; }

case "$cmd" in
start)
  branch="$(git rev-parse --abbrev-ref HEAD)"
  [[ "$branch" != "master" ]] || { echo "on master: integration is for a plan branch" >&2; exit 2; }

  if ! git show-ref -q --verify "$base_ref"; then
    git update-ref "$base_ref" "$(git merge-base HEAD master)"
    git update-ref "$head_ref" HEAD
    echo "recorded the plan's own diff: $base_ref .. $head_ref"
  fi

  if git rev-parse -q --verify MERGE_HEAD >/dev/null; then
    if [[ -n "$(git diff --name-only --diff-filter=U)" ]]; then
      echo "a merge of master is still unresolved:"; git diff --name-only --diff-filter=U
      exit 3
    fi
    git commit --no-edit
  elif ! git merge-base --is-ancestor master HEAD; then
    if ! git merge --no-ff --no-edit -m "plan-queue: integrate master into $plan (G1)" master; then
      echo
      echo "CONFLICTS — resolve, then run this command again:"
      git diff --name-only --diff-filter=U
      cat <<'EOF'

- docs/specs/openapi.yaml: keep both sides' operations and schemas.
- Generated files (frontend/src/api/schema.d.ts, packages/client/src/schema.ts,
  backend/src/Tcms.Http/Contract/ContractModels.g.cs): never hand-merge. Take either side, then
  regenerate all three from the resolved contract (gen:api in frontend/ and packages/client/,
  dotnet run --project backend/tools/Tcms.ContractGen), and git add them.
- Code: keep both sides' behaviour. The whole set that follows runs both plans' tests.
- A conflict you cannot resolve keeping both: stop with PLAN_QUEUE: BLOCKED integration conflict in <files>.
EOF
      exit 3
    fi
  else
    echo "master is already merged in"
  fi

  # The plan's own migrations, renumbered past everything master holds (DbUp applies a late,
  # lower number without complaint on a database that already has the higher one).
  own="$(git diff --name-only --diff-filter=A "$base_ref" "$head_ref" -- "$mig_dir" | sort -V || true)"
  if [[ -n "$own" ]]; then
    master_max="$(git ls-tree --name-only master "$mig_dir/" | sed -nE 's#.*/V([0-9]+)__.*#\1#p' | sort -n | tail -1)"
    next=$(( master_max + 1 ))
    while read -r old; do
      [[ -z "$old" ]] && continue
      cur="$old"
      [[ -f "$cur" ]] || cur="$(ls "$mig_dir"/V*__"${old#*__}" 2>/dev/null | head -1 || true)"
      [[ -n "$cur" && -f "$cur" ]] || { echo "migration $old is gone from the tree" >&2; exit 2; }
      n="$(vnum "$cur")"
      if (( n <= master_max )); then
        new="$mig_dir/V${next}__${cur#*__}"
        git mv "$cur" "$new"
        echo "RENUMBERED $cur -> $new (master holds V$master_max). Fix every reference to V${n}__:"
        git grep -n "V${n}__" -- backend frontend packages docs/specs "docs/plans/$plan-*.md" || true
        next=$(( next + 1 ))
      else
        echo "migration $cur stays: above master's V$master_max"
        (( n >= next )) && next=$(( n + 1 ))
      fi
    done <<<"$own"
  fi
  echo "integrated. Before the compose stack comes up: scripts/plan-integrate.sh $plan lock"
  ;;
lock)
  acquire
  ;;
done)
  release
  git update-ref -d "$base_ref" 2>/dev/null || true
  git update-ref -d "$head_ref" 2>/dev/null || true
  ;;
*)
  echo "unknown command '$cmd' (start|lock|done)" >&2; exit 2 ;;
esac
