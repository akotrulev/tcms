# /// script
# requires-python = ">=3.12"
# dependencies = [
#   "tree-sitter==0.27.0",
#   "tree-sitter-java==0.23.5",
#   "pyyaml==6.0.5",
# ]
# ///
"""The REST contract's operations and schema names, read from `docs/specs/openapi.yaml`."""

from __future__ import annotations

import re
from dataclasses import dataclass
from pathlib import Path

import yaml

HTTP_METHODS = ("get", "put", "post", "delete", "options", "head", "patch", "trace")
_VAR = re.compile(r"\{[^}]*\}")


@dataclass(frozen=True)
class Operation:
    method: str  # upper case
    path: str  # as the contract spells it, relative to `servers[0].url`
    operation_id: str  # "" when the contract declares none


@dataclass
class Contract:
    server: str
    operations: list[Operation]
    schemas: set[str]


def _load(path: Path) -> dict:
    loader = getattr(yaml, "CSafeLoader", yaml.SafeLoader)
    with path.open("rb") as fh:
        return yaml.load(fh, Loader=loader)


def read_contract(path: Path) -> Contract:
    doc = _load(path)
    servers = doc.get("servers") or [{"url": ""}]
    ops: list[Operation] = []
    for p, item in (doc.get("paths") or {}).items():
        for m in HTTP_METHODS:
            op = (item or {}).get(m)
            if isinstance(op, dict):
                ops.append(Operation(m.upper(), p, str(op.get("operationId") or "")))
    schemas = set(((doc.get("components") or {}).get("schemas") or {}).keys())
    return Contract(server=str(servers[0].get("url") or ""), operations=ops, schemas=schemas)


def match_key(path: str, prefix: str = "") -> str:
    """Path variables compare by position, not by name: `/cases/{id}` == `/cases/{caseId}`."""
    if prefix and (path == prefix or path.startswith(prefix.rstrip("/") + "/")):
        path = path[len(prefix.rstrip("/")):]
    path = _VAR.sub("{}", path)
    path = re.sub(r"/+", "/", path)
    if len(path) > 1:
        path = path.rstrip("/")
    return path or "/"
