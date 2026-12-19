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
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CookCC.Tool;

/// <summary>Finds where a character of a constant string is written in the source.</summary>
internal static class StringPlace
{
    /// <summary>Finds a character.</summary>
    /// <param name="expression">a constant expression of the type string.</param>
    /// <param name="model">the semantic model of its file, for the length of constants that it names.</param>
    /// <param name="offset">the index of the character in the string; its length means the end.</param>
    /// <returns>the character, with its whole escape; an empty place at the end; or the whole expression, or the constant
    /// in it, if the characters are not written there.</returns>
    public static TextSpan Find (ExpressionSyntax expression, SemanticModel model, int offset)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return Find (parenthesized.Expression, model, offset);
            case BinaryExpressionSyntax binary when binary.IsKind (SyntaxKind.AddExpression)
                && model.GetConstantValue (binary.Left).Value is string left:
                // between two strings, it is the first character of the right one
                return offset < left.Length
                    ? Find (binary.Left, model, offset) : Find (binary.Right, model, offset - left.Length);
            case LiteralExpressionSyntax literal when literal.Token.Value is string value:
                List<TextSpan> places = Characters (literal.Token.Text);
                // if this ever reads a string in another way than the compiler, the whole string is right
                if (places.Count == value.Length + 1 && offset <= value.Length)
                {
                    TextSpan place = places[offset];
                    return new TextSpan (literal.Token.SpanStart + place.Start, place.Length);
                }
                break;
        }
        return expression.Span;
    }

    /// <summary>Finds the characters of a string literal, and its end.</summary>
    /// <param name="text">the literal as it is in the source.</param>
    /// <returns>for each character of its value, where it is; and then an empty place at the end.</returns>
    internal static List<TextSpan> Characters (string text)
    {
        List<TextSpan> places = [];
        if (text.StartsWith ("\"\"\"", StringComparison.Ordinal))
        {
            AddRaw (text, places);
            return places;
        }
        bool verbatim = text.StartsWith ('@');
        int i = verbatim ? 2 : 1;
        while (i < text.Length - 1)
        {
            int length = 1;
            int characters = 1;
            if (verbatim)
            {
                length = text[i] == '"' ? 2 : 1;
            }
            else if (text[i] == '\\')
            {
                (length, characters) = Escape (text, i);
            }
            places.AddRange (Enumerable.Repeat (new TextSpan (i, length), characters));
            i += length;
        }
        places.Add (new TextSpan (i, 0));
        return places;
    }

    private static (int Length, int Characters) Escape (string text, int start)
    {
        switch (text[start + 1])
        {
            case 'x':
                int end = start + 2;
                while (end < start + 6 && char.IsAsciiHexDigit (text[end]))
                {
                    ++end;
                }
                return (end - start, 1);
            case 'u':
                return (6, 1);
            case 'U':
                // the compiler has checked the digits
                int code = int.Parse (text.AsSpan (start + 2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return (10, code > 0xffff ? 2 : 1);
            default:
                return (2, 1);
        }
    }

    private static void AddRaw (string text, List<TextSpan> places)
    {
        int quotes = text.TakeWhile (c => c == '"').Count ();
        int end = text.Length - quotes;
        TextLineCollection lines = SourceText.From (text, Encoding.UTF8).Lines;
        if (lines.Count == 1)
        {
            AddRange (quotes, end);
            places.Add (new TextSpan (end, 0));
            return;
        }
        // the white space before the closing quotes is not a part of any line, and neither is the last line end
        int indent = end - lines[^1].Start;
        for (int i = 1; i < lines.Count - 1; ++i)
        {
            TextLine line = lines[i];
            bool last = i == lines.Count - 2;
            AddRange (Math.Min (line.Start + indent, line.End), last ? line.End : line.EndIncludingLineBreak);
            if (last)
            {
                places.Add (new TextSpan (line.End, 0));
            }
        }

        void AddRange (int from, int to)
        {
            places.AddRange (Enumerable.Range (from, to - from).Select (p => new TextSpan (p, 1)));
        }
    }
}
