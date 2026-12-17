# CookCC C# front end

Write lexers and LALR(1) parsers for C# the way [CookCC](https://github.com/coconut2015/cookcc)
does for Java: patterns and grammar rules are attributes on the methods that act on them, so the
grammar is ordinary C# code.

```csharp
[Lex (@"[0-9]+", Token = Tokens.INTEGER)]
int ParseInt () => int.Parse (YyText ());

[Rule ("expr", "expr '+' expr", Args = new[] { 1, 3 })]
int Add (int a, int b) => a + b;
```

The tool reads the attributes with Roslyn, runs CookCC to compute the tables and writes the lexer
and parser, from MSBuild through a NuGet package.

**Status: design stage. Nothing is implemented yet.** It depends on the XML Table Exchange format of
CookCC ([cookcc#93](https://github.com/coconut2015/cookcc/issues/93)). See [DESIGN.md](DESIGN.md).

## License

Apache License 2.0. See [LICENSE](LICENSE).
