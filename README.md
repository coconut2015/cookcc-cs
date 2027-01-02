# CookCC C# front end

Write lexers and LALR(1) parsers for C# the way [CookCC](https://github.com/coconut2015/cookcc)
does for Java: patterns and grammar rules are attributes on the methods that act on them, so the
grammar is ordinary C# code.

```csharp
using System;
using CookCC;

[CookCCOption]
public partial class Calculator
{
    [CookCCToken]
    private enum Tokens
    {
        INTEGER,
        [TokenGroup (TokenType.Left)]
        PLUS,
    }

    [Lex (@"[0-9]+", Token = Tokens.INTEGER)]
    private long ParseNumber () => long.Parse (YyText ());

    [Lex (@"\+", Token = Tokens.PLUS)]
    private void Plus () { }

    [Lex (@"[ \t\r\n]+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => throw new FormatException ($"{YyText ()} is not expected here.");

    [Rule ("program", "expr")]
    private void Print (long value) => Console.WriteLine (value);

    [Rule ("expr", "INTEGER")]
    private long Number (long value) => value;

    [Rule ("expr", "expr PLUS expr", Args = new[] { 1, 3 })]
    private long Add (long a, long b) => a + b;
}
```

`new Calculator ()` with `SetInput ("1 + 2 + 39")` and `YyParse ()` prints 42.

A source generator adds the API, such as `YyText ()`, as you type. When the project is built, the package runs
CookCC to compute the tables and writes the lexer and the parser. The built program needs neither CookCC nor Java.

**Status: in development, not released yet.** See [DESIGN.md](DESIGN.md) and [PLAN.md](PLAN.md).

The documentation is at <https://coconut2015.github.io/cookcc-cs/>. To build it from [docs_src](docs_src), run
`pip install -r docs_src/requirements.txt` and `sphinx-build -b html docs_src docs_src/_build/html`, and open
`docs_src/_build/html/index.html`.

## Quick start

You need the .NET SDK 8 or newer, and Java 8 or newer (`JAVA_HOME`, or `java` on the `PATH`).

1. The package is not on nuget.org yet, so build it. It contains CookCC: build a jar from the commit that
   [ci.yml](.github/workflows/ci.yml) names as `COOKCC_COMMIT`, copy it to `local/cookcc.jar`, and run
   `dotnet pack src/CookCC.Package -o local/packages`. The version is always the same for now, so after you pack it again,
   delete the old one that NuGet keeps: the folder `cookcc` in the one that `dotnet nuget locals global-packages --list`
   shows in the folder of your project.
2. Add `local/packages` to the package sources of your project, as [examples/nuget.config](examples/nuget.config) does, and
   the package:

   ```xml
   <PackageReference Include="CookCC" Version="0.1.0-dev" PrivateAssets="all" />
   ```
3. Write a grammar class, such as the one above, and build.

[examples/Calculator](examples/Calculator) is a whole project.

## Attributes

They are in the namespace `CookCC`.

| Attribute | On | Meaning |
|---|---|---|
| `CookCCOption` | a partial class | makes it a grammar; its properties are the options below |
| `CookCCToken` | an enum in the class | the tokens |
| `TokenGroup (type)` | a token | starts a precedence, higher than the one before: `Left`, `Right` or `NonAssoc` |
| `TokenName (name)` | a token | its name in messages about syntax errors |
| `Shortcut (name, pattern)` | the class or an action | names a pattern, which others use as `{name}` |
| `Lex (pattern)` | a method | calls it when the pattern matches. `Token`: the token to return, and then the result is its value; `State`: lexer states; `NoCase` |
| `Rule (symbol, symbols)` | a method | calls it when the symbols are found, and its result is the value of the first one. `Args`: which symbols to pass; `Precedence`: a token. `Value`: with `false`, the `int` that the method returns ends the parse |
| `Ignore (tokens)` | the class or an action | tokens that the parser skips. `Capture`: tokens to keep for `GetCapturedTerminals ()` |

| Option | Default | Meaning |
|---|---|---|
| `LexerTable`, `ParserTable` | `"compressed"` | `"ecs"` is faster and larger |
| `Start` | the symbol of the first rule | the start symbol |
| `TokenClass` | the enum in the class | a token enum outside of the class |
| `Position` | false | keeps the line, column and offset of each token and symbol |
| `LineMode` | false | matches line by line and counts the lines |
| `Bol` | false | adds `IsBol ()` and `SetBol ()` |
| `WarnBackup` | false | warns about lexer states that need to back up |

## Properties of the project

| Property | Meaning |
|---|---|
| `CookCCJar` | another CookCC jar than the one in the package; the environment variable `COOKCC_JAR` does the same for all projects |
| `CookCCCodeFolder` | a folder for the `*.cookcc.cs` files, for example to check them in; otherwise they are in `obj` |
| `CookCCGenerate` | `false` uses the files of that folder as they are, without Java. A warning says if they are out of date |
| `CookCCHeaderFile` | a file with comments for the top of the generated files; otherwise the comments at the top of the grammar |

## Benchmarks

[benchmarks](benchmarks) compares the generated lexers and parsers with GPLEX and GPPG, ANTLR, Parlot, csly and handwritten
code.

## License

Apache License 2.0. See [LICENSE](LICENSE).
