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
using CookCC.Grammar;

namespace CookCC.Tool;

/// <summary>Writes the part of a grammar class that depends on the tables. The API is in <see cref="ApiWriter"/>.</summary>
internal static class CodeWriter
{
    private const string Span = "global::System.ReadOnlySpan";

    /// <summary>Writes the file.</summary>
    /// <param name="model">the grammar, with a pattern or a rule.</param>
    /// <param name="tables">its tables.</param>
    /// <param name="values">the values of its symbols.</param>
    /// <returns>the C# code.</returns>
    public static string Write (GrammarModel model, XtxFile tables, SymbolValues values)
    {
        List<string> body =
        [
            "private static partial class YyTables",
            "{",
            "    // The source generator compares it with the grammar.",
            $"    public const string {ApiWriter.HashName} = \"{model.GetHash ()}\";",
            "}",
            "",
        ];
        TokenNumbers tokens = new TokenNumbers (model, tables);
        if (tables.Lexer != null)
        {
            body.AddRange (new LexerWriter (model, tables.Lexer, tokens, values).Write ());
        }
        if (tables.Parser != null)
        {
            body.AddRange (tables.Lexer != null ? [""] : []);
            body.AddRange (new ParserWriter (model, tables.Parser, tokens, values).Write ());
        }
        return ApiWriter.Part (model, body);
    }

    /// <summary>Writes a table as a property. The numbers are data of the assembly, so there is nothing to do at startup.</summary>
    /// <param name="name">the name of the property.</param>
    /// <param name="values">the numbers, those of one table.</param>
    /// <param name="type">the type of the numbers, or null for the smallest one.</param>
    /// <returns>the lines.</returns>
    public static IEnumerable<string> Table (string name, IReadOnlyList<int> values, string? type = null)
    {
        type ??= (values.Min (), values.Max ()) switch
        {
            ( >= 0, <= byte.MaxValue) => "byte",
            ( >= 0, <= ushort.MaxValue) => "ushort",
            ( >= short.MinValue, <= short.MaxValue) => "short",
            _ => "int",
        };
        yield return $"public static {Span}<{type}> {name} => new {type}[]";
        yield return "{";
        foreach (int[] row in values.Chunk (32))
        {
            yield return "    " + string.Join (",", row.Select (v => v.ToString (CultureInfo.InvariantCulture))) + ",";
        }
        yield return "};";
    }

    /// <summary>Indents lines; an empty one stays empty.</summary>
    /// <param name="lines">the lines.</param>
    /// <param name="depth">how many steps.</param>
    /// <returns>the new lines.</returns>
    public static IEnumerable<string> Indent (IEnumerable<string> lines, int depth = 1)
    {
        return lines.Select (l => l == "" ? "" : new string (' ', 4 * depth) + l);
    }
}
