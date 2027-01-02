# CookCC C# front end: grammar on the code

Status: design draft, 2026-12-17, with the findings of [SPIKES.md](SPIKES.md). Only the spikes exist;
[PLAN.md](PLAN.md) says in what order it will be. It uses the XML Table Exchange (XTX) format of CookCC,
which is on cookcc master but not in a release yet: https://github.com/coconut2015/cookcc/issues/93.

## 1. Summary

The grammar is written as attributes on the methods of a C# class, as with CookCC's Java
annotations. cookcc-cs (this repository) reads it, CookCC computes the tables, and cookcc-cs writes
the C# code.

## 2. How the pieces fit

    C# source -> cookcc-cs -> grammar.xcc -> cookcc -> grammar.xtx -> cookcc-cs -> generated C#

- **cookcc-cs reads the grammar** with Roslyn: the class, its attributed methods, their return and
  parameter types and the token enum. It writes them as a CookCC `.xcc` file, where each pattern and
  rule has an `id` that CookCC copies to its output and its error messages.
- **CookCC computes the tables** (`-lang xtx`) and knows nothing about C#.
- **cookcc-cs writes the code.** It matches each lexer case and parser rule back to its method by
  `id`.

Decided so far:

- The tool is written in C# on Roslyn and runs from MSBuild, shipped as a NuGet package.
- It runs the CookCC jar with the JDK found through `JAVA_HOME`. A bundled Java runtime or a native
  image of CookCC were considered and not chosen.
- The grammar is on the code, not in a flex/yacc style file.
- The same approach as the Java annotations (owner, 2026-12-17): the same tags, the same meaning of
  return types and `Args`, and generated lexer and parser code with the same members
  (`YYText`, `YYGetValue (n)` and so on). In C#, all their names start with `YY`, and simple values are
  properties (owner, 2027-01-01).

Two changes from Java, proposed because C# allows them:

- **A partial class instead of a generated base class.** The user writes
  `partial class Calculator` and cookcc-cs writes the rest of the class. Java needs a generated parent
  class, and a placeholder for it before the first run; C# needs neither, and the generated code can
  call the user's methods directly, private ones included.
- **Tokens as enum values.** A Java annotation cannot take a value of the user's own enum, so `@Lex`
  names its token as a string (cookcc issue 3). A C# attribute can: a property of type `object`
  accepts any enum constant, so `[Lex (@"[0-9]+", Token = Tokens.INTEGER)]` works, and the compiler
  checks the name and renaming the token renames the use.

With a partial class the user writes only the grammar, and cookcc-cs writes the rest of the class
in two generated parts, described in the next section.

## 3. Two generated parts

```
Calculator.cs           written by the user: the grammar and the actions
Calculator.api.g.cs     the source generator, as the user types: YYText, YYBegin (), ...
Calculator.cookcc.cs    the build step, with CookCC: tables, YYLex (), YYParse ()
```

All three are `partial class Calculator`, so the compiler joins them into one class.

### Why two parts

In Java, `CookCCByte` and `CookCCChar` let the IDE complete `yyText ()`, `begin ()` and the rest, and
check the code that uses them, while the user is still writing the grammar. That is why the user
writes a placeholder class that extends one of them before CookCC first runs.

C# can do better. A Roslyn source generator runs inside the compiler and the IDE, as the user types,
and adds code to the compilation without writing any file the user sees. But it must not start a
JVM: it runs on every keystroke and should not start external processes. So the work is split:

| | Source generator | Build step |
|---|---|---|
| Runs | In the IDE as the user types, and in every compile | In MSBuild before the compiler, only when the grammar changed |
| Needs | Roslyn only | Roslyn, CookCC and a JDK |
| Writes | The fixed API of the lexer and parser | Everything that depends on the tables |
| Output | In memory (visible in the IDE under the analyzer's generated files) | `Calculator.cookcc.cs`, which the user can check in |

### The source generator part

As soon as the user writes `[CookCCOption] partial class Calculator`, the generator adds the API that
`CookCCByte` / `CookCCChar` describe in Java: `YYText`, `YYLength`, `YYLess (n)`, `YYBegin ()`,
`YYPushInput ()`, `YYSetInput ()`, `YYGetValue (n)`, the position members and so on, with their fields
and bodies. These do not depend on the tables, only on the options on the attribute, such as Unicode
or `position`, which the generator reads to pick the right set.

It also declares the methods the build step implements, such as `YYLex ()` and `YYParse ()`, as
partial methods, so the user's code that calls them compiles and completes. They are the ones that need the tables
or the parser's stack, so most of the parser's API is among them. Until the build step has
written its part, the generator supplies bodies that throw `InvalidOperationException` ("grammar not
generated yet"); once the build step's file is in the compilation, it leaves them out.

Because it runs as the user types, it can also report mistakes on the attribute right away, the way
the Java annotation processor does: an `Args` index past the end of the rule, a parameter count that
does not match `Args`, a return type that cannot be a token. Mistakes in a pattern or a rule are
found by CookCC in the build step, which reports them at the attribute through the `id`.

### The build step part

The MSBuild step from the NuGet package runs before the compiler. It reads the grammar with the Roslyn of
the SDK, writes `.xcc` with an `id` for each pattern and rule, runs CookCC (`-lang xtx`) and writes
`Calculator.cookcc.cs`: the tables, `YYLex ()`, `YYParse ()` and the switch that calls the user's
actions. It uses only the API from the generator's part, and both come from the same package version.

When it writes the file:

- The step declares its inputs (the grammar source, the tool and CookCC versions) and its output, so
  MSBuild skips it, and starts no JVM, when nothing has changed.
- When the step does run, the tool writes the file only if its content changed, so an edit to an
  action alone leaves the file and its timestamp as they were. MSBuild compares times, so the output it
  watches is a separate stamp file (SPIKES.md, spike 4).
- With several target frameworks the step runs once, for the first one, and all of them use the file.
- Hot reload does not run the step: a changed grammar needs a build.
- The automatic step is optional: a user can run the tool by hand and check the generated file in,
  as many Java users do with the generated parent class.

### Namespace and class declaration

C# has namespaces but no packages; an assembly is a unit of the build and does not change names. All
parts of a partial class must declare the same class, so the generated parts take the namespace and
the declaration from the grammar class. Java does the same with the placeholder's package.

- **Namespace:** copied from `Calculator.cs`, whether it uses a block (`namespace MyApp.Calc { ... }`)
  or the file-scoped form (`namespace MyApp.Calc;`, C# 10). The generated parts always use the block
  form, which works on every C# version.
- **Nested classes:** if the grammar class is inside another class, every enclosing class must be
  `partial` too, and the generated parts repeat the nesting. The source generator reports an error
  when an enclosing class is not `partial`.
- **Generic classes:** the generated parts repeat the type parameters (`partial class Calculator<T>`). The token
  enum must be outside, since C# does not allow constants of a type inside a generic class in attributes.
- **Several files:** the order of patterns and rules matters, and the order of files in a project is that of the file
  system. So the file with `[CookCCOption]` is read first, and then the others by path.
- **Full names:** the generated code writes `global::` names, such as `global::System.IO.TextReader`,
  so neither a user type with the same name nor the user's `using` directives change what it means.
- **Access:** the generated parts leave out `public` or `internal`; C# takes it from the user's part.

### File header

Java copies the header comment and the class javadoc from the placeholder class it replaces, so the
user controls them through that file. C# has no placeholder, so both generated parts take their header
from the grammar file instead:

- **The comment at the top of `Calculator.cs`**, usually the copyright and license, is copied to the
  top of each generated part. They are parts of the same class, so the same copyright applies.
- **The class doc comment is not copied.** The compiler joins the doc comments of all parts of a
  partial class, so a copy would appear twice in the generated documentation; the user's comment on
  `Calculator.cs` already documents the class.
- **`// <auto-generated/>`** follows the copied comment. Analyzers and code style warnings skip files
  marked this way, so the generated code adds no warnings to the user's project. The generated code
  sets `#nullable` itself, since a marked file starts with nullable checks off.
- The property `CookCCHeaderFile` of the project can name a file whose content is used as the header instead.

```csharp
/*
 * Copyright (c) 2026, ...        <- copied from the top of Calculator.cs
 * Licensed under ...
 */
// <auto-generated/>
// Generated by cookcc-cs from Calculator.cs. Do not edit.
#nullable enable
```

### What this gives the user

- One file to write, no placeholder, and no file of theirs that the tool overwrites.
- Completion and type checks for the lexer and parser API from the first line.
- No runtime dependency: the API is generated into the class, not taken from a library. The NuGet
  package is needed only to build.
- Direct calls to the user's methods, private ones included.

### Templates

The tool writes the lexer and the parser with [Scriban](https://github.com/scriban/scriban) templates, in
`src/CookCC.Tool/Templates`. They look like the code that comes out, so that is where to optimize it: `LexerWriter` and
`ParserWriter` only compute the values. A name that is not in the data is an error, not a gap.

Only the tool uses Scriban, as one DLL in the package, whose license is in `THIRD-PARTY-NOTICES.txt`. The source generator
keeps its small filter for the API (`%if` in `ApiTemplate`): it runs inside the compiler, where the further packages that
Scriban needs on .NET Standard 2.0 could clash with those of the compiler.

## 4. Text input and Unicode

C# strings are UTF-16, like Java's, so the Java findings carry over: decode the input to UTF-16 once
and use CookCC's Unicode tables (`unicode="true"`), where a character above U+FFFF is matched as one
character (cookcc PR 118). A byte lexer would only pay off when the actions never read the token
text.

`StreamReader` detects and removes a byte order mark by default
(`detectEncodingFromByteOrderMarks`), so unlike Java no extra code is needed. The generated code
should keep that default when it opens a file.

## 5. Open questions

.NET 8 and newer are supported (owner, 2026-12-19). [PLAN.md](PLAN.md) section 2 has proposals for the
other questions: the attribute names, the Roslyn version, the storage of values, and what a rule
that returns `int` means.
