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

namespace CookCC.Grammar;

/// <summary>The names of what is written for the grammar classes.</summary>
internal static class GrammarFiles
{
    /// <summary>
    /// Tells any two grammar classes apart, also when the code is wrong: a class A.B and a namespace A.B can both have
    /// a C.
    /// </summary>
    /// <param name="model">the grammar.</param>
    /// <returns>a text that no other grammar class of the project has.</returns>
    public static string Key (GrammarModel model)
    {
        return string.Join ("|", model.Types.Select (t => t.Keyword + " " + t.Name).Prepend (model.Namespace));
    }

    /// <summary>Gets a name for a grammar class. No two differ only in upper and lower case.</summary>
    /// <param name="key">the <see cref="Key"/> of the class.</param>
    /// <param name="keys">those of all grammar classes.</param>
    /// <returns>the name, without an extension.</returns>
    public static string Name (string key, IEnumerable<string> keys)
    {
        string name = DisplayName (key);
        // the order of the files can be another one on the next machine
        int before = keys.Where (k => string.CompareOrdinal (k, key) < 0).Select (DisplayName)
            .Count (n => string.Equals (n, name, StringComparison.OrdinalIgnoreCase));
        return name + (before == 0 ? "" : $"-{before + 1}");
    }

    // The full name of the class. C<T> and C<T, U> are two classes, so the type parameters are a part of it; braces can be
    // in a file name.
    private static string DisplayName (string key)
    {
        IEnumerable<string> names = key.Split ('|').Select ((p, i) => i == 0 ? p : p.Substring (NameStart (p)));
        string name = string.Join (".", names.Where (n => n != "")).Replace ("@", "").Replace ('<', '{').Replace ('>', '}');
        return IsDevice (name.Split ('.')[0]) ? "_" + name : name;

        // the keyword can be two words, and the name can have spaces between its type parameters
        static int NameStart (string type) =>
            type.StartsWith ("record struct ", StringComparison.Ordinal) ? "record struct ".Length : type.IndexOf (' ') + 1;
    }

    // Windows has no files with these names, nor with one of them before the first dot.
    private static bool IsDevice (string name)
    {
        name = name.ToUpperInvariant ();
        return name is "CON" or "PRN" or "AUX" or "NUL" || (name.Length == 4 && name[3] is >= '0' and <= '9'
            && (name.StartsWith ("COM", StringComparison.Ordinal) || name.StartsWith ("LPT", StringComparison.Ordinal)));
    }
}
