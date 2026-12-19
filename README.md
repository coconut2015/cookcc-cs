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

The tool reads the attributes with Roslyn, runs CookCC to compute the tables and writes the lexer
and parser, from MSBuild through a NuGet package.

**Status: in development, not usable yet.** It will support .NET 8 and newer, and needs a CookCC with the
XML Table Exchange format ([cookcc#93](https://github.com/coconut2015/cookcc/issues/93)), which is not
in a release yet. See [DESIGN.md](DESIGN.md) and [PLAN.md](PLAN.md).

## License

Apache License 2.0. See [LICENSE](LICENSE).
