import shutil
from pathlib import Path

import pytest

import _contract
import _tsv
import inventory

FIXTURES = Path(__file__).resolve().parent / "fixtures"


@pytest.fixture
def repo(tmp_path: Path) -> Path:
    shutil.copytree(FIXTURES, tmp_path, dirs_exist_ok=True)
    return tmp_path


def port(repo: Path, name: str) -> list[dict[str, str]]:
    return _tsv.read(repo / "backend-dotnet/port" / name)


def test_contract_operations_and_schemas():
    c = _contract.read_contract(FIXTURES / "docs/specs/openapi.yaml")
    assert c.server == "/api/v1"
    assert len(c.operations) == 8
    assert _contract.Operation("GET", "/widgets/a", "") in c.operations
    assert c.schemas == {"Widget", "Part", "Size"}


def test_match_key_strips_the_server_prefix_and_compares_variables_by_position():
    assert _contract.match_key("/api/v1/cases/{id}", "/api/v1") == _contract.match_key("/cases/{caseId}")
    assert _contract.match_key("/api/v1", "/api/v1") == "/"
    assert _contract.match_key("/api/v10/x", "/api/v1") == "/api/v10/x"
    assert _contract.match_key("/a/{x}/b/") == "/a/{}/b"


def test_inventory_rows_kinds_modules_and_contract_schema(repo: Path, capsys):
    assert inventory.main(["--root", str(repo)]) == 0
    rows = {r["java_type"]: r for r in port(repo, "java-inventory.tsv")}
    kinds = {t: r["kind"] for t, r in rows.items()}
    assert kinds == {
        "com.tcms.demo.GadgetController": "controller",
        "com.tcms.demo.WidgetController": "controller",
        "com.tcms.demo.WidgetEntity": "entity",
        "com.tcms.demo.WidgetRepository": "repository",
        "com.tcms.demo.WidgetService": "service",
        "com.tcms.demo.Widget": "record",
        "com.tcms.demo.Widget.Part": "record",
        "com.tcms.demo.Widget.Part.Size": "enum",
        "com.tcms.demo.Widget.Unlisted": "record",
        "com.tcms.demo.WidgetServiceTest": "test",
        "com.tcms.demo.WidgetServiceTest.Seed": "test",
    }
    assert {r["module"] for r in rows.values()} == {"demo"}
    # only records match a schema by simple name; the enum Size is not pre-filled
    assert {t: r["contract_schema"] for t, r in rows.items() if r["contract_schema"]} == {
        "com.tcms.demo.Widget": "Widget",
        "com.tcms.demo.Widget.Part": "Part",
    }
    assert rows["com.tcms.demo.WidgetEntity"]["file"] == "backend/src/main/java/com/tcms/demo/WidgetEntity.java"
    assert rows["com.tcms.demo.WidgetEntity"]["line"] == "9"
    out = capsys.readouterr().out
    assert "7/8 contract operations mapped, 1 unmapped, 1 java_only" in out


def test_endpoint_map_one_row_per_operation_then_java_only(repo: Path):
    inventory.main(["--root", str(repo)])
    rows = port(repo, "endpoint-map.tsv")
    contract = {(r["method"], r["path"]): r for r in rows if r["section"] == "contract"}
    assert len(contract) == 8
    # {id} in Java, {projectId} in the contract: matched by position
    assert contract[("GET", "/projects/{projectId}/widgets")]["java_method"] == "WidgetController#list"
    assert contract[("PATCH", "/widgets/{widgetId}")]["java_method"] == "WidgetController#update"
    assert contract[("GET", "/widgets/a")]["java_method"] == "WidgetController#either"
    assert contract[("GET", "/widgets/b")]["java_method"] == "WidgetController#either"
    assert contract[("GET", "/widgets/a")]["operation_id"] == ""
    # a bare @PostMapping is the class path
    assert contract[("POST", "/gadgets")]["java_method"] == "GadgetController#upload"
    assert contract[("POST", "/gadgets")]["file:line"] == "backend/src/main/java/com/tcms/demo/GadgetController.java:18"
    # report, never guess: no Java method is an empty cell
    assert contract[("DELETE", "/widgets/{widgetId}")]["java_method"] == ""
    assert contract[("PUT", "/gadgets/{id}/reset")]["java_method"] == "GadgetController#reset"
    java_only = [r for r in rows if r["section"] == "java_only"]
    assert [(r["method"], r["path"], r["java_method"]) for r in java_only] == [
        ("GET", "/api/v1/internal/ping", "WidgetController#ping"),
    ]
    assert [r["section"] for r in rows] == ["contract"] * 8 + ["java_only"]


def test_queries_are_main_code_only_with_native_flag(repo: Path):
    inventory.main(["--root", str(repo)])
    rows = port(repo, "queries.tsv")
    assert [(r["java_method"], r["native"]) for r in rows] == [
        ("WidgetRepository#findNamed", "n"),
        ("WidgetRepository#idsStartingWith", "y"),
        ("WidgetService#count", "y"),
        ("WidgetService#named", "y"),
        ("WidgetService#jpql", "n"),
        ("WidgetService#formatted", "y"),
        ("WidgetService#tag", "y"),
    ]
    assert all(r["module"] == "demo" for r in rows)
    assert rows[0]["file:line"] == "backend/src/main/java/com/tcms/demo/WidgetRepository.java:13"


def test_ledger_is_seeded_then_only_ever_appended_to(repo: Path):
    inventory.main(["--root", str(repo)])
    ledger_path = repo / "backend-dotnet/port/ledger.tsv"
    seeded = {r["java_type"]: r for r in _tsv.read(ledger_path)}
    assert len(seeded) == 11
    assert seeded["com.tcms.demo.Widget"]["disposition"] == "generated"
    assert seeded["com.tcms.demo.Widget"]["dotnet_type"] == "Tcms.Http.Contract.Widget"
    assert seeded["com.tcms.demo.WidgetEntity"]["disposition"] == "pending"

    # a hand edit, in a hand-chosen order, survives byte for byte
    text = ledger_path.read_text()
    edited = text.replace("com.tcms.demo.WidgetEntity\tdemo\tpending\t\t",
                          "com.tcms.demo.WidgetEntity\tdemo\tscaffolded\tTcms.Demo.Widget\t")
    assert edited != text
    ledger_path.write_text(edited)
    (repo / "backend/src/main/java/com/tcms/demo/Extra.java").write_text("package com.tcms.demo; class Extra {}\n")

    inventory.main(["--root", str(repo)])
    after = ledger_path.read_text()
    assert after.startswith(edited)
    assert after[len(edited):] == "com.tcms.demo.Extra\tdemo\tpending\t\t\n"


def test_missing_inputs_exit_2(tmp_path: Path, capsys):
    assert inventory.main(["--root", str(tmp_path)]) == 2
    assert "pass --root" in capsys.readouterr().err
