# cookcc-cs: implementation plan

Status: plan written 2026-12-19. M0 is done except for its checks by a person ([SPIKES.md](SPIKES.md)), and so are M1 to M7, except for the
checks in editors.
[DESIGN.md](DESIGN.md) says what the tool is and why; this file says in what order to build it and how to
tell each step is done.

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
| 4 | Language level of the generated code | **C# 12**, the default of .NET 8, so no `LangVersion` is needed. The generated code has no NuGet dependency. | confirmed, M0 |
| 5 | Roslyn version | The source generator: **4.8**, which comes with the first .NET 8 SDK and Visual Studio 2022 17.8. A newer one would not load there. The tool: compiled against 4.8, but it **loads the Roslyn of the SDK** that builds the project, since 4.8 cannot read newer C#. It runs with `RollForward` `LatestMajor`. | changed, M0 |
| 6 | Attribute names | `Lex`, `Rule`, `Shortcut`, ... as in Java, without a prefix, in the namespace **`CookCC`**. A clash is solved with `using` or a full name. | confirmed: M0 found nothing against it |
| 7 | Where the attributes are defined | The source generator adds them to the project as `internal` types **marked `[Embedded]`**, so a built program needs no CookCC assembly and `InternalsVisibleTo` causes no warnings. | changed, M0 |
| 8 | Tables | `static ReadOnlySpan<ushort>` (or `byte`, `uint`) properties over constant data: nothing to allocate or fill at startup. `ecs` uses pre-multiplied rows, as in Java and C++, and **there is no `full`** (owner, 2027-01-01): for Unicode it is not faster and much larger (SPIKES.md, M4), and CookCC refuses it for Unicode in Java too. The character classes are `byte` when there are fewer than 256. | confirmed, M0 |
| 9 | Value storage | Typed: a generated `struct` with an `object?` for reference types and one field for each value type that the actions return, so that an `int` is not boxed. A grammar without value types has only the `object?`. `YYGetValue (n)` still returns `object?`. | confirmed, M0 |
| 10 | Type checks | A parameter takes a symbol if there is an identity or implicit reference conversion from each type that its actions return (an `Expr` parameter takes a `Literal`). `object` takes every value, and `T?` takes the value type `T`. A symbol that can have no value needs a parameter that can be null. Anything else is an error at the rule. **So is a type that only another source generator declares**: neither of our parts can see it. | extended, M0 and M5 |
| 11 | Rules that return `int` | An `int` is a value, as any other type. `Value = false` in the `[Rule]` **ends the parse** with that number. In CookCC and cookcc-cpp, an `int` always ends the parse. See below. | owner, 2027-01-01 |
| 12 | Test library | xUnit. | proposed |
| 13 | Templates | **Scriban** writes the lexer and the parser in the tool, and not the API in the source generator (DESIGN.md, Templates). It adds about 60 ms to a run of the tool. | owner, 2026-12-19 |

**Decision 11.** `int` is the natural type for a value in C#, so it is one, and the rule says it if it ends the parse.
That works in inner rules too, for example for a QUIT command. `Value = false` needs a method that returns `int`
(COOKCC059), and a parameter that takes a symbol whose rules all end the parse is an error (COOKCC071). Until
2027-01-01, every `int` ended the parse, as in Java.

## 3. Scope of the first version (0.1)

This is the minimum to be done. There is no 0.1 release: no tag, no GitHub release and nothing on nuget.org.
What comes after the minimum is decided then (owner, 2026-12-19).

In:

- Attributes: `CookCCOption`, `CookCCToken`, `TokenGroup`, `TokenName`, `Shortcut`, `Lex`, `Rule`,
  `Ignore`, repeated as often as needed. `Token` takes an enum constant.
- Lexer: `char` (Unicode) lexers, the table formats, lexer states, `^`, `<<EOF>>`, fixed and variable
  trailing context, named groups, line mode, `YYWrap`, push and pop of inputs. Input from a
  `TextReader` or a `string`.
- Parser: both table formats, error recovery, the extended grammar (`?`, `*`, `+`, `|`, groups),
  typed values, `Args`, ignore and capture lists, default syntax error messages.
- `Position`: lines, columns and offsets in the lexer and the parser.
- Messages from cookcc-cs and from CookCC at the place in the C# source, in the IDE and in builds.
- A NuGet package with the source generator, the build step and the command line tool.
- Documentation, built from `docs_src/` (owner, 2026-12-19).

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
docs_src/                  the documentation, built with Sphinx as in cookcc
```

## 5. Milestones

Each milestone ends with its tests passing on Windows and in CI.

### M0. Spikes

Small programs in `spikes/` and a `SPIKES.md` with what they show:

1. **Both parts in one compilation.** The generator declares `public partial int YYLex ();`, and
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
  Windows, with the .NET 8 SDK and the newest one, each the only SDK on the machine.
- The tool loads the Roslyn of that SDK and reads a small project (decision 5), as a test in each of those jobs.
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

What differs from the Java annotations, for the documentation in M7:

- There is no `Token` string except `"$"` and `"error"`, and a character token is a `char`. A grammar without a token
  enum has character tokens only.
- The token enum is the one that `TokenClass` names, or the nested one with `[CookCCToken]`; not the first nested enum.
  It cannot be inside a generic class, since C# does not allow its constants in attributes there.
- All generated members start with `YY`, also those without a prefix in Java, such as `YYBegin ()` and `YYReset ()`. What only
  gives a value is a property, such as `YYText` and `YYLine`, and `yyText (name)` is `YYGroupText (name)` (owner, 2027-01-01).
- A lexer state is a constant in the class (`YYBegin (COMMENT)`), so a wrong name does not compile. The text form exists too.
- `YYText` is an empty string at the end of the input, not null.
- A lexer action without a `Token` must return `void`, `int` or the token enum.
- `YYWrap`, `YYParseError`, and in a class without patterns `YYLex` and `YYValue`, are replaced by a member of the same name
  in the class, not by overriding. They are not virtual.
- A lexer state cannot have the name of a generated member, such as `YYEcho`, since it is a constant.
- `YYIsBol` and `YYSetBol ()` need the option `Bol`. `^` in patterns does not.
- Left out: debug methods, `getStateString`, `open` and `main`.

### M3. `.xcc` out, XTX in

- Write `.xcc` with ids, run CookCC with `-lang xtx`, read XTX (refuse a newer version), check the array
  sizes. Java must run without a shell: `ProcessStartInfo.ArgumentList`. It runs in the folder of the `.xcc`,
  and files in that folder are given by name alone. Java 8 on Windows loses letters of an argument that are
  not in the code page, so there, and only there, the jar is given by a relative path too.
- XTX is read from a file (`-o`), never from stdout: Java writes its output in an encoding of its own. Test an
  error message with a letter outside ASCII on Windows.
- Map messages back by `id`. A pattern `offset` becomes a column in the C# string: verbatim `@""`, raw
  `"""`, ordinary strings with escapes, and constants, where the attribute argument is the best place.
- Characters outside ASCII in patterns work here, because the lexer is Unicode.
- Negative tests: a bad pattern with the error at the start, middle and end, for each kind of string; an
  unreachable pattern; a conflict; no Java; no jar; a CookCC without XTX; paths with spaces and
  non-ASCII characters.

Done when: CookCC's errors show at the right C# column, and golden tests cover the XTX of Unicode
lexers: `surrogate`, `wholechars` in trailing context and groups, and `position`.

What was found, for the parts after it and for the documentation:

- The tool writes `grammar.xcc` and `grammar.xtx` into a folder named after the class: Java 8 on Windows loses letters of
  an argument, but not of the folder that it runs in. A `grammar.xtx` is only there after a good run.
- **Precedence.** CookCC gives a first token group no precedence if it is nonassoc. For us each `[TokenGroup]` starts one,
  so the tool writes a group with a character before it, which changes no number and gives no warning.
- `Precedence` takes constants of the token enum only: CookCC refuses a character that is in no token group, and an enum
  cannot have characters. So an operator with a precedence needs a token; CookCC's hint "declare the precedence of '+'"
  means that.
- **Numbers of tokens.** CookCC numbers the tokens from 256, whatever the values of the enum are. Constants in attributes and
  actions that return the enum do not need the values. An action that returns `int`, and `YYLex ()` of a lexer or
  a parser alone, give a token as a number: 0 is the end of the input, 1 to 255 are characters and the rest are values
  of the enum. So there the values must be 256 or more (COOKCC032), and the code of M4 has to translate them.
- CookCC's messages have ids by their kind, COOKCC101 to COOKCC129, and are one line each, so that an editor shows all of it.
- CookCC warns about a state without a pattern for every character and for `<<EOF>>` (COOKCC101), as in Java.

### M4. Lexer code

- The runtime after CookCC's Java template, and the table formats.
- Unicode: a character above U+FFFF matches as one, a lone surrogate half goes to the default rule, as
  in Java. A buffer may end between two halves.
- Port CookCC's Java lexer tests (`tests/java/lexer/`) and compare with what the Java lexer printed.
  Run each with small buffers as well, and with `string` input.
- Generated code compiles with nullable checks on and all warnings as errors, under the newest SDK too.
- Negative tests: the misuse of each API method (`YYPopInput ()` without an input, `YYGroupText ("x")` with an
  unknown group), no input set, no match, empty input.

Done when: the ported tests pass in every table format on .NET 8 and the newest .NET.

What differs from Java, for the documentation in M7:

- An action for `<<EOF>>` without a token ends the input, unless it gives the lexer more to read or changes the lexer
  state. In Java it would be called for ever.
- `YYLex ()` gives the values of the token enum if all of them are 256 or more, and else CookCC's numbers. An action
  that returns the enum can return `0` for the end of the input if the values are 256 or more.
- After an action changed the input (`YYPushInput`, `YYPopInput`, `YYResetBuffer`), and in `YYWrap ()`, `YYText` is empty.
- There is no end-of-buffer marker (`-eob off`): it would make the loop slower in C#.

### M5. Parser code

- The parser after the Java template, typed values, error recovery, the extended grammar, ignore and
  capture lists, `YYGetErrorMessage`, `YYGetExpectedTokens`.
- Values of `*`, `+` and groups: a list type generated into the class, with typed access. Choose its
  shape against cookcc's `ASTListNode` and cookcc-cpp's `YYNode`.
- `Position` in the lexer and the parser, with error messages that start with the line and column.
- Port CookCC's Java parser tests.
- The parser clears a popped stack slot, since with values in a struct the slot would keep its object alive.
- Tests for decision 11: an `int` as a value, also 0 and in lists; with `Value = false`, a rule of the start symbol; one in
  an inner rule, which ends the parse early with its number; 0 as the number; a symbol with such a rule and one with a
  value, which is fine. A parameter for a symbol whose rules all end the parse is an error at the parameter.
- Negative tests: each type error of decision 10, a symbol whose value can never be made, syntax errors with
  and without recovery, dropping the lookahead twice, a second `YYParse ()`.

Done when: the ported tests pass in both table formats, and README's example compiles and runs.

What differs from Java, for the documentation in M7:

- **Types are checked.** A value that does not fit its parameter is an error in the build (COOKCC070), not a
  `ClassCastException`. A token without a value, a `void` action, `error` and a missing `x?` have no value, so they need
  a parameter that can be null. In code without nullable annotations every reference type can be.
  A result such as `string?` for a `string` parameter is a warning (COOKCC074).
- Two things can only be checked when the parser runs: the values of a parser without a lexer, and a token that an action
  returned as a number and gave no value.
- A group gives an `ASTNode`, a read-only list of `object?` with `Get<T> (i)`, and `*` and `+` give its subclass
  `ASTListNode`, which says that the value is a list. All grammars of a project share the two classes, in the namespace
  `CookCC` (owner, 2026-12-19). They have no name, position or rule number, which Java's have. `x?` and `(x | y)` give the
  value of the symbol itself. A group that is the whole rule is no group: its symbols are those of the rule.
- A choice is one symbol, as in CookCC, also if it is the whole rule without parentheses. A parameter for a second one is an
  error (COOKCC058). A symbol that no input can match is an error too (COOKCC073).
- All tokens that the API gives or takes are the numbers of `YYLex ()`, so values of the enum if those are 256 or more.
- An action cannot call `YYParse ()` or `YYReset ()`. After the parse has ended, `YYParse ()` throws until `YYReset ()` is called. An action or lexer that throws does not end
  the parse.
- `YYGetCapturedTerminals` gives an empty list if there are none, not null.
- `YYGetSymbolName` is for tokens only.
- `YYSetValue ()` works in lexer actions too, for an action that returns the token as a number.
- The slots of popped symbols are cleared, as in Java.

### M6. The NuGet package

- The package: the generator under `analyzers/`, the tool under `tools/`, `.props` and `.targets`. It
  is a development dependency, so it does not reach the users of a library. Options as MSBuild
  properties, such as `CookCCJar`.
- The build step, after the targets of spike 4: a stamp file so that MSBuild skips it, `dotnet clean`,
  the file in `obj/` by default or next to the grammar to be checked in, and projects with several target
  frameworks. It starts Java only when the `.xcc` changed, and deletes the files of grammars that are
  gone.
- Debug and Release share `obj/cookcc` in the spike, and their symbols differ, so each switch runs the tool
  again, and two builds at once write the same files. Use a folder for each configuration, or write to a
  temporary file and rename it. Test both at once, and `dotnet publish -r`.
- The CookCC jar is an input of the target too, and so is the path that `CookCCJar` or `COOKCC_JAR` gives.
- The fallback for `DOTNET_HOST_PATH` must also work on Linux and macOS, where the program is not `dotnet.exe`.
- "Only when the `.xcc` changed" also covers a changed jar, changed options and a last run that failed. A
  failed run must not leave a stamp, a new `.xcc` or an old generated file that later builds take as good.
  Test: an error, then a build without a change, which must show the error again.
- A warning from the source generator when the generated file does not fit the grammar, through a hash of
  the model in the file: hot reload, a file checked in too early, a rule inside `#if` for another target
  framework.
- The checks in Visual Studio and VS Code that SPIKES.md lists, by a person.
- The jar: `CookCCJar`, else the `COOKCC_JAR` environment variable, else the one in the package.
- `examples/Calculator`, a README with quick start and tables of attributes and options.
- The option for a file whose content is the header of the generated files (DESIGN.md, "File header").
- A benchmark against CookCC's Java lexers on the same text. Another one, against other tools for C#, is in `benchmarks`.

Done when: the example builds from the package alone on Linux and Windows, with no change in a
second build. Tagging and publishing are not part of it.

How it was done, where the list above left it open:

- The generated files are in `obj/<configuration>/cookcc`. Builds that differ in something else, such as the runtime, share
  that folder: the tool lets one in after the other, and the name of `cookcc.<hash>.done` has a hash of the options of the
  last good run.
- A run with a warning is not kept as a good one, so each build has the warning again, without starting Java. Otherwise
  `-warnaserror` would fail only once.
- MSBuild compares the times with that file, and the tool starts Java only if the `.xcc`, the jar or its own version changed.
- After a failed run there is no generated file in `obj`. In a `CookCCCodeFolder`, which may be under version control, it
  stays, and the source generator warns that it is out of date (COOKCC080).
- `CookCCGenerate=false` builds without Java, from generated files that are checked in.
- `cookcc.files` lists the generated files, so that those of grammars that are gone can be deleted, and no others.
- With `#if`, a grammar has to be the same for all target frameworks; COOKCC080 tells if not.
- A reference without `PrivateAssets="all"` passes the package on to the users of a library. `dotnet add package` writes
  it, since the package is a development dependency; the README shows it.
- The package has the jar, so users need only Java (the owner decided this on 2026-12-31). `dotnet pack` takes the one of
  `COOKCC_JAR` or `local/cookcc.jar`, which the CI builds from its pinned commit. It becomes that of CookCC 1.0 once this is out.

### M7. Documentation

- `docs_src/` in reStructuredText with Sphinx, as in cookcc: getting started, each attribute and option,
  the generated API, the build step and its MSBuild properties, messages (`COOKCC001`, ...), and what
  differs from Java.
- The tables of attributes, options, the API and the messages of the source generator are written from the source by
  `DocumentationTest`, with `COOKCC_UPDATE_DOCS=1`. Without it, the test fails if they are out of date.
- The examples in the text are compiled and run by the tests.
- CI builds the documentation with warnings as errors. What is merged to master is published to GitHub Pages.

Done when: the documentation builds in CI without warnings, and a test fails when an attribute, option or
message has no entry.

## 6. Testing rules

- Every feature gets negative tests: bad input that must be an error, input that must not match, and edge
  cases (empty input, end of input, buffer boundaries), as in cookcc.
- The expected output of ported tests comes from CookCC's Java code, never from cookcc-cs. A test that is
  not from CookCC says so, and its output is checked by hand.
- Expected files have LF line ends, kept by `.gitattributes`.
- A CookCC bug is fixed in cookcc with its own test there, not worked around here.

## 7. Working rules

- Until M6 is done, work is pushed directly to master once its tests pass, and then reported to the CookCC session for
  review (owner, 2026-12-19).
- Code style follows cookcc's CODE_STYLE.md where it fits C#: 4 spaces, braces on their own line and
  always there, a space before `(`, C# casing, and the Apache 2.0 header on new files. An
  `.editorconfig` carries it and `dotnet format` checks it in CI.
- Review the whole diff before each commit.
- Commit messages have no `Claude-Session:` lines.
- The machine has .NET SDK 11 with the .NET 10 and 11 runtimes, Visual Studio 2026 and JDK 8. Running the
  tests on .NET 8 here needs its runtime (`winget install Microsoft.DotNet.Runtime.8`); CI has it.
