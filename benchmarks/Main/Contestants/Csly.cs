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
using System.Linq;
using sly.buildresult;
using sly.lexer;
using sly.parser;
using sly.parser.generator;

namespace Benchmarks.Contestants;

/// <summary>csly with its generic lexer, which is faster than its regular expressions. The parsers are made once.</summary>
public static class Csly
{
    public static double Calc (string text) => Parse (CalcParser.Value, text);

    public static object? Json (string text) => Parse (JsonParser.Value, text);

    public static int Tokens (string text)
    {
        LexerResult<CslyJson.Token> result = JsonLexer.Value.Tokenize (text);
        if (result.IsError)
        {
            throw new FormatException (result.Error.ErrorMessage);
        }
        return result.Tokens.MainTokens ().Count (token => !token.IsEOS);
    }

    private static T Parse<TToken, T> (Parser<TToken, T> parser, string text) where TToken : struct, Enum
    {
        ParseResult<TToken, T> result = parser.Parse (text);
        return result.IsOk ? result.Result : throw new FormatException (result.Errors.FirstOrDefault ()?.ErrorMessage);
    }

    private static Parser<TToken, T> Make<TToken, T> (object grammar, string start) where TToken : struct, Enum
    {
        BuildResult<Parser<TToken, T>> result =
            new ParserBuilder<TToken, T> ().BuildParser (grammar, ParserType.EBNF_LL_RECURSIVE_DESCENT, start);
        return result.IsOk ? result.Result : throw new InvalidOperationException (string.Join ("\n", result.Errors.Select (e => e.Message)));
    }

    private static class CalcParser
    {
        public static readonly Parser<CslyCalc.Token, double> Value = Make<CslyCalc.Token, double> (new CslyCalc (), "program");
    }

    private static class JsonParser
    {
        public static readonly Parser<CslyJson.Token, object?> Value = Make<CslyJson.Token, object?> (new CslyJson (), "json");
    }

    private static class JsonLexer
    {
        public static readonly ILexer<CslyJson.Token> Value = LexerBuilder.BuildLexer<CslyJson.Token> ().Result;
    }
}

/// <summary>A prefix operator of csly cannot follow another one: it does not know <c>--1</c>.</summary>
public class CslyCalc
{
    public enum Token
    {
        [Double] DOUBLE = 1,
        [Int] INT,
        [Sugar ("+")] PLUS,
        [Sugar ("-")] MINUS,
        [Sugar ("*")] TIMES,
        [Sugar ("/")] DIVIDE,
        [Sugar ("(")] LEFT,
        [Sugar (")")] RIGHT,
        [Sugar (";")] SEMICOLON,
    }

    [Production ("program : statement*")]
    public double Program (List<double> values)
    {
        double sum = 0;
        foreach (double value in values)
        {
            sum += value;
        }
        return sum;
    }

    [Production ("statement : CslyCalc_expressions SEMICOLON[d]")]
    public double Statement (double value) => value;

    [Operand]
    [Production ("number : DOUBLE")]
    [Production ("number : INT")]
    public double Number (Token<Token> number) => Values.Number (number.Value);

    [Operand]
    [Production ("group : LEFT[d] CslyCalc_expressions RIGHT[d]")]
    public double Group (double value) => value;

    [Infix ("PLUS", Associativity.Left, 10)]
    public double Add (double a, Token<Token> op, double b) => a + b;

    [Infix ("MINUS", Associativity.Left, 10)]
    public double Subtract (double a, Token<Token> op, double b) => a - b;

    [Infix ("TIMES", Associativity.Left, 20)]
    public double Multiply (double a, Token<Token> op, double b) => a * b;

    [Infix ("DIVIDE", Associativity.Left, 20)]
    public double Divide (double a, Token<Token> op, double b) => a / b;

    [Prefix ("MINUS", Associativity.Right, 30)]
    public double Negate (Token<Token> op, double value) => -value;
}

/// <summary>The generic lexer has no numbers with a sign or an exponent. The sign is in a rule; exponents are missing, and
/// so are the checks of strings.</summary>
public class CslyJson
{
    public enum Token
    {
        [String (doEscape: false)] STRING = 1,
        [Double] DOUBLE,
        [Int] INT,
        [Sugar ("-")] MINUS,
        [Keyword ("true")] TRUE,
        [Keyword ("false")] FALSE,
        [Keyword ("null")] NULL,
        [Sugar ("{")] LEFT_BRACE,
        [Sugar ("}")] RIGHT_BRACE,
        [Sugar ("[")] LEFT_BRACKET,
        [Sugar ("]")] RIGHT_BRACKET,
        [Sugar (",")] COMMA,
        [Sugar (":")] COLON,
    }

    [Production ("json : value")]
    public object? Json (object? value) => value;

    [Production ("value : STRING")]
    public object? String (Token<Token> text) => Values.Unquote (text.Value);

    [Production ("value : DOUBLE")]
    [Production ("value : INT")]
    public object? Number (Token<Token> number) => Values.Number (number.Value);

    [Production ("value : MINUS[d] DOUBLE")]
    [Production ("value : MINUS[d] INT")]
    public object? Negative (Token<Token> number) => -Values.Number (number.Value);

    [Production ("value : TRUE[d]")]
    public object? True () => true;

    [Production ("value : FALSE[d]")]
    public object? False () => false;

    [Production ("value : NULL[d]")]
    public object? Null () => null;

    [Production ("value : LEFT_BRACE[d] RIGHT_BRACE[d]")]
    public object? EmptyObject () => new Dictionary<string, object?> ();

    [Production ("value : LEFT_BRACE[d] member nextMember* RIGHT_BRACE[d]")]
    public object? Object (object? first, List<object?> rest)
    {
        Dictionary<string, object?> members = new Dictionary<string, object?> ();
        Add (first);
        rest.ForEach (Add);
        return members;

        void Add (object? member)
        {
            KeyValuePair<string, object?> pair = (KeyValuePair<string, object?>)member!;
            members[pair.Key] = pair.Value;
        }
    }

    [Production ("member : STRING COLON[d] value")]
    public object? Member (Token<Token> name, object? value) => new KeyValuePair<string, object?> (Values.Unquote (name.Value), value);

    [Production ("nextMember : COMMA[d] member")]
    [Production ("nextItem : COMMA[d] value")]
    public object? Next (object? value) => value;

    [Production ("value : LEFT_BRACKET[d] RIGHT_BRACKET[d]")]
    public object? EmptyArray () => new List<object?> ();

    [Production ("value : LEFT_BRACKET[d] value nextItem* RIGHT_BRACKET[d]")]
    public object? Array (object? first, List<object?> rest)
    {
        List<object?> items = new List<object?> (rest.Count + 1) { first };
        items.AddRange (rest);
        return items;
    }
}
