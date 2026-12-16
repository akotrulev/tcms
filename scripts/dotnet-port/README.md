# scripts/dotnet-port — the Java → .NET port inventory and ledger check

Plan `docs/plans/implemented/025-dotnet-backend-foundation.md` §7 and D18. Python, run with `uv run` from the
repository root; each script pins its dependencies in a PEP 723 block (`tree-sitter`,
`tree-sitter-java`, `pyyaml`, Python ≥ 3.12), so there is no project to set up and `uv` fetches the
interpreter itself.

```bash
uv run scripts/dotnet-port/inventory.py                       # regenerate the three TSVs, add new ledger rows
uv run scripts/dotnet-port/check.py                            # ledger vs inventory vs C#; pending allowed
uv run scripts/dotnet-port/check.py --module tenancy --strict  # a module plan's gate: no pending row
uv run --with pytest pytest scripts/dotnet-port/tests -q       # the scripts' own tests
```

Both scripts take `--root <repo>` (default: the checkout they live in).

## Files

| File | What it holds |
|---|---|
| `inventory.py` | Parses every `.java` file under `backend/src/main/java` and `backend/src/test/java`, reads `docs/specs/openapi.yaml`, writes the three generated TSVs and appends ledger rows. Prints the counts. |
| `check.py` | The ledger check. Exit 0 clean, 1 failures (listed), 2 usage error (unknown module, inventory not generated). |
| `_java.py` | tree-sitter-java parsing: type declarations with nesting, annotations, supertypes, code lines, request mappings, queries. Comments are never read as code. |
| `_contract.py` | Contract operations (method, path, operationId), schema names, and the path match key. |
| `_tsv.py` | Plain TSV read/write (no quoting; tabs and newlines in a value become spaces), the ledger's columns and dispositions, and the append-only ledger merge. |
| `tests/` | pytest suite over Java fixtures in `tests/fixtures/` (a nested record, an entity, two controllers, a repository with `@Query` and a native query, a service with JPA and JDBC calls, a test class, comments that look like annotations) and a small contract. `conftest.py` installs the pinned dependencies (read from `_java.py`'s PEP 723 block) into a temp directory keyed on pins and interpreter, because `uv run --with pytest` provides pytest alone. |

## Outputs — `backend-dotnet/port/`

Generated, overwritten on every run (do not edit):

| File | One row per | Columns |
|---|---|---|
| `java-inventory.tsv` | Java type, nested and local types included | `java_type` (fqn, nested as `Outer.Inner`), `kind`, `module`, `file`, `line`, `code_lines`, `contract_schema` |
| `endpoint-map.tsv` | contract operation (`section` = `contract`), then each Java mapping the contract lacks (`section` = `java_only`) | `section`, `method`, `path`, `operation_id`, `java_method` (`Class#method`, several joined by `; `), `file:line` |
| `queries.tsv` | `@Query`, `createNativeQuery`, `createQuery` with a string, `JdbcTemplate`/`NamedParameterJdbcTemplate`/`JdbcClient` call, and JDBC `prepareStatement`/`execute*` with SQL — in `backend/src/main/java` only | `java_method`, `module`, `native` (`y`/`n`), `file:line`, `sql` (one line) |

- **kind** — test file → `test`; else by annotation: `@RestController`/`@Controller`/`@(Rest)ControllerAdvice`
  → `controller`, `@Entity`/`@Embeddable`/`@MappedSuperclass` → `entity`, `@Repository` or an interface
  extending a Spring Data repository → `repository`, `@Configuration` and friends → `config`,
  `@Service`/`@Component` → `service`; else by declaration: `record`, `enum`, `interface` (annotation
  types too), `other`.
- **module** — the package segment after `com.tcms` (`com.tcms.tenancy.x` → `tenancy`); `root` for
  `com.tcms` itself.
- **code_lines** — lines holding code, without comments, blank lines, `package` and `import`. A line
  belongs to the innermost type around it, so a module's total is the sum of its rows.
- **contract_schema** — set when a main-code **record**'s simple name is a `components.schemas` name.
  Exact match only: `inventory.py` also prints how many records are named `<Schema>View` and how many
  enums share a schema's name, which a module plan confirms by hand.
- **Endpoint matching** — the Java path is the class `@RequestMapping` joined to the method mapping
  (a mapping with no path is the class path itself; `{"/a", "/b"}` is two paths). The contract's
  server prefix (`/api/v1`) is stripped from the Java path, and path variables compare by position, not
  name (`{id}` ≡ `{caseId}`). An operation with no Java method has an empty `java_method`; `check.py`
  lists it. Nothing fails on it.
- **sql** — literals decoded, text blocks included, whitespace collapsed. A `static final` constant of
  the same file, `Class.CONSTANT` of another file, and a local variable initialised once and never
  reassigned are followed; `"""…""".formatted(x)` and `String.format("…", x)` keep the literal with its
  `%s`. Anything else is written `${expr}` — reported, never guessed.

## The ledger — `backend-dotnet/port/ledger.tsv` (hand-kept)

Columns: `java_type`, `module`, `disposition`, `dotnet_type`, `note`. One row per Java type.
`inventory.py` appends a row for each new type — `generated` with `dotnet_type`
`Tcms.Http.Contract.<Schema>` when `contract_schema` is set (B1's generated models; `check.py` then
proves the type exists), else `pending` with no `dotnet_type` — and **never rewrites an existing line** — not its content, not
its position. A row whose Java type has left the inventory stays; `check.py` lists it as a note.

| disposition | Meaning | `dotnet_type` | `note` |
|---|---|---|---|
| `pending` | not ported yet | — | optional |
| `ported` | written by hand in .NET | required under `--strict`; must be declared | optional |
| `generated` | a contract model from `ContractModels.g.cs` (D15) | required under `--strict`; must be declared | optional |
| `scaffolded` | an entity scaffolded from the database (D16) | required under `--strict`; must be declared | optional |
| `dropped` | deliberately not ported | — | **required**: why (`Spring Data interface; queries ported into TodoService`) |

`dotnet_type` is a fully qualified .NET name; a nested type may be written `Ns.Outer.Inner` (or
`Outer+Inner`), and generic arity is ignored.

## check.py failures

For the selected modules (`--module a,b`; all when absent):

1. a Java type has no ledger row;
2. a `ported`/`generated`/`scaffolded` row names a .NET type not declared under `backend-dotnet/src` or
   `backend-dotnet/tests` (regex over `*.cs`, comments stripped, `bin/` and `obj/` skipped);
3. a `dropped` row has no note;
4. with `--strict`: a `pending` row, or a `ported`/`generated`/`scaffolded` row with no `dotnet_type`;

and always: a disposition outside the five, or two rows for one `java_type`. It prints a per-module
table of dispositions and the contract operations with no Java method.
