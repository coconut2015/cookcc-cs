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

/// <summary>Counts the tokens of JSON: the patterns of <see cref="JsonGrammar"/>, without values.</summary>
[CookCCOption (LexerTable = Tables.Format)]
public partial class JsonTokens
{
    public static int Count (string text)
    {
        JsonTokens lexer = new JsonTokens ();
        lexer.SetInput (text);
        int count = 0;
        while (lexer.YyLex () != 0)
        {
            ++count;
        }
        return count;
    }

    [Lex (@"[""]([^""\\\x00-\x1f]|\\([""\\/bfnrt]|u[0-9a-fA-F]{4}))*[""]", Token = 's')]
    [Lex (@"-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?", Token = 'n')]
    [Lex ("true", Token = 't')]
    [Lex ("false", Token = 'f')]
    [Lex ("null", Token = '0')]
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
}
