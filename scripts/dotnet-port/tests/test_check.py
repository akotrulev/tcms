import io
import shutil
from pathlib import Path

import pytest

import _tsv
import check
import inventory

FIXTURES = Path(__file__).resolve().parent / "fixtures"


@pytest.fixture
def repo(tmp_path: Path) -> Path:
    shutil.copytree(FIXTURES, tmp_path, dirs_exist_ok=True)
    assert inventory.main(["--root", str(tmp_path)]) == 0
    cs(tmp_path, "src/Tcms.Http/Contract/ContractModels.g.cs",
       "namespace Tcms.Http.Contract;\npublic partial record Widget;\npublic partial record Part;\n")
    return tmp_path


def ledger(repo: Path) -> Path:
    return repo / "backend-dotnet/port/ledger.tsv"


def set_row(repo: Path, java_type: str, disposition: str, dotnet: str = "", note: str = "") -> None:
    lines = ledger(repo).read_text().splitlines()
    out = []
    for line in lines:
        cells = line.split("\t")
        if cells[0] == java_type:
            line = "\t".join([cells[0], cells[1], disposition, dotnet, note])
        out.append(line)
    ledger(repo).write_text("\n".join(out) + "\n")


def cs(repo: Path, rel: str, text: str) -> None:
    path = repo / "backend-dotnet" / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text)


def run(repo: Path, *args: str) -> tuple[int, str]:
    buf = io.StringIO()
    modules = None
    strict = "--strict" in args
    for a in args:
        if a.startswith("--module="):
            modules = a.split("=", 1)[1].split(",")
    return check.run(repo, modules, strict, out=buf), buf.getvalue()


def test_a_fresh_inventory_passes_and_prints_module_counts_and_unmapped_operations(repo: Path):
    code, out = run(repo)
    assert code == 0
    assert "demo" in out and "total" in out
    assert "7/8 contract operations have a Java method" in out
    assert "no Java method: DELETE /widgets/{widgetId} (deleteWidget)" in out


def test_the_generated_pre_fill_names_contract_models_that_must_exist(repo: Path):
    (repo / "backend-dotnet/src/Tcms.Http/Contract/ContractModels.g.cs").write_text(
        "namespace Tcms.Http.Contract;\npublic partial record Widget;\n")
    code, out = run(repo)
    assert code == 1
    assert "generated names Tcms.Http.Contract.Part, declared nowhere" in out


def test_strict_fails_on_pending_and_on_a_done_row_with_no_dotnet_type(repo: Path):
    set_row(repo, "com.tcms.demo.Widget", "generated")
    code, out = run(repo, "--strict")
    assert code == 1
    assert "pending: com.tcms.demo.WidgetEntity" in out
    assert "generated with no dotnet_type: com.tcms.demo.Widget" in out


def test_a_java_type_with_no_ledger_row_fails(repo: Path):
    lines = [l for l in ledger(repo).read_text().splitlines() if not l.startswith("com.tcms.demo.WidgetService\t")]
    ledger(repo).write_text("\n".join(lines) + "\n")
    code, out = run(repo)
    assert code == 1
    assert "no ledger row: com.tcms.demo.WidgetService" in out


def test_a_done_row_must_name_a_declared_csharp_type(repo: Path):
    set_row(repo, "com.tcms.demo.WidgetEntity", "scaffolded", "Tcms.Demo.Persistence.Widget")
    code, out = run(repo)
    assert code == 1
    assert "scaffolded names Tcms.Demo.Persistence.Widget, declared nowhere" in out

    cs(repo, "src/Tcms.Demo/Persistence/Widget.cs",
       "// class Decoy {}\nnamespace Tcms.Demo.Persistence;\n\npublic sealed class Widget\n{\n}\n")
    assert run(repo)[0] == 0


def test_csharp_declarations_namespaces_nesting_generics_and_comments(repo: Path):
    cs(repo, "src/Tcms.Http/Contract/ContractModels.g.cs", """
namespace Tcms.Http.Contract
{
    /* record Ghost(int A); */
    public partial record Widget(string Name)
    {
        public sealed record class Part(int Id);
        public enum Size { Small, Large }
    }
    public readonly record struct Page<T>(T Item);
    public interface IThing { }
}
""")
    cs(repo, "tests/Tcms.Demo.UnitTests/obj/Generated.cs", "namespace X; class Hidden {}")
    declared = check.csharp_declarations(repo)
    assert {"Tcms.Http.Contract.Widget", "Tcms.Http.Contract.Part", "Tcms.Http.Contract.Size",
            "Tcms.Http.Contract.Page", "Tcms.Http.Contract.IThing"} <= declared
    assert "Tcms.Http.Contract.Ghost" not in declared
    assert "X.Hidden" not in declared
    assert check.is_declared("Tcms.Http.Contract.Widget.Part", declared)
    assert check.is_declared("Tcms.Http.Contract.Page<T>", declared)
    assert check.is_declared("Tcms.Http.Contract.Widget+Size", declared)
    assert not check.is_declared("Tcms.Http.Contract.Missing", declared)


def test_dropped_needs_a_note(repo: Path):
    set_row(repo, "com.tcms.demo.WidgetRepository", "dropped")
    code, out = run(repo)
    assert code == 1
    assert "dropped with no note: com.tcms.demo.WidgetRepository" in out
    set_row(repo, "com.tcms.demo.WidgetRepository", "dropped", note="Spring Data interface; queries ported into WidgetService")
    assert run(repo)[0] == 0


def test_an_unknown_disposition_and_a_duplicate_row_fail(repo: Path):
    set_row(repo, "com.tcms.demo.WidgetService", "done")
    with ledger(repo).open("a") as fh:
        fh.write("com.tcms.demo.Widget\tdemo\tpending\t\t\n")
    code, out = run(repo)
    assert code == 1
    assert "unknown disposition 'done': com.tcms.demo.WidgetService" in out
    assert "2 ledger rows: com.tcms.demo.Widget" in out


def test_module_filter_scopes_failures_and_rejects_an_unknown_module(repo: Path, capsys):
    assert run(repo, "--strict", "--module=demo")[0] == 1
    assert check.run(repo, ["nosuch"], False, out=io.StringIO()) == 2
    assert "unknown module(s) nosuch" in capsys.readouterr().err


def test_strict_passes_once_every_row_is_accounted_for(repo: Path):
    cs(repo, "src/Tcms.Demo/All.cs", "namespace Tcms.Demo;\npublic class Done {}\n")
    for r in _tsv.read(ledger(repo)):
        set_row(repo, r["java_type"], "ported", "Tcms.Demo.Done")
    code, out = run(repo, "--strict", "--module=demo")
    assert code == 0, out
    assert "ok (strict)" in out


def test_a_missing_inventory_is_a_usage_error(tmp_path: Path):
    assert check.run(tmp_path, None, False, out=io.StringIO()) == 2


def test_main_parses_a_comma_list(repo: Path, capsys):
    assert check.main(["--root", str(repo), "--module", "demo, ", "--strict"]) == 1
    assert "pending:" in capsys.readouterr().out
