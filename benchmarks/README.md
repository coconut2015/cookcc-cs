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

![Bars of the times to parse JSON. For a large text, cookcc-cs is about as fast as GPLEX and GPPG, faster than ANTLR, and slower
than Parlot and handwritten code. For the first parse, only handwritten code is faster than cookcc-cs, and ANTLR and Parlot
take many times as long.](results.svg)

.NET 10.0.15 on an Intel Core Ultra 9 275HX with Windows 11, on 2027-01-01. **All times are in ms, and less is better.** Each
has the lowest and the highest mean of three runs, or one number if these are the same after rounding. The computer was
otherwise idle: all other programs together used about 0.2 of the 24 cores during the runs, and at most 0.4 before, between
and after them. Most results differ by less than 10% between the runs. Only those of ANTLR and csly differ by more: ANTLR
by up to two thirds, and csly by up to about a third. So do not read much into small differences there. The memory is what one
measurement allocates, at most, in the three runs.

**Calculator:** adds up statements such as `1 + 2 * (3.5 - 4) / 5;`.

| | 1000 texts of 28 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.11 - 0.12 | 0 | 0.51 - 0.52 | 0 |
| Parlot | 0.23 - 0.24 | 242 | 0.72 - 0.75 | 7 |
| CookCCEcs | 0.61 - 0.66 | 1359 | 1.7 - 1.8 | 469 |
| CookCC | 0.67 - 0.68 | 1359 | 1.9 - 2.0 | 469 |
| GplexGppg | 0.68 | 1492 | 1.7 | 1001 |
| Antlr | 1.6 - 1.7 | 5891 | 3.9 - 6.5 | 10247 |
| Csly | 18 - 22 | 92699 | 106 - 118 | 196200 |

**JSON:** makes dictionaries, lists, strings and numbers.

| | 1000 texts of 65 chars, ms | KB | One text of about 100,000 chars, ms | KB |
|---|---:|---:|---:|---:|
| Handwritten | 0.20 | 875 | 0.26 - 0.27 | 625 |
| Parlot | 0.38 - 0.39 | 1078 | 0.35 - 0.36 | 640 |
| CookCCEcs | 0.99 - 1.0 | 2422 | 0.83 - 0.84 | 928 |
| CookCC | 1.2 | 2422 | 1.1 | 928 |
| GplexGppg | 1.0 - 1.1 | 2750 | 1.0 - 1.1 | 1129 |
| Antlr | 1.7 | 7875 | 3.0 - 3.5 | 6095 |
| Csly | 20 - 27 | 84833 | 45 - 50 | 71263 |

**Only the lexer:** counts the tokens of the large JSON text, and makes no values.

| | ms | KB |
|---|---:|---:|
| Handwritten | 0.14 - 0.15 | 0 |
| CookCCEcs | 0.14 | 8 |
| CookCC | 0.37 - 0.38 | 8 |
| Gplex | 0.44 - 0.47 | 0.2 |
| Antlr | 0.76 - 0.87 | 1682 |
| Csly | 15 - 19 | 31198 |

**The first parse** of a small text in a new process, with the time that .NET needs to compile the code. Each run gives
the median of 21 processes, and the table has the lowest and the highest of these, or one number if they are the
same after rounding.

| | Calculator, ms | JSON, ms |
|---|---:|---:|
| Handwritten | 1.2 | 2.3 |
| CookCCEcs | 2.2 - 2.3 | 2.9 - 3.0 |
| CookCC | 2.5 - 2.6 | 3.1 |
| GplexGppg | 3.5 - 3.6 | 4.3 |
| Antlr | 27 - 28 | 22 - 24 |
| Parlot | 30 - 31 | 31 - 33 |
| Csly | 102 - 104 | 103 - 106 |

### What they say

These compare the averages of the three runs. Those of ANTLR are less certain, since it varies the most.

- **Large texts:** cookcc-cs is about as fast as GPLEX and GPPG, but with `"compressed"` it takes about 10% longer in the
  calculator. With `"ecs"` it is faster in JSON: there GPLEX and GPPG take about a quarter longer. ANTLR takes about three
  times as long as cookcc-cs in the calculator, and almost three to almost four times in JSON. Parlot is more than two to
  about three times as fast as cookcc-cs, and handwritten code three to more than four times.
- **Small texts:** cookcc-cs is about as fast as GPLEX and GPPG, but with `"compressed"` it takes about 10% longer in JSON. It
  needs the least memory of the generated ones. ANTLR takes about two and a half times as long in the calculator, and about
  one and a half to one and three quarter times in JSON. Parlot is two and a half to three times as fast as cookcc-cs, and
  handwritten code five to six times.
- **The lexer with `"ecs"`** is about as fast as the handwritten one, and almost three times as fast as with `"compressed"`.
  GPLEX, which has compressed tables too, takes about a fifth longer than `"compressed"`.
- **The first parse** takes up to about twice as long as with handwritten code. GPLEX and GPPG need about one and a half times
  as long as cookcc-cs, and ANTLR, Parlot and csly seven times as long or more.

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
Java, and for `pack` a CookCC jar in `local/cookcc.jar`, or its full path in `COOKCC_JAR`. In the root of the repository:

```
dotnet pack src/CookCC.Package -c Release -o local/packages
cd benchmarks
dotnet build Main -c Release
dotnet Main/bin/Release/net10.0/Benchmarks.dll check
dotnet Main/bin/Release/net10.0/Benchmarks.dll --filter "*"
dotnet Main/bin/Release/net10.0/Benchmarks.dll first
```

`python chart.py` draws the chart again from the tables above, after a change of them.

After a new `pack`, delete `local/nuget/cookcc` first: the version is always the same, so NuGet would use the old package.

`bash generate.sh`, with the paths that [the script](generate.sh) lists, writes the code of GPLEX,
GPPG and ANTLR again after a change of their grammars in [Main/Gplex](Main/Gplex) and [Main/Antlr](Main/Antlr). It is
checked in, so a build does not need these tools. The code of these tools has licenses of its own: [GPLEX](Main/Gplex/LICENSE-GPLEX.md), [GPPG](Main/Gplex/LICENSE-GPPG.md) and
[ANTLR](Main/Antlr/LICENSE-ANTLR.md).
