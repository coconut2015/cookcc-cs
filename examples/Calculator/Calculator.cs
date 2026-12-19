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
using System.Collections.Generic;
using CookCC;

namespace Examples;

/// <summary>A calculator with variables: reads statements such as <c>x = 1 + 2 * 3;</c> and <c>print x;</c>.</summary>
[CookCCOption (Position = true)]
[Shortcut ("digit", "[0-9]")]
public partial class Calculator
{
    [CookCCToken]
    private enum Token
    {
        [TokenName ("a number")]
        NUMBER,
        [TokenName ("a name")]
        NAME,
        [TokenName ("'print'")]
        PRINT,

        // from the lowest precedence to the highest
        [TokenGroup (TokenType.Left)]
        [TokenName ("'+'")]
        PLUS,
        [TokenName ("'-'")]
        MINUS,
        [TokenGroup (TokenType.Left)]
        [TokenName ("'*'")]
        TIMES,
        [TokenName ("'/'")]
        DIVIDE,
        [TokenGroup (TokenType.Right)]
        NEGATE,
    }

    private readonly Dictionary<string, double> _variables = [];

    // ---- the lexer ----

    [Lex (@"{digit}+(\.{digit}+)?", Token = Token.NUMBER)]
    private double Number () => double.Parse (YyText (), System.Globalization.CultureInfo.InvariantCulture);

    [Lex ("print", Token = Token.PRINT)]
    [Lex (@"\+", Token = Token.PLUS)]
    [Lex ("-", Token = Token.MINUS)]
    [Lex (@"\*", Token = Token.TIMES)]
    [Lex ("[/]", Token = Token.DIVIDE)]
    [Lex ("=", Token = '=')]
    [Lex (";", Token = ';')]
    [Lex (@"\(", Token = '(')]
    [Lex (@"\)", Token = ')')]
    private void Symbol () { }

    [Lex (@"[A-Za-z_][A-Za-z_0-9]*", Token = Token.NAME)]
    private string Name () => YyText ();

    [Lex (@"[ \t\r\n]+")]
    [Lex ("\"//\".*")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => Console.Error.WriteLine ($"line {YyLine ()}, column {YyColumn ()}: '{YyText ()}' is ignored");

    // ---- the parser ----

    [Rule ("program", "statement*")]
    private void Program () { }

    [Rule ("statement", "PRINT expr ';'", Args = new[] { 2 })]
    private void Print (double value) => Console.WriteLine (value.ToString (System.Globalization.CultureInfo.InvariantCulture));

    [Rule ("statement", "NAME '=' expr ';'", Args = new[] { 1, 3 })]
    private void Assign (string name, double value) => _variables[name] = value;

    // goes on after the next semicolon
    [Rule ("statement", "error ';'")]
    private void Error () { }

    [Rule ("expr", "NUMBER")]
    private double Constant (double value) => value;

    [Rule ("expr", "'(' expr ')'", Args = new[] { 2 })]
    private double Group (double value) => value;

    [Rule ("expr", "NAME")]
    private double Variable (string name) => _variables.GetValueOrDefault (name);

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
}
