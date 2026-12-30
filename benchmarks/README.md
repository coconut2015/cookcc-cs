# Benchmarks

Compares the lexers and parsers of cookcc-cs with those of other tools for C#, on the same texts and with the same results.

| Name | What it is |
|---|---|
| Handwritten | a method for each rule, as someone would write it without a tool |
| CookCC, CookCCEcs | cookcc-cs with the tables `"compressed"` (the default) and `"ecs"` |
| GplexGppg | GPLEX 1.2.3 and GPPG 1.5.3 from YaccLexTools: a DFA lexer and an LALR(1) parser, as in cookcc-cs |
| Antlr | ANTLR 4.13.1 with actions in the grammar and no parse tree |
| Parlot | Parlot 2.5.1, parser combinators with the fluent API; it has no lexer. Its source generator is not measured |
| Csly | csly 3.8.2, attributes on methods and a parser made at run time, with its generic lexer |

## Results

.NET 10.0.15 on an Intel Core Ultra 9 275HX with Windows 11, on 2026-12-30. **All times are in ms, and less is better.** Each
has the lowest and the highest mean of three runs. They are far apart, and other programs were running too, so do not read
much into small differences. The memory is what one measurement allocates.

**Calculator:** adds up statements such as `1 + 2 * (3.5 - 4) / 5;`.

| | 1000 texts of 28 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.17 - 0.30 | 0 | 0.86 - 1.0 | 0 |
| Parlot | 0.38 - 0.52 | 242 | 1.2 - 1.4 | 7 |
| CookCCEcs | 0.90 - 1.1 | 1352 | 2.5 - 3.2 | 469 |
| CookCC | 0.97 - 1.2 | 1352 | 3.1 - 3.3 | 469 |
| GplexGppg | 0.90 - 1.3 | 1492 | 2.7 - 3.3 | 1001 |
| Antlr | 2.3 - 3.0 | 5891 | 6.3 - 7.8 | 10247 |
| Csly | 27 - 33 | 92637 | 191 - 204 | 196200 |

**JSON:** makes dictionaries, lists, strings and numbers.

| | 1000 texts of 65 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.33 - 0.43 | 875 | 0.38 - 0.48 | 625 |
| Parlot | 0.54 - 0.80 | 1078 | 0.50 - 0.66 | 640 |
| CookCCEcs | 1.2 - 1.8 | 2414 | 1.2 - 1.3 | 928 |
| CookCC | 1.7 - 2.3 | 2414 | 1.7 - 1.9 | 928 |
| GplexGppg | 1.6 - 2.0 | 2750 | 1.4 - 1.9 | 1129 |
| Antlr | 2.2 - 3.4 | 7875 | 5.4 - 6.0 | 6095 |
| Csly | 29 - 33 | 84833 | 68 - 74 | 69932 |

**Only the lexer:** counts the tokens of the large JSON text, and makes no values.

| | ms | KB |
|---|---:|---:|
| Handwritten | 0.22 - 0.26 | 0 |
| CookCCEcs | 0.20 - 0.27 | 8 |
| CookCC | 0.57 - 0.72 | 8 |
| Gplex | 0.65 - 0.75 | 0.2 |
| Antlr | 1.2 - 1.3 | 1673 - 1682 |
| Csly | 25 - 29 | 31198 |

**The first parse** of a small text in a new process, with the time that .NET needs to compile the code. Each run gives
the median of 21 processes, and the table has the lowest and the highest of these.

| | Calculator, ms | JSON, ms |
|---|---:|---:|
| Handwritten | 1.7 - 2.0 | 3.2 - 3.8 |
| CookCCEcs | 3.2 - 3.8 | 4.5 - 5.0 |
| CookCC | 3.6 - 4.2 | 4.8 - 5.7 |
| GplexGppg | 5.7 - 6.8 | 6.9 - 8.6 |
| Antlr | 40 - 51 | 33 - 43 |
| Parlot | 41 - 59 | 47 - 60 |
| Csly | 157 - 180 | 166 - 181 |

### What they say

- **Large texts:** cookcc-cs is about as fast as GPLEX and GPPG in the calculator and faster in JSON with `"ecs"`, and two to
  five times as fast as ANTLR. Parlot is two to four times as fast as cookcc-cs, and handwritten code two to five times.
- **Small texts:** cookcc-cs is about as fast as GPLEX and GPPG, but with `"compressed"` it was slower in JSON in two of the
  three runs. It needs the least memory of the generated ones. ANTLR takes two to three times as long in the calculator, and
  from as long to three times in JSON. Parlot is one and a half to four times as fast as cookcc-cs, and handwritten code
  three to seven times.
- **The lexer with `"ecs"`** is about as fast as the handwritten one, and more than twice as fast as with `"compressed"`. With
  `"compressed"`, it is about as fast as GPLEX, which has compressed tables too.
- **The first parse** takes up to about twice as long as with handwritten code. GPLEX and GPPG need one and a half to two times
  as long as cookcc-cs, and ANTLR, Parlot and csly six times as long or more.

## What is measured

- All tools use the same functions to turn the text of a number or a string into its value ([Values.cs](Common/Values.cs)),
  except Parlot, whose parsers do that themselves.
- Each parse makes a new lexer and parser, as is usual for generated ones. Parlot and csly make their parser once, since
  that takes long; only the first parse has that time.
- The large texts are random, but the same in every run ([Inputs.cs](Common/Inputs.cs)). They leave out what csly cannot
  read: exponents in JSON, and `--1`. The lexer of csly also does not check what is in a string, and the sign of a number is a
  token of its own. Parlot takes some numbers and strings that JSON does not have, such as `1.`, and does not know `"\/"`.
- GPLEX has its default options for Unicode, with compressed tables. It can also write tables that are not compressed,
  which would be a closer match for `"ecs"`, but these are not measured.
- The source generator of Parlot, which is meant to make the first parse faster, is not measured either.
- In a parse, the generated lexers make a string for the text of each number and string, while handwritten code reads it in
  place. That is a part of their memory.
- ANTLR has its default prediction mode. It reads the text through `CharStreams.fromString`, as its documentation has it. That
  makes a copy with an `int` for each char, about 400 KB of the memory for a large text.
- `check` makes sure that all tools give the same results, that these are right, and that they reject the same wrong texts. It
  tries only some wrong texts: csly also takes `- 1` in JSON, for example.

## Running them

They are not a part of `cookcc-cs.sln`. You need the .NET SDK 10 or newer with the .NET 10 runtime, and what cookcc-cs needs:
Java, and `COOKCC_JAR` with the full path of the CookCC jar, also while they run. In the root of the repository:

```
dotnet pack src/CookCC.Package -c Release -o local/packages
cd benchmarks
dotnet build Main -c Release
dotnet Main/bin/Release/net10.0/Benchmarks.dll check
dotnet Main/bin/Release/net10.0/Benchmarks.dll --filter "*"
dotnet Main/bin/Release/net10.0/Benchmarks.dll first
```

After a new `pack`, delete `local/nuget/cookcc` first: the version is always the same, so NuGet would use the old package.

`bash generate.sh`, with the paths that [the script](generate.sh) lists, writes the code of GPLEX,
GPPG and ANTLR again after a change of their grammars in [Main/Gplex](Main/Gplex) and [Main/Antlr](Main/Antlr). It is
checked in, so a build does not need these tools. The code of these tools has licenses of its own: [GPLEX](Main/Gplex/LICENSE-GPLEX.md), [GPPG](Main/Gplex/LICENSE-GPPG.md) and
[ANTLR](Main/Antlr/LICENSE-ANTLR.md).
