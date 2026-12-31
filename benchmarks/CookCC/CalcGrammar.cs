/*
 * Copyright (c) 2026, Heng Yuan
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using System;
using CookCC;

#if ECS
namespace Benchmarks.CookCCEcs;
#else
namespace Benchmarks.CookCCCompressed;
#endif

/// <summary>Adds up the values of statements such as <c>1 + 2 * 3;</c>.</summary>
[CookCCOption (LexerTable = Tables.Format, ParserTable = Tables.Format)]
public partial class CalcGrammar
{
    [CookCCToken]
    private enum Token
    {
        NUMBER,
        [TokenGroup (TokenType.Left)]
        PLUS,
        MINUS,
        [TokenGroup (TokenType.Left)]
        TIMES,
        DIVIDE,
        [TokenGroup (TokenType.Right)]
        NEGATE,
    }

    private double _sum;

    public static double Parse (string text)
    {
        CalcGrammar grammar = new CalcGrammar ();
        grammar.SetInput (text);
        grammar.YyParse ();
        return grammar._sum;
    }

    [Lex (@"[0-9]+(\.[0-9]+)?", Token = Token.NUMBER)]
    private double Number () => Values.Number (YyText ());

    [Lex (@"\+", Token = Token.PLUS)]
    [Lex ("-", Token = Token.MINUS)]
    [Lex (@"\*", Token = Token.TIMES)]
    [Lex ("[/]", Token = Token.DIVIDE)]
    [Lex (@"\(", Token = '(')]
    [Lex (@"\)", Token = ')')]
    [Lex (";", Token = ';')]
    private void Symbol () { }

    [Lex (@"[ \t\r\n]+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => throw new FormatException (YyText ());

    [Rule ("program", "")]
    private void Empty () { }

    [Rule ("program", "program expr ';'", Args = new[] { 2 })]
    private void Statement (double value) => _sum += value;

    [Rule ("expr", "NUMBER")]
    private double Constant (double value) => value;

    [Rule ("expr", "'(' expr ')'", Args = new[] { 2 })]
    private double Group (double value) => value;

    [Rule ("expr", "expr PLUS expr", Args = new[] { 1, 3 })]
    private double Add (double a, double b) => a + b;

    [Rule ("expr", "expr MINUS expr", Args = new[] { 1, 3 })]
    private double Subtract (double a, double b) => a - b;

    [Rule ("expr", "expr TIMES expr", Args = new[] { 1, 3 })]
    private double Multiply (double a, double b) => a * b;

    [Rule ("expr", "expr DIVIDE expr", Args = new[] { 1, 3 })]
    private double Divide (double a, double b) => a / b;

    [Rule ("expr", "MINUS expr", Args = new[] { 2 }, Precedence = Token.NEGATE)]
    private double Negate (double value) => -value;

    private bool YyParseError (int token) => throw new FormatException (YyGetErrorMessage (token));
}
