from pathlib import Path

import _java

DEMO = Path(__file__).resolve().parent / "fixtures/backend/src/main/java/com/tcms/demo"


def parsed(*names: str) -> list[_java.JavaFile]:
    return _java.parse_all([DEMO / n for n in names])


def one(name: str) -> _java.JavaFile:
    return parsed(name)[0]


def test_nested_record_types_carry_their_enclosing_names():
    types = {t.fqn: t for t in one("WidgetViews.java").types}
    assert list(types) == [
        "com.tcms.demo.Widget",
        "com.tcms.demo.Widget.Part",
        "com.tcms.demo.Widget.Part.Size",
        "com.tcms.demo.Widget.Unlisted",
    ]
    assert [types[f].decl for f in types] == ["record", "record", "enum", "record"]
    assert types["com.tcms.demo.Widget.Part.Size"].chain == "Widget.Part.Size"
    assert types["com.tcms.demo.Widget.Part"].line == 9


def test_code_lines_drop_comments_blanks_package_and_imports_and_belong_to_the_innermost_type():
    types = {t.name: t for t in one("WidgetViews.java").types}
    # Widget: its declaration line and its closing brace. Part: declaration + closing brace.
    assert types["Widget"].code_lines == 2
    assert types["Part"].code_lines == 2
    assert types["Size"].code_lines == 1
    assert types["Unlisted"].code_lines == 2
    assert _java.code_lines_of_file(one("WidgetViews.java")) == 7


def test_entity_annotations_and_a_commented_out_annotation_is_not_code():
    entity = one("WidgetEntity.java").types[0]
    assert entity.annotations == ["Entity", "Table"]
    # 20 lines from @Entity to the closing brace; 5 blanks and the block comment are not code.
    assert entity.code_lines == 14


def test_supertypes_are_simple_names_without_generics():
    repo = one("WidgetRepository.java").types[0]
    assert repo.decl == "interface"
    assert repo.supertypes == ["JpaRepository"]
    assert repo.annotations == ["Transactional"]


def test_class_and_method_mappings_and_a_comment_is_never_a_mapping():
    mappings = {m.method_name: m for m in one("WidgetController.java").mappings}
    assert set(mappings) == {"list", "update", "either", "ping"}
    assert mappings["list"].http_methods == ["GET"]
    assert mappings["list"].full_paths() == ["/api/v1/projects/{id}/widgets"]
    # path = CONSTANT resolves through the class's own String field
    assert mappings["update"].full_paths() == ["/api/v1/widgets/{id}"]
    assert mappings["update"].http_methods == ["PATCH"]
    # value = {"/a", "/b"} — one mapping, two paths
    assert mappings["either"].full_paths() == ["/api/v1/widgets/a", "/api/v1/widgets/b"]
    assert mappings["list"].java_method() == "WidgetController#list"


def test_a_mapping_without_a_path_is_the_class_path_and_request_mapping_method_is_read():
    mappings = {m.method_name: m for m in one("GadgetController.java").mappings}
    assert mappings["list"].full_paths() == ["/api/v1/gadgets"]
    assert mappings["upload"].full_paths() == ["/api/v1/gadgets"]
    assert mappings["upload"].http_methods == ["POST"]
    assert mappings["reset"].http_methods == ["PUT"]
    assert mappings["reset"].full_paths() == ["/api/v1/gadgets/{gadgetId}/reset"]


def test_query_annotations_jpql_and_native_and_the_commented_query_is_skipped():
    queries = one("WidgetRepository.java").queries
    assert [(q.java_method, q.native, q.sql) for q in queries] == [
        ("WidgetRepository#findNamed", False, "SELECT w FROM WidgetEntity w WHERE w.name = :name"),
        ("WidgetRepository#idsStartingWith", True, "SELECT id FROM widget WHERE name LIKE :prefix || '%'"),
    ]
    assert queries[0].line == 13


def test_native_and_jdbc_calls_resolve_constants_and_locals_and_report_what_they_cannot():
    queries = one("WidgetService.java").queries
    rows = [(q.java_method, q.native, q.sql, q.source) for q in queries]
    assert rows == [
        ("WidgetService#count", True, "SELECT count(*) FROM widget", "createNativeQuery"),
        ("WidgetService#named", True, "SELECT id FROM widget WHERE name = :name", "createNativeQuery"),
        ("WidgetService#jpql", False, "SELECT w FROM WidgetEntity w", "createQuery"),
        ("WidgetService#formatted", True, "SELECT %s FROM widget", "createNativeQuery"),
        ("WidgetService#tag", True, "${query}", "jdbc"),
    ]
    # the line of the call itself, not of the receiver chain above it
    assert queries[1].line == 28


def test_a_constant_of_another_parsed_file_resolves_through_class_dot_name(tmp_path):
    (tmp_path / "Sql.java").write_text('package x; final class Sql { static final String ALL = "SELECT 1"; }')
    (tmp_path / "Use.java").write_text(
        "package x; class Use { void m() { em.createNativeQuery(Sql.ALL + \" -- x\"); } }")
    files = _java.parse_all([tmp_path / "Sql.java", tmp_path / "Use.java"])
    assert files[1].queries[0].sql == "SELECT 1 -- x"


def test_join_paths():
    assert _java.join_paths("/api/v1", "") == "/api/v1"
    assert _java.join_paths("/api/v1/", "/x/") == "/api/v1/x"
    assert _java.join_paths("", "") == "/"
