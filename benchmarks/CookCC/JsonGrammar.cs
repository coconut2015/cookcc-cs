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

#if ECS
namespace Benchmarks.CookCCEcs;
#else
namespace Benchmarks.CookCCCompressed;
#endif

/// <summary>Makes dictionaries, lists, strings, numbers and so on from JSON.</summary>
[CookCCOption (LexerTable = Tables.Format, ParserTable = Tables.Format)]
public partial class JsonGrammar
{
    [CookCCToken]
    private enum Token
    {
        STRING,
        NUMBER,
        TRUE,
        FALSE,
        NULL,
    }

    private object? _result;

    public static object? Parse (string text)
    {
        JsonGrammar grammar = new JsonGrammar ();
        grammar.SetInput (text);
        grammar.YyParse ();
        return grammar._result;
    }

    [Lex (@"[""]([^""\\\x00-\x1f]|\\([""\\/bfnrt]|u[0-9a-fA-F]{4}))*[""]", Token = Token.STRING)]
    private string String () => Values.Unquote (YyText ());

    [Lex (@"-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?", Token = Token.NUMBER)]
    private double Number () => Values.Number (YyText ());

    [Lex ("true", Token = Token.TRUE)]
    [Lex ("false", Token = Token.FALSE)]
    [Lex ("null", Token = Token.NULL)]
    [Lex (@"\{", Token = '{')]
    [Lex (@"\}", Token = '}')]
    [Lex (@"\[", Token = '[')]
    [Lex (@"\]", Token = ']')]
    [Lex (",", Token = ',')]
    [Lex (":", Token = ':')]
    private void Symbol () { }

    [Lex (@"[ \t\r\n]+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".")]
    private void Unknown () => throw new FormatException (YyText ());

    [Rule ("json", "value")]
    private void Json (object? value) => _result = value;

    [Rule ("value", "STRING")]
    private object? StringValue (string value) => value;

    [Rule ("value", "NUMBER")]
    private object? NumberValue (double value) => value;

    [Rule ("value", "TRUE")]
    private object? True () => true;

    [Rule ("value", "FALSE")]
    private object? False () => false;

    [Rule ("value", "NULL")]
    private object? Null () => null;

    [Rule ("value", "'{' members '}'", Args = new[] { 2 })]
    [Rule ("value", "'[' items ']'", Args = new[] { 2 })]
    private object? Container (object? value) => value;

    [Rule ("value", "'{' '}'")]
    private object? EmptyObject () => new Dictionary<string, object?> ();

    [Rule ("value", "'[' ']'")]
    private object? EmptyArray () => new List<object?> ();

    [Rule ("members", "STRING ':' value", Args = new[] { 1, 3 })]
    private Dictionary<string, object?> FirstMember (string name, object? value) => new Dictionary<string, object?> { [name] = value };

    [Rule ("members", "members ',' STRING ':' value", Args = new[] { 1, 3, 5 })]
    private Dictionary<string, object?> NextMember (Dictionary<string, object?> members, string name, object? value)
    {
        members[name] = value;
        return members;
    }

    [Rule ("items", "value")]
    private List<object?> FirstItem (object? value) => new List<object?> { value };

    [Rule ("items", "items ',' value", Args = new[] { 1, 3 })]
    private List<object?> NextItem (List<object?> items, object? value)
    {
        items.Add (value);
        return items;
    }

    private bool YyParseError (int token) => throw new FormatException (YyGetErrorMessage (token));
}
