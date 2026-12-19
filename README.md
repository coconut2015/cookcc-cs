# CookCC C# front end

Write lexers and LALR(1) parsers for C# the way [CookCC](https://github.com/coconut2015/cookcc)
does for Java: patterns and grammar rules are attributes on the methods that act on them, so the
grammar is ordinary C# code.

```csharp
[Lex (@"[0-9]+", Token = Tokens.INTEGER)]
long ParseNumber () => long.Parse (YyText ());

[Rule ("expr", "expr '+' expr", Args = new[] { 1, 3 })]
long Add (long a, long b) => a + b;
```

The tool reads the attributes with Roslyn, runs CookCC to compute the tables and writes the lexer
and parser, from MSBuild through a NuGet package.

**Status: in development, not usable yet.** It will support .NET 8 and newer, and needs a CookCC with the
XML Table Exchange format ([cookcc#93](https://github.com/coconut2015/cookcc/issues/93)), which is not
in a release yet. See [DESIGN.md](DESIGN.md) and [PLAN.md](PLAN.md).

## License

Apache License 2.0. See [LICENSE](LICENSE).
