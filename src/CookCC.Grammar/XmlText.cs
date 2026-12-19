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
using System.Xml;

namespace CookCC.Grammar;

/// <summary>What XML 1.0, the format of a .xcc file, can hold.</summary>
internal static class XmlText
{
    /// <summary>
    /// Finds a character that cannot be in XML, not even escaped: most control characters, half of a surrogate pair,
    /// U+FFFE and U+FFFF.
    /// </summary>
    /// <param name="text">the text.</param>
    /// <param name="start">where to start.</param>
    /// <returns>the index of the first one, or -1.</returns>
    public static int FindInvalid (string text, int start = 0)
    {
        for (int i = start; i < text.Length; ++i)
        {
            if (IsPair (text, i))
            {
                ++i;
            }
            else if (!XmlConvert.IsXmlChar (text[i]))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Finds out whether a character above U+FFFF starts at an index.</summary>
    /// <param name="text">the text.</param>
    /// <param name="index">the index.</param>
    /// <returns>whether it does.</returns>
    public static bool IsPair (string text, int index)
    {
        return index + 1 < text.Length && char.IsSurrogatePair (text[index], text[index + 1]);
    }

    /// <summary>
    /// Finds out whether a character is alone in quotes, as in a character token. A control character there becomes an
    /// escape.
    /// </summary>
    /// <param name="rhs">the right side of a rule.</param>
    /// <param name="index">the index of the character.</param>
    /// <returns>whether it is.</returns>
    public static bool IsQuoted (string rhs, int index)
    {
        int before = index > 0 && rhs[index - 1] == '\\' ? index - 2 : index - 1;
        return before >= 0 && rhs[before] == '\'' && index + 1 < rhs.Length && rhs[index + 1] == '\'';
    }
}
