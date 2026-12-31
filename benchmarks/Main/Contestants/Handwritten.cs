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

namespace Benchmarks.Contestants;

/// <summary>What someone would write without a tool: a method for each rule, over a string.</summary>
public static class Handwritten
{
    public static double Calc (string text) => new CalcParser (text).Parse ();

    public static object? Json (string text) => new JsonParser (text).Parse ();

    public static int Tokens (string text)
    {
        JsonLexer lexer = new JsonLexer (text);
        int count = 0;
        while (lexer.Next () != '\0')
        {
            ++count;
        }
        return count;
    }

    private static FormatException Unexpected (string text, int position) =>
        new FormatException (position < text.Length ? $"'{text[position]}' at {position}" : "end of the input");

    private static int Digits (string text, int position)
    {
        int start = position;
        while (position < text.Length && char.IsAsciiDigit (text[position]))
        {
            ++position;
        }
        return position > start ? position : throw Unexpected (text, position);
    }

    private static int Space (string text, int position)
    {
        while (position < text.Length && text[position] is ' ' or '\t' or '\r' or '\n')
        {
            ++position;
        }
        return position;
    }

    private struct CalcParser (string text)
    {
        private int _position = 0;

        public double Parse ()
        {
            double sum = 0;
            while (Peek () != '\0')
            {
                sum += Sum ();
                Expect (';');
            }
            return _position == text.Length ? sum : throw Unexpected (text, _position);
        }

        private char Peek ()
        {
            _position = Space (text, _position);
            return _position < text.Length ? text[_position] : '\0';
        }

        private void Expect (char c)
        {
            if (Peek () != c)
            {
                throw Unexpected (text, _position);
            }
            ++_position;
        }

        private double Sum ()
        {
            double value = Product ();
            while (Peek () is '+' or '-')
            {
                bool plus = text[_position++] == '+';
                double right = Product ();
                value = plus ? value + right : value - right;
            }
            return value;
        }

        private double Product ()
        {
            double value = Unary ();
            while (Peek () is '*' or '/')
            {
                bool times = text[_position++] == '*';
                double right = Unary ();
                value = times ? value * right : value / right;
            }
            return value;
        }

        private double Unary ()
        {
            switch (Peek ())
            {
                case '-':
                    ++_position;
                    return -Unary ();
                case '(':
                    ++_position;
                    double value = Sum ();
                    Expect (')');
                    return value;
                default:
                    int start = _position;
                    _position = Digits (text, _position);
                    if (_position < text.Length && text[_position] == '.')
                    {
                        _position = Digits (text, _position + 1);
                    }
                    return Values.Number (text.AsSpan (start, _position - start));
            }
        }
    }

    /// <summary>Finds the tokens, which are the first character of each, but '0' for all numbers.</summary>
    private struct JsonLexer (string text)
    {
        private int _start = 0;
        private int _end = 0;

        public readonly ReadOnlySpan<char> Text => text.AsSpan (_start, _end - _start);

        public readonly FormatException Unexpected () => Handwritten.Unexpected (text, _start);

        /// <summary>Goes to the next token.</summary>
        /// <returns>the token; '\0' is the end of the input</returns>
        public char Next ()
        {
            _start = _end = Space (text, _end);
            if (_start == text.Length)
            {
                return '\0';
            }
            char c = text[_start];
            switch (c)
            {
                case '{' or '}' or '[' or ']' or ',' or ':':
                    ++_end;
                    return c;
                case '"':
                    String ();
                    return c;
                case 't':
                    Word ("true");
                    return c;
                case 'f':
                    Word ("false");
                    return c;
                case 'n':
                    Word ("null");
                    return c;
                default:
                    Number ();
                    return '0';
            }
        }

        private void Word (string word)
        {
            if (string.CompareOrdinal (text, _start, word, 0, word.Length) != 0)
            {
                throw Unexpected ();
            }
            _end += word.Length;
        }

        private void String ()
        {
            for (++_end; _end < text.Length && text[_end] >= ' '; ++_end)
            {
                if (text[_end] == '"')
                {
                    ++_end;
                    return;
                }
                if (text[_end] == '\\')
                {
                    ++_end;
                    char c = _end < text.Length ? text[_end] : '\0';
                    if (c == 'u')
                    {
                        for (int i = 0; i < 4; ++i)
                        {
                            if (++_end >= text.Length || !char.IsAsciiHexDigit (text[_end]))
                            {
                                throw Unexpected ();
                            }
                        }
                    }
                    else if (c is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't'))
                    {
                        throw Unexpected ();
                    }
                }
            }
            throw Unexpected ();
        }

        private void Number ()
        {
            if (text[_end] == '-')
            {
                ++_end;
            }
            _end = _end < text.Length && text[_end] == '0' ? _end + 1 : Digits (text, _end);
            if (_end < text.Length && text[_end] == '.')
            {
                _end = Digits (text, _end + 1);
            }
            if (_end < text.Length && text[_end] is 'e' or 'E')
            {
                ++_end;
                _end = Digits (text, _end < text.Length && text[_end] is '+' or '-' ? _end + 1 : _end);
            }
        }
    }

    private struct JsonParser (string text)
    {
        private JsonLexer _lexer = new JsonLexer (text);

        public object? Parse ()
        {
            object? value = Value (_lexer.Next ());
            return _lexer.Next () == '\0' ? value : throw _lexer.Unexpected ();
        }

        private object? Value (char token)
        {
            switch (token)
            {
                case '{': return Object ();
                case '[': return Array ();
                case '"': return Values.Unquote (_lexer.Text);
                case '0': return Values.Number (_lexer.Text);
                case 't': return true;
                case 'f': return false;
                case 'n': return null;
                default: throw _lexer.Unexpected ();
            }
        }

        private Dictionary<string, object?> Object ()
        {
            Dictionary<string, object?> members = new Dictionary<string, object?> ();
            char token = _lexer.Next ();
            if (token == '}')
            {
                return members;
            }
            while (token == '"')
            {
                string name = Values.Unquote (_lexer.Text);
                if (_lexer.Next () != ':')
                {
                    break;
                }
                members[name] = Value (_lexer.Next ());
                token = _lexer.Next ();
                if (token == '}')
                {
                    return members;
                }
                if (token != ',')
                {
                    break;
                }
                token = _lexer.Next ();
            }
            throw _lexer.Unexpected ();
        }

        private List<object?> Array ()
        {
            List<object?> items = new List<object?> ();
            char token = _lexer.Next ();
            if (token == ']')
            {
                return items;
            }
            while (true)
            {
                items.Add (Value (token));
                token = _lexer.Next ();
                if (token == ']')
                {
                    return items;
                }
                if (token != ',')
                {
                    throw _lexer.Unexpected ();
                }
                token = _lexer.Next ();
            }
        }
    }
}
