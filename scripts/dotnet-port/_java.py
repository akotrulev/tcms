# /// script
# requires-python = ">=3.12"
# dependencies = [
#   "tree-sitter==0.27.0",
#   "tree-sitter-java==0.23.5",
#   "pyyaml==6.0.5",
# ]
# ///
"""Java source facts for the .NET port, read with tree-sitter-java.

One `parse_file` call yields a file's type declarations (nesting included), its Spring MVC request
mappings and the SQL/JPQL it hands to JPA or JDBC. Comments are never read as code: everything here
walks the syntax tree, so `// @GetMapping("/x")` in a comment is not a mapping.

Nothing here guesses. A SQL fragment that is not a literal, a constant of the same file, a
`Class.CONSTANT` of another parsed file or a local variable initialised once is written `${expr}`.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from pathlib import Path

import tree_sitter_java
from tree_sitter import Language, Node, Parser

_PARSER = Parser(Language(tree_sitter_java.language()))

TYPE_NODES = {
    "class_declaration": "class",
    "record_declaration": "record",
    "interface_declaration": "interface",
    "enum_declaration": "enum",
    "annotation_type_declaration": "annotation",
}
SKIPPED_FOR_CODE = {"package_declaration", "import_declaration", "line_comment", "block_comment"}

MAPPING_METHODS = {
    "GetMapping": "GET",
    "PostMapping": "POST",
    "PutMapping": "PUT",
    "PatchMapping": "PATCH",
    "DeleteMapping": "DELETE",
}
REQUEST_MAPPING = "RequestMapping"

# Calls whose first argument is SQL (native) or JPQL. Receiver-independent JPA and JDBC names first.
JPA_NATIVE = {"createNativeQuery"}
JPA_JPQL = {"createQuery"}
JDBC_CONNECTION = {"prepareStatement", "prepareCall"}
JDBC_STATEMENT = {"execute", "executeQuery", "executeUpdate", "executeLargeUpdate", "addBatch"}
# JdbcTemplate / NamedParameterJdbcTemplate / JdbcClient, recognised by a receiver named *jdbc*.
JDBC_TEMPLATE = {
    "query", "queryForObject", "queryForList", "queryForMap", "queryForRowSet", "queryForStream",
    "update", "batchUpdate", "execute", "sql",
}
_JDBC_RECEIVER = re.compile(r"jdbc", re.IGNORECASE)


@dataclass
class TypeDecl:
    fqn: str
    name: str
    chain: str  # nested simple names without the package: Outer.Inner
    decl: str  # class | record | interface | enum | annotation
    annotations: list[str]
    supertypes: list[str]
    line: int
    end_line: int
    depth: int
    code_lines: int = 0


@dataclass
class Mapping:
    type_chain: str
    method_name: str
    http_methods: list[str]  # GET … or ANY for a @RequestMapping without method=
    class_paths: list[str]
    method_paths: list[str]
    line: int

    def java_method(self) -> str:
        return f"{self.type_chain}#{self.method_name}"

    def full_paths(self) -> list[str]:
        return [join_paths(c, m) for c in self.class_paths for m in self.method_paths]


@dataclass
class Query:
    java_method: str
    native: bool
    line: int
    sql: str
    source: str  # @Query | createNativeQuery | createQuery | jdbc


@dataclass
class JavaFile:
    path: Path
    package: str
    types: list[TypeDecl] = field(default_factory=list)
    mappings: list[Mapping] = field(default_factory=list)
    queries: list[Query] = field(default_factory=list)
    tree: object = None
    source: bytes = b""
    constants: dict[str, Node] = field(default_factory=dict)  # field name -> initializer


def join_paths(*parts: str) -> str:
    segs = [p.strip("/") for p in parts if p and p.strip("/")]
    return "/" + "/".join(segs)


def _text(node: Node | None) -> str:
    return node.text.decode("utf-8") if node is not None else ""


def _last_segment(name: str) -> str:
    return name.rsplit(".", 1)[-1]


def _modifiers(decl: Node) -> Node | None:
    for c in decl.children:
        if c.type == "modifiers":
            return c
    return None


def annotations_of(decl: Node) -> list[Node]:
    mods = _modifiers(decl)
    if mods is None:
        return []
    return [c for c in mods.named_children if c.type in ("annotation", "marker_annotation")]


def annotation_name(ann: Node) -> str:
    return _last_segment(_text(ann.child_by_field_name("name")))


def annotation_args(ann: Node) -> dict[str, Node]:
    """`@X("v")` -> {"value": node}; `@X(path = "v", nativeQuery = true)` -> both keys."""
    args = ann.child_by_field_name("arguments")
    if args is None:
        return {}
    out: dict[str, Node] = {}
    for child in args.named_children:
        if child.type in ("line_comment", "block_comment"):
            continue
        if child.type == "element_value_pair":
            out[_text(child.child_by_field_name("key"))] = child.child_by_field_name("value")
        else:
            out["value"] = child
    return out


def _supertypes(decl: Node) -> list[str]:
    names: list[str] = []
    for c in decl.children:
        if c.type in ("superclass", "super_interfaces", "extends_interfaces"):
            for t in _type_nodes(c):
                names.append(_type_name(t))
    return names


def _type_nodes(node: Node) -> list[Node]:
    out = []
    for c in node.named_children:
        if c.type == "type_list":
            out.extend(c.named_children)
        elif c.type in ("type_identifier", "generic_type", "scoped_type_identifier"):
            out.append(c)
    return out


def _type_name(node: Node) -> str:
    if node.type == "generic_type":
        node = node.named_children[0]
    return _last_segment(_text(node))


_ESCAPES = {"n": "\n", "t": "\t", "r": "\r", "s": " ", "b": "", "f": "", "0": "",
            '"': '"', "'": "'", "\\": "\\", "\n": ""}


def decode_string_literal(node: Node) -> str:
    raw = _text(node)
    body = raw[3:-3] if raw.startswith('"""') else raw[1:-1]
    return re.sub(r"\\(.)", lambda m: _ESCAPES.get(m.group(1), m.group(1)), body, flags=re.DOTALL)


def collapse(sql: str) -> str:
    return " ".join(sql.split())


class Resolver:
    """Renders an expression to text: literals decoded, constants followed, the rest `${expr}`."""

    def __init__(self, files: list[JavaFile] | None = None):
        self.by_class: dict[str, JavaFile] = {}
        for f in files or []:
            for t in f.types:
                self.by_class.setdefault(t.name, f)

    def render(self, node: Node, file: JavaFile, scope: Node | None = None, seen=None) -> tuple[str, bool]:
        """Returns (text, has_literal)."""
        seen = seen or set()
        t = node.type
        if t == "string_literal":
            return decode_string_literal(node), True
        if t == "parenthesized_expression":
            return self.render(node.named_children[0], file, scope, seen)
        if t == "binary_expression" and _text(node.child_by_field_name("operator")) == "+":
            left, l_lit = self.render(node.child_by_field_name("left"), file, scope, seen)
            right, r_lit = self.render(node.child_by_field_name("right"), file, scope, seen)
            return left + right, l_lit or r_lit
        if t == "identifier":
            name = _text(node)
            local = _local_initializer(scope, name) if scope is not None else None
            if local is not None and ("local", name) not in seen:
                return self.render(local, file, scope, seen | {("local", name)})
            if local is None and name in file.constants and (str(file.path), name) not in seen:
                return self.render(file.constants[name], file, None, seen | {(str(file.path), name)})
        if t == "method_invocation":
            # `"""…""".formatted(x)`, `.stripIndent()`, `String.format("…", x)`: the SQL is the
            # literal; the placeholders stay as they are (%s), never guessed.
            mname = _text(node.child_by_field_name("name"))
            obj = node.child_by_field_name("object")
            args = node.child_by_field_name("arguments")
            if mname in ("formatted", "stripIndent", "strip", "trim", "translateEscapes") and obj is not None:
                return self.render(obj, file, scope, seen)
            if mname == "format" and _text(obj) == "String" and args is not None and args.named_children:
                return self.render(args.named_children[0], file, scope, seen)
        if t == "field_access":
            obj = node.child_by_field_name("object")
            fld = _text(node.child_by_field_name("field"))
            owner = _text(obj)
            target = file if owner == "this" else self.by_class.get(_last_segment(owner))
            if target is not None and fld in target.constants and (str(target.path), fld) not in seen:
                return self.render(target.constants[fld], target, None, seen | {(str(target.path), fld)})
        return "${" + collapse(_text(node)) + "}", False


def _local_initializer(scope: Node, name: str) -> Node | None:
    """The initializer of a local variable declared once in `scope` and never assigned again."""
    inits: list[Node] = []
    reassigned = False
    for n in _walk(scope):
        if n.type == "variable_declarator" and _text(n.child_by_field_name("name")) == name:
            value = n.child_by_field_name("value")
            if value is not None:
                inits.append(value)
        elif n.type == "assignment_expression" and _text(n.child_by_field_name("left")) == name:
            reassigned = True
    if len(inits) == 1 and not reassigned:
        return inits[0]
    return None


def _walk(node: Node):
    stack = [node]
    while stack:
        n = stack.pop()
        yield n
        stack.extend(reversed(n.children))


def _array_items(node: Node | None) -> list[Node]:
    """An annotation element: one value or an array (`{"/a", "/b"}`)."""
    if node is None:
        return []
    items = node.named_children if node.type == "element_value_array_initializer" else [node]
    return [i for i in items if i.type not in ("line_comment", "block_comment")]


def _strings_of(node: Node | None, file: JavaFile, resolver: Resolver) -> list[str]:
    return [resolver.render(i, file)[0] for i in _array_items(node)]


def parse_file(path: Path, source: bytes | None = None) -> JavaFile:
    """First pass: types, code lines and the file's String constants. Mappings and queries need
    every file's constants, so they come from `resolve` after all files are parsed."""
    source = source if source is not None else path.read_bytes()
    tree = _PARSER.parse(source)
    root = tree.root_node
    package = ""
    for c in root.named_children:
        if c.type == "package_declaration":
            package = _text(c.named_children[0])
    jf = JavaFile(path=path, package=package, tree=tree, source=source)

    decl_nodes: list[tuple[Node, TypeDecl]] = []

    def visit(node: Node, chain: list[str], depth: int):
        for child in node.named_children:
            if child.type in TYPE_NODES:
                name = _text(child.child_by_field_name("name"))
                new_chain = chain + [name]
                td = TypeDecl(
                    fqn=".".join([p for p in [package] if p] + new_chain),
                    name=name,
                    chain=".".join(new_chain),
                    decl=TYPE_NODES[child.type],
                    annotations=[annotation_name(a) for a in annotations_of(child)],
                    supertypes=_supertypes(child),
                    line=child.start_point.row + 1,
                    end_line=child.end_point.row + 1,
                    depth=depth,
                )
                jf.types.append(td)
                decl_nodes.append((child, td))
                visit(child, new_chain, depth + 1)
            elif child.type in ("field_declaration", "constant_declaration"):
                for d in child.named_children:
                    if d.type == "variable_declarator" and d.child_by_field_name("value") is not None:
                        jf.constants.setdefault(_text(d.child_by_field_name("name")), d.child_by_field_name("value"))
                visit(child, chain, depth)
            else:
                visit(child, chain, depth)

    visit(root, [], 0)
    _count_code_lines(root, jf.types)
    jf._decl_nodes = decl_nodes  # type: ignore[attr-defined]
    return jf


def _count_code_lines(root: Node, types: list[TypeDecl]) -> None:
    rows: set[int] = set()
    stack = [root]
    while stack:
        n = stack.pop()
        if n.type in SKIPPED_FOR_CODE:
            continue
        if n.child_count == 0:
            rows.update(range(n.start_point.row, n.end_point.row + 1))
        else:
            stack.extend(n.children)
    owner: dict[int, TypeDecl] = {}
    for t in sorted(types, key=lambda t: t.depth):
        for r in range(t.line - 1, t.end_line):
            owner[r] = t
    for r in rows:
        if r in owner:
            owner[r].code_lines += 1


def code_lines_of_file(jf: JavaFile) -> int:
    return sum(t.code_lines for t in jf.types)


def resolve(jf: JavaFile, resolver: Resolver) -> None:
    """Second pass: request mappings and queries of one file."""
    jf.mappings.clear()
    jf.queries.clear()
    for decl, td in jf._decl_nodes:  # type: ignore[attr-defined]
        class_paths = [""]
        for ann in annotations_of(decl):
            if annotation_name(ann) == REQUEST_MAPPING:
                args = annotation_args(ann)
                class_paths = _strings_of(args.get("value") or args.get("path"), jf, resolver) or [""]
        body = decl.child_by_field_name("body")
        if body is None:
            continue
        for member in _members(body):
            if member.type == "method_declaration":
                _method_facts(member, td, class_paths, jf, resolver)
            if member.type in ("method_declaration", "constructor_declaration", "static_initializer",
                               "field_declaration", "compact_constructor_declaration"):
                _calls(member, td, jf, resolver)


def _members(body: Node) -> list[Node]:
    out = []
    for c in body.named_children:
        if c.type == "enum_body_declarations":
            out.extend(c.named_children)
        else:
            out.append(c)
    return out


def _method_facts(method: Node, td: TypeDecl, class_paths: list[str], jf: JavaFile, resolver: Resolver):
    name = _text(method.child_by_field_name("name"))
    for ann in annotations_of(method):
        aname = annotation_name(ann)
        args = annotation_args(ann)
        if aname in MAPPING_METHODS or aname == REQUEST_MAPPING:
            if aname == REQUEST_MAPPING:
                verbs = [_last_segment(_text(v)) for v in _array_items(args.get("method"))] or ["ANY"]
            else:
                verbs = [MAPPING_METHODS[aname]]
            paths = _strings_of(args.get("value") or args.get("path"), jf, resolver) or [""]
            jf.mappings.append(Mapping(td.chain, name, verbs, class_paths, paths, ann.start_point.row + 1))
        elif aname == "Query" and "value" in args:
            sql, _ = resolver.render(args["value"], jf)
            native = _text(args.get("nativeQuery")) == "true"
            jf.queries.append(Query(f"{td.chain}#{name}", native, ann.start_point.row + 1, collapse(sql), "@Query"))


def _member_name(member: Node) -> str:
    if member.type == "method_declaration":
        return _text(member.child_by_field_name("name"))
    if member.type in ("constructor_declaration", "compact_constructor_declaration"):
        return "<init>"
    if member.type == "static_initializer":
        return "<clinit>"
    if member.type == "field_declaration":
        names = [_text(d.child_by_field_name("name")) for d in member.named_children if d.type == "variable_declarator"]
        return "<field " + ",".join(names) + ">"
    return "<" + member.type + ">"


def _calls(member: Node, td: TypeDecl, jf: JavaFile, resolver: Resolver):
    stack = [member]
    while stack:
        n = stack.pop()
        if n is not member and n.type in TYPE_NODES:
            continue  # a nested/local type's calls belong to that type
        stack.extend(n.children)
        if n.type != "method_invocation":
            continue
        name = _text(n.child_by_field_name("name"))
        receiver = _text(n.child_by_field_name("object"))
        args = n.child_by_field_name("arguments")
        first = next((a for a in (args.named_children if args else []) if a.type not in ("line_comment", "block_comment")), None)
        if first is None:
            continue
        if name in JPA_NATIVE:
            native, source, need_literal = True, "createNativeQuery", False
        elif name in JPA_JPQL:
            native, source, need_literal = False, "createQuery", True
        elif _JDBC_RECEIVER.search(receiver.rsplit(".", 1)[-1]) and name in JDBC_TEMPLATE:
            native, source, need_literal = True, "jdbc", False
        elif name in JDBC_CONNECTION:  # always SQL, so recorded even when it is `${sql}`
            native, source, need_literal = True, "jdbc", False
        elif name in JDBC_STATEMENT:
            native, source, need_literal = True, "jdbc", True
        else:
            continue
        sql, has_literal = resolver.render(first, jf, member)
        if need_literal and not has_literal:
            continue
        line = n.child_by_field_name("name").start_point.row + 1  # the call, not its receiver chain
        jf.queries.append(Query(f"{td.chain}#{_member_name(member)}", native, line, collapse(sql), source))


def parse_all(paths: list[Path]) -> list[JavaFile]:
    files = [parse_file(p) for p in paths]
    resolver = Resolver(files)
    for f in files:
        resolve(f, resolver)
    return files
