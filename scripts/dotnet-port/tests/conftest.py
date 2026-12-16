"""Makes the scripts' pinned dependencies importable under `uv run --with pytest pytest …`.

That command gives pytest an environment holding pytest only. The scripts pin tree-sitter,
tree-sitter-java and pyyaml in their PEP 723 blocks, so this reads the pins from `_java.py` (one
source) and installs them with `uv pip install --target` into a cache directory keyed on the pins and
the interpreter, then puts that directory on `sys.path`. A second run reuses the directory.
"""

from __future__ import annotations

import hashlib
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
SCRIPTS = HERE.parent

if sys.version_info < (3, 12):
    raise SystemExit("scripts/dotnet-port needs Python >= 3.12: "
                     "uv run --python 3.12 --with pytest pytest scripts/dotnet-port/tests -q")


def _pins() -> list[str]:
    text = (SCRIPTS / "_java.py").read_text(encoding="utf-8")
    block = re.search(r"^# /// script\n(.*?)^# ///$", text, re.MULTILINE | re.DOTALL)
    if block is None:
        raise SystemExit("scripts/dotnet-port/_java.py has no PEP 723 block")
    deps = re.search(r"dependencies = \[(.*?)\]", block.group(1), re.DOTALL)
    return re.findall(r'"([^"]+)"', deps.group(1)) if deps else []


def _ensure_deps() -> None:
    try:
        import tree_sitter  # noqa: F401
        import tree_sitter_java  # noqa: F401
        import yaml  # noqa: F401
        return
    except ImportError:
        pass
    pins = _pins()
    key = hashlib.sha256(("|".join(pins) + sys.version).encode()).hexdigest()[:16]
    target = Path(tempfile.gettempdir()) / f"tcms-dotnet-port-deps-{key}"
    if not (target / ".complete").exists():
        uv = shutil.which("uv")
        if uv is None:
            raise SystemExit("uv is not on PATH; it installs the pinned tree-sitter/pyyaml for these tests")
        shutil.rmtree(target, ignore_errors=True)
        subprocess.run([uv, "pip", "install", "--quiet", "--python", sys.executable, "--target", str(target), *pins],
                       check=True)
        (target / ".complete").write_text("\n".join(pins), encoding="utf-8")
    sys.path.insert(0, str(target))


_ensure_deps()
sys.path.insert(0, str(SCRIPTS))
