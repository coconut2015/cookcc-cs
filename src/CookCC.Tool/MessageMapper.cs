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
using System.Text.RegularExpressions;
using CookCC.Grammar;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CookCC.Tool;

/// <summary>A message for the user.</summary>
/// <param name="IsError">whether it is an error.</param>
/// <param name="Id">such as COOKCC110.</param>
/// <param name="Range">where it is.</param>
/// <param name="Text">what is wrong.</param>
internal sealed record ToolMessage (bool IsError, string Id, SourceRange Range, string Text)
{
    /// <inheritdoc/>
    public override string ToString () => // the form of the compiler, which MSBuild and editors recognize
        $"{Range}: {(IsError ? "error" : "warning")} {Id}: {Text}";
}

/// <summary>Turns the messages of CookCC, which are about the .xcc, into ones about the C# code.</summary>
/// <param name="compilation">the project.</param>
/// <param name="grammar">the grammar class.</param>
/// <param name="lines">the lines of the .xcc, from <see cref="XccWriter"/>.</param>
internal sealed partial class MessageMapper (
    CSharpCompilation compilation, GrammarResult grammar, IReadOnlyDictionary<int, string> lines)
{
    // An id for each kind of message, so that a project can turn one off. They are never used again for something else.
    private static readonly Dictionary<string, string> _warnings = new Dictionary<string, string>
    {
        ["incomplete-state"] = "COOKCC101",
        ["no-rules"] = "COOKCC102",
        ["multiline"] = "COOKCC103",
        ["unreachable"] = "COOKCC104",
        ["empty-head"] = "COOKCC105",
        ["backup"] = "COOKCC106",
        ["no-eof-rule"] = "COOKCC107",
        ["shift-reduce"] = "COOKCC110",
        ["reduce-reduce"] = "COOKCC111",
        ["unused-token"] = "COOKCC112",
    };

    private static readonly Dictionary<string, string> _errors = new Dictionary<string, string>
    {
        ["pattern"] = "COOKCC120",
        ["rhs"] = "COOKCC121",
        ["grammar"] = "COOKCC122",
        ["input"] = "COOKCC123",
        ["internal"] = "COOKCC124",
    };

    private readonly Dictionary<string, SourceRange> _positions =
        grammar.Positions.GroupBy (p => p.Part).ToDictionary (p => p.Key, p => p.First ().Range);

    /// <summary>Turns a message of CookCC into one about the C# code.</summary>
    /// <param name="message">the message.</param>
    /// <returns>the message. One without a place that we know is at the class.</returns>
    public ToolMessage Map (XtxMessage message)
    {
        string id = message.IsError
            ? _errors.GetValueOrDefault (message.Type, "COOKCC129") : _warnings.GetValueOrDefault (message.Type, "COOKCC119");
        string text = ErrorPrefix ().Replace (message.Text, "");
        text = XccLine ().Replace (text, m => PartAt (m.Groups[1].Value) is string part
            ? $"({Short (_positions[part])})" : m.Value);
        // a message is one line, or an editor and the summary of a build would only show a part of it
        text = string.Join ("; ",
            text.Split (['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Replace (":; ", ": ");
        if (message.Section == "internal")
        {
            text = "internal error of CookCC: " + text;
        }
        return new ToolMessage (message.IsError, id, Place (message), text);
    }

    private static string Short (SourceRange range)
    {
        return $"{Path.GetFileName (range.Path)}({range.Lines.Start.Line + 1},{range.Lines.Start.Character + 1})";
    }

    private string? PartAt (string line)
    {
        return int.TryParse (line, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            && lines.TryGetValue (number, out string? part) && _positions.ContainsKey (part) ? part : null;
    }

    private SourceRange Place (XtxMessage message)
    {
        string? part = message.Id != null && _positions.ContainsKey (message.Id)
            ? message.Id : PartAt (message.Line?.ToString (CultureInfo.InvariantCulture) ?? "");
        if (part == null)
        {
            return _positions["class"];
        }
        return message.Type == "pattern" && message.Offset is int offset && Pattern (part) is string pattern
            ? PatternPlace (_positions[part + ".pattern"], pattern, offset) : _positions[part];
    }

    private string? Pattern (string part)
    {
        GrammarModel model = grammar.Model!;
        return part[0] switch
        {
            'l' => model.Lexes[int.Parse (part.AsSpan (1), CultureInfo.InvariantCulture)].Pattern,
            's' => model.Shortcuts[int.Parse (part.AsSpan (1), CultureInfo.InvariantCulture)].Pattern,
            _ => null,
        };
    }

    private SourceRange PatternPlace (SourceRange argument, string pattern, int offset)
    {
        int[] offsets = XccWriter.Pattern (pattern).Offsets;
        SyntaxTree? tree = compilation.SyntaxTrees.FirstOrDefault (t => t.FilePath == argument.Path);
        // the innermost node, since the argument of the attribute has the same place as the expression in it
        if (offset < 0 || tree?.GetRoot ().FindNode (argument.Span, getInnermostNodeForTie: true) is not ExpressionSyntax value)
        {
            return argument;
        }
        int index = offsets[Math.Min (offset, offsets.Length - 1)];
        return SourceRange.Of (Location.Create (tree, StringPlace.Find (value, compilation.GetSemanticModel (tree), index)));
    }

    // "Error on line 10: ", where the line is one of the .xcc
    [GeneratedRegex (@"^Error( on line [0-9]+)?: ")]
    private static partial Regex ErrorPrefix ();

    [GeneratedRegex (@"\(line ([0-9]+)\)")]
    private static partial Regex XccLine ();
}
