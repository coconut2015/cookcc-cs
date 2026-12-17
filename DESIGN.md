# CookCC C# front end: grammar on the code

Status: design draft, 2026-12-17. Nothing is implemented. It depends on the XML Table Exchange
(XTX) format of CookCC, which is not implemented either:
https://github.com/coconut2015/cookcc/issues/93.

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
  return types and `Args`, and generated lexer and parser code with the same methods
  (`YyText ()`, `YyGetValue (n)` and so on, in C# casing).

Two changes from Java, proposed because C# allows them:

- **A partial class instead of a generated base class.** The user writes
  `partial class Calculator` and cookcc-cs writes the other half. Java needs a generated parent
  class, and a placeholder for it before the first run; C# needs neither, and the generated code can
  call the user's methods directly, private ones included.
- **Tokens as enum values.** A Java annotation cannot take a value of the user's own enum, so `@Lex`
  names its token as a string (cookcc issue 3). A C# attribute can: a property of type `object`
  accepts any enum constant, so `[Lex (@"[0-9]+", Token = Tokens.INTEGER)]` works, and the compiler
  checks the name and renaming the token renames the use.

With a partial class the user writes only the grammar (`partial class Calculator`), and the tool
writes the other half to its own file (for example `Calculator.cookcc.cs`), which the user never
edits. The tool reads the attributes and method signatures with Roslyn before the compiler runs, so
the first build needs no placeholder class.

When the generated file is written:

- The MSBuild step declares its inputs (the grammar source, the tool and CookCC versions) and its
  output, so MSBuild skips it, and starts no JVM, when nothing has changed.
- When the step does run, the tool writes the file only if its content changed, so an edit to an
  action alone leaves the file and its timestamp as they were.
- The automatic step is optional: a user can run the tool by hand and check the generated file in,
  as many Java users do with the generated parent class.

## 3. Text input and Unicode

C# strings are UTF-16, like Java's, so the Java findings carry over: decode the input to UTF-16 once
and use CookCC's Unicode tables (`unicode="true"`), where a character above U+FFFF is matched as one
character (cookcc PR 118). A byte lexer would only pay off when the actions never read the token
text.

`StreamReader` detects and removes a byte order mark by default
(`detectEncodingFromByteOrderMarks`), so unlike Java no extra code is needed. The generated code
should keep that default when it opens a file.

## 4. Open questions

1. Attribute names: `[Lex]`, `[Rule]`, `[Shortcut]`, `[TokenGroup]` as in Java, or with a `CookCC`
   prefix to avoid clashes with the user's own attributes.
2. Roslyn as a source generator or as a separate MSBuild step. A source generator runs inside the
   compiler and the IDE and should not start an external process, but CookCC runs in a JVM, so a
   separate MSBuild step looks more likely.
3. Value types: `object` as in Java, or generated typed storage from the method signatures.
4. Which .NET versions to support.
