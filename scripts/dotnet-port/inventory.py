# /// script
# requires-python = ">=3.12"
# dependencies = [
#   "tree-sitter==0.27.0",
#   "tree-sitter-java==0.23.5",
#   "pyyaml==6.0.5",
# ]
# ///
"""Inventory the Java backend for the .NET port (plan 025 §7).

Writes, under backend-dotnet/port/:
  java-inventory.tsv  one row per Java type in backend/src/{main,test}/java, nested types included
  endpoint-map.tsv    one row per contract operation (section `contract`), then one per Java
                      mapping the contract lacks (section `java_only`)
  queries.tsv         one row per @Query, createNativeQuery, createQuery (JPQL) and JDBC SQL call
                      in backend/src/main/java
and ADDS a ledger.tsv row for each Java type it has no row for. It never rewrites an existing row.

Usage: uv run scripts/dotnet-port/inventory.py [--root <repo>]
Never fails on a gap: an operation with no Java method is a row with an empty java_method.
"""

from __future__ import annotations

import argparse
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import _contract  # noqa: E402
import _java  # noqa: E402
import _tsv  # noqa: E402

INVENTORY_COLUMNS = ["java_type", "kind", "module", "file", "line", "code_lines", "contract_schema"]
ENDPOINT_COLUMNS = ["section", "method", "path", "operation_id", "java_method", "file:line"]
QUERY_COLUMNS = ["java_method", "module", "native", "file:line", "sql"]

CONTROLLER = {"RestController", "Controller", "RestControllerAdvice", "ControllerAdvice"}
ENTITY = {"Entity", "Embeddable", "MappedSuperclass"}
REPOSITORY_SUPERS = {
    "Repository", "CrudRepository", "ListCrudRepository", "JpaRepository", "PagingAndSortingRepository",
    "ListPagingAndSortingRepository", "JpaSpecificationExecutor", "QueryByExampleExecutor",
}
CONFIG = {"Configuration", "ConfigurationProperties", "AutoConfiguration", "SpringBootApplication",
          "EnableWebSecurity", "EnableMethodSecurity", "EnableScheduling", "EnableAsync"}
SERVICE = {"Service", "Component"}

MAIN = Path("backend/src/main/java")
TEST = Path("backend/src/test/java")
PORT = Path("backend-dotnet/port")
CONTRACT = Path("docs/specs/openapi.yaml")
# B1's generated contract models (D15): one C# type per `components.schemas` name, in this namespace.
CONTRACT_NAMESPACE = "Tcms.Http.Contract"


def module_of(package: str) -> str:
    parts = package.split(".")
    if parts[:2] != ["com", "tcms"]:
        return "other"
    return parts[2] if len(parts) > 2 else "root"


def kind_of(t: _java.TypeDecl, is_test: bool) -> str:
    """Annotations first, then supertypes, then the declaration itself."""
    ann = set(t.annotations)
    if is_test:
        return "test"
    if ann & CONTROLLER:
        return "controller"
    if ann & ENTITY:
        return "entity"
    if "Repository" in ann or (t.decl == "interface" and set(t.supertypes) & REPOSITORY_SUPERS):
        return "repository"
    if ann & CONFIG:
        return "config"
    if ann & SERVICE:
        return "service"
    if t.decl == "record":
        return "record"
    if t.decl == "enum":
        return "enum"
    if t.decl in ("interface", "annotation"):
        return "interface"
    return "other"


def java_files(root: Path, rel: Path) -> list[Path]:
    base = root / rel
    return sorted(base.rglob("*.java")) if base.exists() else []


def build(root: Path) -> dict:
    main_paths = java_files(root, MAIN)
    test_paths = java_files(root, TEST)
    files = _java.parse_all(main_paths + test_paths)
    main_set = set(main_paths)
    contract = _contract.read_contract(root / CONTRACT)

    inventory: list[list[object]] = []
    kinds: Counter[str] = Counter()
    for f in files:
        is_test = f.path not in main_set
        rel = f.path.relative_to(root).as_posix()
        for t in f.types:
            kind = kind_of(t, is_test)
            kinds[kind] += 1
            schema = t.name if (kind == "record" and t.name in contract.schemas) else ""
            inventory.append([t.fqn, kind, module_of(f.package), rel, t.line, t.code_lines, schema])

    endpoints, mapped, java_only = endpoint_map(root, [f for f in files if f.path in main_set], contract)

    queries: list[list[object]] = []
    for f in files:
        if f.path not in main_set:
            continue
        rel = f.path.relative_to(root).as_posix()
        for q in f.queries:
            queries.append([q.java_method, module_of(f.package), "y" if q.native else "n", f"{rel}:{q.line}", q.sql])

    view_near = sum(1 for r in inventory if r[1] == "record" and not r[6]
                    and r[0].endswith("View") and r[0].rsplit(".", 1)[-1][:-4] in contract.schemas)
    enum_matches = sum(1 for r in inventory if r[1] == "enum" and r[0].rsplit(".", 1)[-1] in contract.schemas)
    ledger_rows = [
        [r[0], r[2], "generated", f"{CONTRACT_NAMESPACE}.{r[6]}", ""] if r[6] else [r[0], r[2], "pending", "", ""]
        for r in inventory
    ]
    return {
        "inventory": inventory, "kinds": kinds, "endpoints": endpoints, "mapped": mapped,
        "operations": len(contract.operations), "java_only": java_only, "queries": queries,
        "ledger_rows": ledger_rows, "view_near": view_near, "enum_matches": enum_matches, "main_types": sum(1 for r in inventory if r[1] != "test"),
    }


def endpoint_map(root: Path, files: list[_java.JavaFile], contract: _contract.Contract):
    """Contract operations matched to Java mappings on (method, path with variables by position)."""
    prefix = contract.server
    java: dict[tuple[str, str], list[tuple[str, str, str]]] = {}
    for f in files:
        rel = f.path.relative_to(root).as_posix()
        for m in f.mappings:
            for full in m.full_paths():
                for verb in m.http_methods:
                    key = (verb, _contract.match_key(full, prefix))
                    java.setdefault(key, []).append((m.java_method(), f"{rel}:{m.line}", full))
    used: set[tuple[str, str]] = set()
    rows: list[list[object]] = []
    mapped = 0
    for op in contract.operations:
        path_key = _contract.match_key(op.path)
        hits = java.get((op.method, path_key), []) + java.get(("ANY", path_key), [])
        if hits:
            mapped += 1
            used.add((op.method, path_key))
            if java.get(("ANY", path_key)):
                used.add(("ANY", path_key))
        rows.append(["contract", op.method, op.path, op.operation_id,
                     "; ".join(h[0] for h in hits), "; ".join(h[1] for h in hits)])
    java_only = 0
    for (verb, key), hits in sorted(java.items()):
        if (verb, key) in used:
            continue
        for h in hits:
            rows.append(["java_only", verb, h[2], "", h[0], h[1]])
            java_only += 1
    return rows, mapped, java_only


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2],
                    help="repository root (default: this checkout)")
    args = ap.parse_args(argv)
    root = args.root.resolve()
    if not (root / CONTRACT).exists() or not (root / MAIN).exists():
        print(f"error: {root} has no {CONTRACT} or {MAIN}; pass --root <repo>", file=sys.stderr)
        return 2

    out = build(root)
    port = root / PORT
    _tsv.write(port / "java-inventory.tsv", INVENTORY_COLUMNS, out["inventory"])
    _tsv.write(port / "endpoint-map.tsv", ENDPOINT_COLUMNS, out["endpoints"])
    _tsv.write(port / "queries.tsv", QUERY_COLUMNS, out["queries"])
    added = _tsv.merge_ledger(port / "ledger.tsv", out["ledger_rows"])

    inv = out["inventory"]
    print(f"java types: {len(inv)} (main {out['main_types']}, test {len(inv) - out['main_types']})")
    print("  by kind: " + ", ".join(f"{k} {n}" for k, n in sorted(out["kinds"].items())))
    print(f"  code lines: main {sum(r[5] for r in inv if r[1] != 'test')}, "
          f"test {sum(r[5] for r in inv if r[1] == 'test')}")
    print(f"  records matching a contract schema: {sum(1 for r in inv if r[6])} (pre-filled generated)")
    print(f"  not pre-filled, for a module plan to confirm: {out['view_near']} records named <Schema>View, "
          f"{out['enum_matches']} enums named as a schema")
    print(f"endpoint map: {out['mapped']}/{out['operations']} contract operations mapped, "
          f"{out['operations'] - out['mapped']} unmapped, {out['java_only']} java_only mappings")
    native = sum(1 for q in out["queries"] if q[2] == "y")
    print(f"queries: {len(out['queries'])} (native {native}, JPQL {len(out['queries']) - native})")
    print(f"ledger: {added} rows added")
    return 0


if __name__ == "__main__":
    sys.exit(main())
