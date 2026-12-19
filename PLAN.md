# cookcc-cs: implementation plan

Status: plan written 2026-12-19; nothing is implemented. [DESIGN.md](DESIGN.md) says what the tool is
and why; this file says in what order to build it and how to tell each step is done.

## 1. Where things stand

- **CookCC side is ready.** `-lang xtx` is on cookcc master. The format is described in cookcc's
  `docs_src/output/xtx.rst` and `xtx.dtd`. No CookCC release has it yet, so cookcc-cs builds against
  a jar from a pinned cookcc commit until CookCC 1.0.
- **cookcc-cpp has done the same job for C++** and is the first place to look: its `.xcc` ids, XTX
  reader, mapping of messages, lexer and parser runtime, pre-multiplied tables and ported tests. Its
  PLAN.md lists what was learned on the way.
- **What is new here.** C# text is UTF-16, so cookcc-cs is the first tool to use the Unicode part of
  XTX (and `position`); cookcc-cpp refuses both. Gaps found in XTX are fixed in cookcc before
  its format is frozen for 1.0.

## 2. Decisions

| # | Question | Decision | By |
|---|---|---|---|
| 1 | .NET versions | **.NET 8 and newer**, for the tool and for the generated code. No .NET Framework, no .NET Standard, except that the source generator itself has to be built for `netstandard2.0`, since it runs in the compiler. | owner, 2026-12-19 |
| 2 | Java | The JDK from `JAVA_HOME`, else `java` on the `PATH`. No bundled runtime. | owner |
| 3 | Shape | A partial class: API from a source generator, tables and drivers from the build step (DESIGN.md section 3). | owner, design |
| 4 | Language level of the generated code | **C# 12**, the default of .NET 8, so no `LangVersion` is needed. The generated code has no NuGet dependency. | proposed |
| 5 | Roslyn version | **4.8**, which comes with the first .NET 8 SDK and Visual Studio 2022 17.8. A newer one would not load there. | proposed |
| 6 | Attribute names | `Lex`, `Rule`, `Shortcut`, ... as in Java, without a prefix, in the namespace **`CookCC`**. A clash is solved with `using` or a full name. | proposed |
| 7 | Where the attributes are defined | The source generator adds them to the project as `internal` types, so a built program needs no CookCC assembly. | proposed |
| 8 | Tables | `static ReadOnlySpan<ushort>` (or `byte`, `uint`) properties over constant data: nothing to allocate or fill at startup. `ecs` and `full` use pre-multiplied rows, as in Java and C++. | proposed, M0 measures it |
| 9 | Value storage | Typed: a generated `struct` with an `object?` for reference types and one field for each value type that the actions return, so that an `int` is not boxed. `YyGetValue (n)` still returns `object?`. | proposed, M0 measures it |
| 10 | Type checks | A parameter takes a symbol if there is an identity or implicit reference conversion from each type that its actions return (an `Expr` parameter takes a `Literal`). Anything else is an error at the rule. | proposed |
| 11 | Rules that return `int` | `int` ends the parse **only in a rule of the start symbol**; in other rules it is an ordinary value. See below. | proposed, **needs the owner's answer before M5** |
| 12 | Test library | xUnit. | proposed |

**Decision 11.** In Java, any rule action that returns `int` ends the parse, and values use `Integer`.
C# has no such second type: `int` is the natural type for a value, `int Add (int a, int b)` in our own
README would end the parse at the first addition, and nothing would warn about it. Java's
grammars end the parse in the start rule, so the proposal keeps those working. The cost is a small
difference from Java and C++. The alternative is the Java rule, with an error or a warning for `int`
outside the start symbol.

## 3. Scope of the first version (0.1)

In:

- Attributes: `CookCCOption`, `CookCCToken`, `TokenGroup`, `TokenName`, `Shortcut`, `Lex`, `Rule`,
  `Ignore`, repeated as often as needed. `Token` takes an enum constant.
- Lexer: `char` (Unicode) lexers, all three table formats, lexer states, `^`, `<<EOF>>`, fixed and variable
  trailing context, named groups, line mode, `YyWrap`, push and pop of inputs. Input from a
  `TextReader` or a `string`.
- Parser: both table formats, error recovery, the extended grammar (`?`, `*`, `+`, `|`, groups),
  typed values, `Args`, ignore and capture lists, default syntax error messages.
- `Position`: lines, columns and offsets in the lexer and the parser.
- Messages from cookcc-cs and from CookCC at the place in the C# source, in the IDE and in builds.
- A NuGet package with the source generator, the build step and the command line tool.

Later: byte lexers, `-eob`, debug output, `TreeRule` and AST classes, one grammar split into separate
lexer and parser classes, writing `.xcc` for other uses.

## 4. Repository layout

```
cookcc-cs.sln
src/
    CookCC.Grammar/        shared source: attributes to grammar model, checks, the API text;
                           compiled into both projects below, since they run on different targets
    CookCC.Generator/      the source generator (netstandard2.0)
    CookCC.Tool/           the command line tool (net8.0): .xcc, run CookCC, XTX, code
    CookCC.Package/        the NuGet package: .props, .targets, both of the above
tests/
    Unit/                  model, .xcc writer, XTX reader, generator
    Golden/                C# grammar -> expected model, .xcc and messages
    Run/                   generate, compile, run on inputs and compare the output
    Package/               projects that use the .nupkg
examples/Calculator/
```

## 5. Milestones

Each milestone ends with its tests passing on Windows and in CI.

### M0. Spikes

Small programs in `spikes/` and a `SPIKES.md` with what they show:

1. **Both parts in one compilation.** The generator declares `public partial int YyLex ();`, and
   leaves out its throwing body when the build step's file has one. Check it in Visual Studio,
   VS Code and `dotnet build`: no duplicate or missing member in any order of events, such as a deleted
   generated file or the very first build.
2. **The attributes as generated types.** Two projects with `InternalsVisibleTo` between them, both
   with a grammar, must not clash or warn.
3. **The build step's own compilation.** It gets the sources, references, `#if` symbols and language
   version from MSBuild. What does it see for an action whose type comes from another source
   generator? That type is unknown there: find out whether its name is enough, or make it an error.
4. **When the build step runs.** Not in design-time builds (the IDE runs those all the time); once and not
   once for each target framework at the same time; with `dotnet build`, Visual Studio and `dotnet watch`.
5. **The tool on newer runtimes.** A `net8.0` tool must start where only .NET 10 or 11 is installed
   (`RollForward`).
6. **Table and value types.** A hand-written lexer loop with span tables against static arrays, and the value
   `struct` against `object`, with BenchmarkDotNet or a small timer on .NET 8 and the newest .NET.
   Settles decisions 8 and 9.

Done when: `SPIKES.md` answers all six, and decisions 4 to 10 are confirmed or changed.

### M1. Skeleton and CI

- The solution, an empty generator and `cookcc-cs --version` and `--help`.
- GitHub Actions: build the CookCC jar at a pinned commit (cached), then build and test on Linux and
  Windows, with the .NET 8 SDK and the newest one. macOS joins in M6.
- Coverage with coverlet, uploaded to Codecov as in cookcc. Needs the `CODECOV_TOKEN` secret.

Done when: CI is green with a test that runs the generator on an empty class and one that runs the jar.

### M2. Attributes to the model

- The attribute types, and a reader that turns a class into the grammar model. The generator and the tool
  share it, so they cannot disagree.
- The source generator's API part, with the bodies that do not depend on tables; the file header,
  namespace, nesting and type parameters of DESIGN.md section 3.
- Diagnostics with ids (`COOKCC001`, ...) at the attribute or argument.
- The generator is incremental: typing inside a method body must not run it again (test with tracked
  steps).
- Negative tests: a class or an outer class that is not `partial`, `Args` out of range or not matching
  the parameters, a `Token` that is not a constant of the token enum, two token enums, an unknown
  option value, a tag on a generic or `static` method, `ref` and `out` parameters, an empty
  pattern or rule. Overloads with tags of their own must work.

Done when: golden tests cover each error with its line and column, and `--dump-model` prints the model.

### M3. `.xcc` out, XTX in

- Write `.xcc` with ids, run CookCC with `-lang xtx`, read XTX (refuse a newer version), check the array
  sizes. Java must run without a shell: `ProcessStartInfo.ArgumentList`.
- Map messages back by `id`. A pattern `offset` becomes a column in the C# string: verbatim `@""`, raw
  `"""`, ordinary strings with escapes, and constants, where the attribute argument is the best place.
- Characters outside ASCII in patterns work here, because the lexer is Unicode.
- Negative tests: a bad pattern with the error at the start, middle and end, for each kind of string; an
  unreachable pattern; a conflict; no Java; no jar; a CookCC without XTX; paths with spaces and
  non-ASCII characters.

Done when: CookCC's errors show at the right C# column, and golden tests cover the XTX of Unicode
lexers: `surrogate`, `wholechars` in trailing context and groups, and `position`.

### M4. Lexer code

- The runtime after CookCC's Java template, and the three table formats.
- Unicode: a character above U+FFFF matches as one, a lone surrogate half goes to the default rule, as
  in Java. A buffer may end between two halves.
- Port CookCC's Java lexer tests (`tests/java/lexer/`) and compare with what the Java lexer printed.
  Run each with small buffers as well, and with `string` input.
- Generated code compiles with nullable checks on and all warnings as errors, under the newest SDK too.
- Negative tests: the misuse of each API method (`YyPopInput ()` without an input, `YyText ("x")` with an
  unknown group), no input set, no match, empty input.

Done when: the ported tests pass in every table format on .NET 8 and the newest .NET.

### M5. Parser code

- The parser after the Java template, typed values, error recovery, the extended grammar, ignore and
  capture lists, `YyGetErrorMessage`, `YyGetExpectedTokens`.
- Values of `*`, `+` and groups: a list type generated into the class, with typed access. Choose its
  shape against cookcc's `ASTListNode` and cookcc-cpp's `YYNode`.
- `Position` in the lexer and the parser, with error messages that start with the line and column.
- Port CookCC's Java parser tests.
- Negative tests: each type error of decision 10, a symbol whose value can never be made, syntax errors with
  and without recovery, dropping the lookahead twice, a second `YyParse ()`.

Done when: the ported tests pass in both table formats, and README's example compiles and runs.

### M6. The NuGet package and the first release

- The package: the generator under `analyzers/`, the tool under `tools/`, `.props` and `.targets`. It
  is a development dependency, so it does not reach the users of a library. Options as MSBuild
  properties, such as `CookCCJar`.
- The build step: inputs and outputs so that MSBuild skips it, `dotnet clean`, the file in `obj/` by
  default or next to the grammar to be checked in, and projects with several target frameworks.
- The jar: `CookCCJar`, else the `COOKCC_JAR` environment variable. Whether the package carries the jar is for
  the owner to decide once CookCC 1.0 is out.
- `examples/Calculator`, a README with quick start and tables of attributes and options, macOS in CI.
- A benchmark against CookCC's Java lexers on the same text.

Done when: the example builds from the package alone on Linux, macOS and Windows, with no change in a
second build, and the owner says to tag 0.1. Publishing to nuget.org also needs the owner's word.

## 6. Testing rules

- Every feature gets negative tests: bad input that must be an error, input that must not match, and edge
  cases (empty input, end of input, buffer boundaries), as in cookcc.
- The expected output of ported tests comes from CookCC's Java code, never from cookcc-cs. A test that is
  not from CookCC says so, and its output is checked by hand.
- Expected files have LF line ends, kept by `.gitattributes`.
- A CookCC bug is fixed in cookcc with its own test there, not worked around here.

## 7. Working rules

- Code style follows cookcc's CODE_STYLE.md where it fits C#: 4 spaces, braces on their own line and
  always there, a space before `(`, C# casing, and the Apache 2.0 header on new files. An
  `.editorconfig` carries it and `dotnet format` checks it in CI.
- Review the whole diff before each commit.
- Commit messages have no `Claude-Session:` lines.
- The machine has .NET SDK 11 with the .NET 10 and 11 runtimes, Visual Studio 2026 and JDK 8. Running the
  tests on .NET 8 here needs its runtime (`winget install Microsoft.DotNet.Runtime.8`); CI has it.
