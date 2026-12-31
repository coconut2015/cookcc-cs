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
using System.Globalization;
using System.Text;

namespace Benchmarks;

/// <summary>What all tools do with the text of a token, so that only the lexers and parsers differ.</summary>
public static class Values
{
    public static double Number (ReadOnlySpan<char> text) => double.Parse (text, NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>Gets the value of a JSON string.</summary>
    /// <param name="text">the string with its quotes, which the lexer has checked</param>
    public static string Unquote (ReadOnlySpan<char> text)
    {
        text = text[1..^1];
        int escape = text.IndexOf ('\\');
        if (escape < 0)
        {
            return text.ToString ();
        }
        StringBuilder result = new StringBuilder (text.Length);
        while (escape >= 0)
        {
            result.Append (text[..escape]);
            char c = text[escape + 1];
            int length = 2;
            switch (c)
            {
                case 'b': result.Append ('\b'); break;
                case 'f': result.Append ('\f'); break;
                case 'n': result.Append ('\n'); break;
                case 'r': result.Append ('\r'); break;
                case 't': result.Append ('\t'); break;
                case 'u':
                    result.Append ((char)ushort.Parse (text.Slice (escape + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                    length = 6;
                    break;
                default: result.Append (c); break;
            }
            text = text[(escape + length)..];
            escape = text.IndexOf ('\\');
        }
        return result.Append (text).ToString ();
    }
}
