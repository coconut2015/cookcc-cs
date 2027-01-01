# M0 spike findings

Date: 2026-12-19. Windows 11, .NET SDK 11.0.100 (Roslyn 5.12) with the .NET 10.0.15 and 11.0.0 runtimes,
Visual Studio 2026 (its MSBuild only). Answers the six questions of M0 in [PLAN.md](PLAN.md).

The programs are in [spikes/](spikes/). The scripts need Git Bash and take a work folder as argument;
`BuildStep/run.sh` and `RollForward/run.sh` work on copies there.

## Summary

- The design holds: both parts join into one class in every order of events tried, and the build step runs once,
  only when an input changed, and never in a design-time build.
- **The tool must not bring its own Roslyn 4.8.** It could not read a project that uses newer C#. It loads the
  Roslyn of the SDK that builds the project. Only the source generator is bound to 4.8 (decision 5).
- **The attribute types need `[Embedded]`**, or two projects with `InternalsVisibleTo` get warnings
  (decision 7).
- **An action's type from another source generator is unknown** to both of our parts: an error (decision 10).
- **MSBuild needs a stamp file.** DESIGN.md keeps the time of an unchanged generated file, and with that file
  as the output of the target the step ran in every build.
- **Hot reload does not run the build step.** A new rule is accepted, and the old tables stay in use
  without a word.
- Span tables are as fast as arrays and cost nothing on the heap; typed values save the 24 bytes of each boxed
  `int` and about a third of the time (decisions 8 and 9).

## Spike 1: both parts in one compilation

`Parts/Harness` keeps one generator driver alive, as an IDE does, and plays events on it. Run with
`dotnet run --project spikes/Parts/Harness`, and with `-p:Roslyn=5.0.0` for a newer Roslyn. Both print:

```
first build, no generated file         body: throws    model: New        ok
build step wrote its file              body: left out  model: Modified   ok
typing inside a method body            body: left out  model: Unchanged  ok
generated file edited                  body: left out  model: Unchanged  ok
action renamed, file is stale          body: left out  model: Unchanged  CS0103 Calc.cookcc.cs
namespace renamed, file is stale       body: throws    model: Modified   CS0759 Calc.cookcc.cs; CS0103 Calc.cookcc.cs
grammar back as it was                 body: left out  model: Modified   ok
half typed member                      body: left out  model: Unchanged  CS1519 Calc.cs
attribute removed, file still there    body: no API    model: Removed    CS0759 Calc.cookcc.cs
grammar back as it was                 body: left out  model: New        ok
generated file deleted                 body: throws    model: Modified   ok
```

- The generator sees the build step's body as a `YyLex` with a body in the user's compilation. No member
  was ever duplicate or missing.
- `Parts/App` did the same with `dotnet build`: without the file it threw "grammar not generated yet", with it
  `YyLex ()` returned 42, and after deleting the file it threw again. No warnings.
- A stale file gives errors inside `Calculator.cookcc.cs` in the IDE until the next build, which writes the
  file before it compiles. After the last grammar attribute of a class is removed no build step would touch
  the file again, so the step must also **delete** the files of grammars that are gone.

## Spike 2: the attributes as generated types

`Attributes/LibA` has `InternalsVisibleTo ("LibB")` and `LibB` refers to it; both have a grammar. Built with the
compiler of the SDK and with the one of the first .NET 8 SDK (`Microsoft.Net.Compilers.Toolset` 4.8.0):

| | Compiler 4.8 | Compiler 5.12 | IDE (project as a compilation, Roslyn 4.8 and 5.0) |
|---|---|---|---|
| Plain `internal` types | CS0436 twice | CS0436 twice | CS0436 |
| With `[Microsoft.CodeAnalysis.Embedded]` | no warnings | no warnings | no warnings |

`[Embedded]` makes the compiler hide a type from other assemblies. The generator defines that attribute too, as
`internal sealed partial`; Roslyn 4.8 has no call for it yet. `ForAttributeWithMetadataName` finds the types.

## Spike 3: the build step's own compilation

`BuildStep/` is a project with two target frameworks, a `.targets` file and a small tool. The targets
write the sources, references, symbols and language version to a response file. In a project on C# 14 the
tool printed:

```
cookcc-cs spike: runtime 11.0.0, Roslyn 5.12.0.0, C# CSharp14, 4 sources, 0 syntax errors
  Integer: int (Struct, value type: True)
  ImplicitUsing: global::System.Collections.Generic.List<string> (Class, value type: False)
  UserType: global::App.Literal (Class, value type: False)
  OtherGenerator: Money (Error, value type: False)
```

- **Types from another generator** come out as an error type: the name as written, but no namespace and
  no way to know whether it is a value type or what it converts to. That is too little to write a typed
  field with a `global::` name. Our source generator cannot see the type either, since generators do not
  see each other's output. So it is an error in both, which says to declare the type in the project or in
  a referenced one. A user's own `partial` type that another generator only extends is known.
- **Roslyn version** (`run.sh <folder> old`): with Roslyn 4.8 the tool stops at "this Roslyn does not
  know C# 14.0". The tool therefore compiles against 4.8, does not ship it, and loads `Roslyn/bincore` of
  the running SDK (`$(NetCoreRoot)/sdk/$(NETCoreSdkVersion)`). Visual Studio's own MSBuild gives the same
  folder. `RoslynTargetsPath` does not: there it points to the build for .NET Framework. If the tool had
  4.8 next to it, that copy would be loaded first and the newer one refused.
- The step runs after `BeforeCompile`, or it misses the file with the implicit `using` directives.
- The tool adds the attribute source itself, as generator output is not in its inputs.

## Spike 4: when the build step runs

`run.sh <folder> cli` counts how often the tool started:

```
first build | runs: 1 | file: written
build again | runs: 0 | file: kept
action body edited | runs: 1 | file: kept
build again | runs: 0 | file: kept
pattern edited (the spike's output does not show it) | runs: 1 | file: kept
file added | runs: 1 | file: kept
file removed | runs: 1 | file: kept
symbol added | runs: 1 | file: kept
symbol removed | runs: 1 | file: kept
generated file deleted | runs: 1 | file: written
design-time build | runs: 0 | file: kept
design-time build, the compiler gets:       2 Calculator.cookcc.cs
after dotnet clean:
build only net11.0 | runs: 1 | file: written
```

(The 2 counts the two mentions of one item, its name and its full path.)

- **Stamp file.** With the generated file in the target's `Outputs`, "build again" ran the tool every
  time, because an unchanged file keeps its old time. Only a stamp is in `Outputs`; a missing generated
  file deletes the stamp. The response file is an input, so adding or removing a file, a reference or a
  symbol counts as a change.
- **An edit of any source runs the tool**, as MSBuild only knows times. The tool then has to compare the `.xcc`
  with the last one and start Java only if it differs.
- **Design-time builds** are skipped on `DesignTimeBuild` or `SkipCompilerExecution`, and still hand the
  existing file to the IDE.
- **Several target frameworks** (`race`): each asks for the target through the `MSBuild` task with the first
  framework, and MSBuild runs the same request once. Six clean builds: one run each. The price is that a rule
  inside `#if` for a later framework is not seen: the tables come from the first one.
- **Generated file next to the grammar** (`source`): 1 run, then 0, and `dotnet clean` keeps it.
- **`dotnet clean`** does not delete files listed in `FileWrites` when they are outside the framework's
  own folder in `obj/`, so the targets delete theirs.
- **Visual Studio's MSBuild.exe** (`vs`) builds it, on the same SDK, Roslyn and `dotnet`.
- **`dotnet watch --no-hot-reload`** ran the tool once for each edit, did not loop on the written file, and the
  new rule was in use.
- **`dotnet watch` with hot reload** did not run it at all:

```
started | runs: 1 | app prints: YyLex () = 5
action body edited | runs: 0 | app prints: YyLex () = 5
rule added | runs: 0 | app prints: YyLex () = 5
```

The last two points, and a checked-in file that is out of date, are one problem: tables that do not fit
the grammar. Proposal for M2 and M6: the build step writes a hash of the grammar model into its file, and
the source generator, which knows the model, reports a warning when its own hash differs.

### To check by a person

Not possible from the command line, and about ten minutes for each editor. In the folder of the repository:

```
dotnet pack src/CookCC.Package -o local/packages
```

This puts `local/cookcc.jar` into the package. The environment variable `COOKCC_JAR` must not be set when the editor starts,
so that it uses that one. Delete `local/nuget/cookcc`, where an older package may be, and `examples/Calculator/obj`. Open
`examples/Calculator/Calculator.csproj` in Visual Studio 2026 (and 2022 17.8, if there is one), or the folder
`examples/Calculator` in VS Code with the C# Dev Kit.

1. Do not build. After the packages are restored, the error list is empty, `YyText` completes inside `Calculator`, and
   `obj/Debug/cookcc` does not exist.
2. Build. F12 on `YyParse` in `Program.cs` goes to generated code, and the error list is still empty.
3. Build again: "up-to-date". Then delete `obj/Debug/cookcc/Examples.Calculator.cookcc.cs` and build: it must come back.
4. Change `"print"` in `[Lex ("print", ...)]` to `"show"`, and do not build: a warning COOKCC080 at the class name says
   that the generated code is not from this grammar. Build: it goes away.
5. Change it to `"show("` and build: an error COOKCC120 in the error list, and a double click goes to the pattern. Change
   it back to `"print"` and build: no errors.
6. Type in an action for a while: the files in `obj/Debug/cookcc` keep their times.
7. Visual Studio only: start with F5, change a pattern as in step 4 and apply hot reload. The old tables stay in use, and
   COOKCC080 should be in the error list.

## Spike 5: the tool on newer runtimes

`RollForward/run.sh` starts a `net8.0` program on .NET folders that hold only some of the runtimes:

| `RollForward` | 10 and 11 | only 10 | only 11 |
|---|---|---|---|
| `Minor` (the default) | does not start | does not start | does not start |
| `Major` | runs on 10 | runs on 10 | runs on 11 |
| `LatestMajor` | runs on 11 | runs on 10 | runs on 11 |

The tool needs **`LatestMajor`**, because of spike 3: the Roslyn of SDK 11 is built for .NET 10, and
`Major` would pick .NET 8 on a machine that has both. The targets start it with the `dotnet` of the SDK
(`DOTNET_HOST_PATH`), so the SDK's runtime is always there.

## Spike 6: tables and values

`Bench/run.sh`, three processes for each runtime, 25 rounds each after a warm-up, the variants taking
turns. .NET 8.0.34 came as a runtime package from NuGet. The table has the lowest and the highest of the
three medians. Single rounds were as much as twice the median, and once more than three times; an earlier
pair of runs on a busier machine was about twice as slow throughout, with the same order for tables and
for `int` values.

| Lexer loop, ns per char | .NET 8 | .NET 10 | .NET 11 |
|---|---|---|---|
| Spans, `byte` classes | 2.49-2.61 | 2.44-2.46 | 2.42-2.53 |
| Spans, `ushort` classes | 2.52-2.66 | 2.45-2.46 | 2.48-2.55 |
| `static readonly` arrays, `byte` classes | 2.55-2.65 | 2.46-2.49 | 2.48-2.53 |
| `static readonly` arrays, `ushort` classes | 2.57-2.69 | 2.46-2.51 | 2.44-2.55 |
| No bounds checks | 2.62-2.75 | 2.58-2.59 | 2.56-2.67 |

| First use in a new process (median of 9) | .NET 8 | .NET 10 | .NET 11 |
|---|---|---|---|
| Spans | 353 us, 4 KB | 326 us, 4 KB | 269 us, 3 KB |
| Arrays | 468 us, 239 KB | 480 us, 239 KB | 469 us, 238 KB |

(The array class of the benchmark holds both kinds of class table, 64 KB and 128 KB, so a real lexer
would allocate less.)

| Values, ns per shift or reduction | .NET 8 | .NET 10 | .NET 11 |
|---|---|---|---|
| `int` as `object`, 24 bytes each | 7.49-7.63 | 7.29-7.84 | 7.19-8.11 |
| `int` in a struct of `object` and `int` | 5.20-5.25 | 4.71-4.82 | 4.46-4.54 |
| `int` in a struct with a `long` and a `double` more | 8.13-8.24 | 5.01-5.03 | 4.80-4.85 |
| Reference as `object` | 4.79-5.08 | 5.36-5.52 | 5.44-6.21 |
| Reference in a struct of `object` and `int` | 5.43-5.73 | 4.82-5.00 | 5.71-6.68 |
| Reference in a struct with a `long` and a `double` more | 8.46-8.62 | 8.32-9.90 | 5.41-6.31 |

- **Tables:** the five loops are within the noise of each other, so spans win on memory and start-up.
  Nothing is gained by removing bounds checks. `byte` classes when there are fewer than 256 halve the
  largest table of a Unicode lexer.
- **Values:** a struct with only the fields the grammar needs is faster than boxing for `int` and about
  even for references. Each unused field costs, most of all on .NET 8, so the struct gets a field for a
  type only if an action returns it, and a grammar with no value types uses plain `object?`.
- These are small loops with a hand-made table of 337 states and 56 classes, not a whole lexer. M4 and M6
  measure those.

## M4: the generated lexer

Measured with real generated lexers: one for C# source with 50 keywords, 383 states and 54 character classes, on 5.3
million characters of C# source, with .NET 11. Three processes, 15 rounds each after a warm-up, the variants taking
turns. The table has the lowest and the highest of the three medians, in ns per character.

| Loop | All text in the buffer |
|---|---|
| `compressed`, `-eob off` | 3.79-3.92 |
| `compressed`, `-eob on` | 4.10-4.29 |
| `compressed`, `-eob on`, no bounds checks | 4.12-4.27 |
| `ecs` | 1.92-2.05 |
| `full` | 1.91-2.02 |

With the usual buffer of 4096 characters, the numbers for `-eob off`, `ecs` and `full` are the same or a little lower.

- **The end-of-buffer marker is not used.** It saves a test for each character in Java, but in C# the test of the loop
  is also the bounds check of the span, so there is nothing to save. The tool always runs CookCC with `-eob off`.
- **There is no `full` table.** With a column for each of the 65536 characters it is not faster, and it took 100 MB here. It
  had to be made at startup too, since the source cannot hold it.
- `ecs` is about twice as fast as `compressed`. For this lexer, the generated file has 260 KB with `ecs` and 192 KB with
  `compressed`; 131 KB of both are the character classes.

## M6: compared with the Java lexers

`JavaCompare/run.sh` makes a lexer in C# and one in Java from the same patterns, those of CookCC's `fastwc` test, both for
Unicode, and runs them on its 5 million characters of text from a string. Both build the text of no token. The numbers
are the medians of 15 rounds after a warm-up, in ns per character; three processes each gave nearly the same, except
for Java 17 with the last lexer.

| Patterns, tables | .NET 11 | Java 8 | Java 17 |
|---|---|---|---|
| Words, `compressed` | 3.71-3.73 | 3.70-3.71 | 3.89-3.91 |
| Words, `ecs` | 2.56-2.58 | 3.63-3.64 | 3.35-3.37 |
| Up to four words at once, `compressed` | 3.60-3.64 | 3.75-3.76 | 3.74-3.77 |
| Up to four words at once, `ecs` | 1.55-1.57 | 2.42-2.44 | 1.96-2.54 |
