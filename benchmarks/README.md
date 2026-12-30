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
has the lowest and the highest mean of three runs. They are far apart for the small texts, so do not read much into small
differences. The memory is what one measurement allocates. Parlot's JSON was
measured on its own after the others.

**Calculator:** adds up statements such as `1 + 2 * (3.5 - 4) / 5;`.

| | 1000 texts of 28 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.14 - 0.25 | 0 | 0.63 - 0.87 | 0 |
| Parlot | 0.30 - 0.44 | 242 | 1.0 - 1.1 | 7 |
| CookCCEcs | 1.1 - 1.7 | 9289 | 1.9 - 2.2 | 469 |
| CookCC | 1.2 - 1.8 | 9289 | 2.2 - 2.4 | 469 |
| GplexGppg | 0.83 - 1.3 | 1492 | 2.2 - 2.6 | 1001 |
| Antlr | 1.8 - 3.1 | 5891 | 5.3 - 6.2 | 10247 |
| Csly | 20 - 30 | 92637 | 150 - 187 | 196200 |

**JSON:** makes dictionaries, lists, strings and numbers.

| | 1000 texts of 65 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.29 - 0.39 | 875 | 0.35 - 0.36 | 625 |
| Parlot | 0.40 - 0.62 | 1078 | 0.39 - 0.59 | 640 |
| CookCCEcs | 1.3 - 2.1 | 10281 | 0.91 - 1.0 | 928 |
| CookCC | 1.5 - 2.7 | 10281 | 1.1 - 1.4 | 928 |
| GplexGppg | 1.4 - 1.8 | 2750 | 1.3 - 1.5 | 1129 |
| Antlr | 2.5 - 3.1 | 7875 | 4.2 - 6.3 | 6095 |
| Csly | 26 - 29 | 84833 | 64 - 85 | 69932 |

**Only the lexer:** counts the tokens of the large JSON text, and makes no values.

| | ms | KB |
|---|---:|---:|
| Handwritten | 0.17 - 0.18 | 0 |
| CookCCEcs | 0.19 - 0.22 | 8 |
| CookCC | 0.48 - 0.54 | 8 |
| GplexGppg | 0.52 - 0.61 | 0.2 |
| Antlr | 0.95 - 1.1 | 1673 |
| Csly | 20 - 22 | 31198 |

**The first parse** of a small text in a new process, with the time that .NET needs to compile the code. Each run gives
the median of 21 processes, and the table has the lowest and the highest of these.

| | Calculator, ms | JSON, ms |
|---|---:|---:|
| Handwritten | 1.5 - 1.7 | 2.8 - 3.6 |
| CookCCEcs | 2.8 - 3.2 | 3.7 - 4.5 |
| CookCC | 3.2 - 3.7 | 3.8 - 4.9 |
| GplexGppg | 4.8 - 5.7 | 5.8 - 6.8 |
| Antlr | 35 - 43 | 29 - 34 |
| Parlot | 39 - 52 | 42 - 58 |
| Csly | 151 - 181 | 150 - 170 |

### What they say

- **Large texts:** cookcc-cs is about as fast as GPLEX and GPPG in the calculator and faster in JSON with `"ecs"`, and two to
  seven times as fast as ANTLR. Parlot is about twice as fast as cookcc-cs, and handwritten code two to four times.
- **The lexer with `"ecs"`** is nearly as fast as the handwritten one, and more than twice as fast as with `"compressed"`.
- **Small texts are a weak point of cookcc-cs.** Each new lexer makes a buffer of 4096 chars, which is most of the 9 KB for
  each parse. With `SetBufferSize (64)` the small calculator texts took 0.8 - 0.9 ms and 1414 KB, in one run in which GPLEX and
  GPPG took 1.0 ms.
- **The first parse** is where the generated code of cookcc-cs is best: ANTLR, Parlot and csly need
  about six times as long or more.

## What is measured

- All tools use the same functions to turn the text of a number or a string into its value ([Values.cs](Common/Values.cs)),
  except Parlot, whose parsers do that themselves.
- Each parse makes a new lexer and parser, as is usual for generated ones. Parlot and csly make their parser once, since
  that takes long; only the first parse has that time.
- The large texts are random, but the same in every run ([Inputs.cs](Common/Inputs.cs)). They leave out what csly cannot
  read: exponents in JSON, and `--1`. The lexer of csly also does not check what is in a string, and the sign of a number is a
  token of its own. Parlot takes some numbers and strings that JSON does not have, such as `1.`, and does not know `"\/"`.
- `check` makes sure that all tools give the same results, that these are right, and that they reject the same wrong texts.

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

[generate.sh](generate.sh) writes the code of GPLEX, GPPG and ANTLR again after a change of their grammars in
[Main/Gplex](Main/Gplex) and [Main/Antlr](Main/Antlr). It is checked in, so a build does not need these tools. The code of
GPLEX and GPPG has licenses of its own: [GPLEX](Main/Gplex/LICENSE-GPLEX.md), [GPPG](Main/Gplex/LICENSE-GPPG.md).
