# /// script
# requires-python = ">=3.12"
# dependencies = [
#   "tree-sitter==0.27.0",
#   "tree-sitter-java==0.23.5",
#   "pyyaml==6.0.5",
# ]
# ///
"""Plain tab-separated files: one header line, no quoting. A value never holds a tab or a newline."""

from __future__ import annotations

from pathlib import Path

LEDGER_COLUMNS = ["java_type", "module", "disposition", "dotnet_type", "note"]
DISPOSITIONS = ("pending", "ported", "generated", "scaffolded", "dropped")
DONE = ("ported", "generated", "scaffolded")


def clean(value: object) -> str:
    return " ".join(str(value).replace("\t", " ").splitlines()) if value is not None else ""


def write(path: Path, columns: list[str], rows: list[list[object]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    lines = ["\t".join(columns)] + ["\t".join(clean(v) for v in r) for r in rows]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def read(path: Path) -> list[dict[str, str]]:
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines:
        return []
    header = lines[0].split("\t")
    out = []
    for line in lines[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        cells += [""] * (len(header) - len(cells))
        out.append(dict(zip(header, cells)))
    return out


def merge_ledger(path: Path, new_rows: list[list[str]]) -> int:
    """Appends a row for each java_type the ledger lacks. Existing lines are kept byte for byte, in
    their order: the ledger is hand-kept, and this never rewrites a row. Returns how many were added."""
    if path.exists():
        text = path.read_text(encoding="utf-8")
        known = {r["java_type"] for r in read(path)}
    else:
        text = "\t".join(LEDGER_COLUMNS) + "\n"
        known = set()
    if text and not text.endswith("\n"):
        text += "\n"
    added = [r for r in new_rows if r[0] not in known]
    text += "".join("\t".join(clean(v) for v in r) + "\n" for r in added)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")
    return len(added)
