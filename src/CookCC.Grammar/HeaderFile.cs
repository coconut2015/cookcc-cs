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

namespace CookCC.Grammar;

/// <summary>A file of the user whose text is the header of the generated files, in place of that of the grammar.</summary>
internal static class HeaderFile
{
    /// <summary>Makes the header of the text of the file.</summary>
    /// <param name="text">the text, which has to be comments.</param>
    /// <returns>the header, with a line end unless it is empty.</returns>
    public static string Header (string text)
    {
        text = text.Replace ("\r\n", "\n").Replace ('\r', '\n');
        return text == "" || text.EndsWith ("\n", StringComparison.Ordinal) ? text : text + "\n";
    }
}
