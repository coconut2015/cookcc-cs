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
using CookCC.Grammar;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tool;

/// <summary>
/// Writes <c>YyLex ()</c>, after the Java template of CookCC without the end-of-buffer marker (<c>-eob off</c>),
/// which makes the loop slower in C# (SPIKES.md, M4), and the tables of the lexer. Members of the user are only used with
/// <c>this.</c>, so a local variable can have any name.
/// </summary>
internal sealed class LexerWriter
{
    private readonly GrammarModel _model;
    private readonly XtxLexer _lexer;
    private readonly TokenNumbers _tokens;
    private readonly SymbolValues _values;
    private readonly bool _compressed;

    // With ecs, a state is the index of its row in the table; the first number of the row is the accept value.
    private readonly int _rowLength;

    // whether something has to be done for a line end after each token
    private readonly bool _newLines;

    /// <summary>Prepares to write a lexer.</summary>
    /// <param name="model">the grammar.</param>
    /// <param name="lexer">the tables of its lexer.</param>
    /// <param name="tokens">the numbers of the tokens.</param>
    /// <param name="values">the values of the tokens.</param>
    public LexerWriter (GrammarModel model, XtxLexer lexer, TokenNumbers tokens, SymbolValues values)
    {
        _model = model;
        _lexer = lexer;
        _tokens = tokens;
        _values = values;
        _compressed = lexer.Table == "compressed";
        _rowLength = _compressed ? 1 : 1 + lexer.Arrays["next"].Columns;
        _newLines = lexer.Bol || lexer.LineMode;
    }

    /// <summary>Writes the members.</summary>
    /// <returns>the lines.</returns>
    public IEnumerable<string> Write ()
    {
        return
        [
            "public partial int YyLex ()",
            "{",
            .. CodeWriter.Indent (Lex ()),
            "}",
            "",
            .. GroupText (),
            .. _model.HasParser ? [] : (string[])["", "public partial object? YyValue ()", "{", "    return _yyValue;", "}"],
            .. ResultToken (),
            "",
            "private static partial class YyTables",
            "{",
            .. CodeWriter.Indent (Tables ()),
            "}",
        ];
    }

    // ---- the loop ----

    private IEnumerable<string> Lex ()
    {
        return
        [
            .. _newLines ? ["if (_yyTokenUnchecked)", "{", "    // the action of the last token returned", "    YyCheckNewLine ();", "}"] : (string[])[],
            .. _lexer.Position ? ["YyEndToken ();"] : (string[])[],
            .. (_compressed ? (string[])["Accept", "Classes", "Base", "Next", "Check", "Default", "Meta"] : ["Classes", "Next"])
                .Where (t => t is not ("Default" or "Meta") || Has (t)).Select (t => $"var {Local (t)} = YyTables.{t};"),
            "while (true)",
            "{",
            .. CodeWriter.Indent (Token ()),
            "}",
        ];
    }

    private static string Local (string table) => table switch
    {
        "Base" => "bases",
        "Default" => "defaults",
        _ => table.ToLowerInvariant (),
    };

    private bool Has (string table) => _lexer.Arrays.ContainsKey (table.ToLowerInvariant ());

    private IEnumerable<string> Token ()
    {
        string[] restore = _lexer.Backup ? ["state = acceptState;", "at = _yyMatchStart + acceptLength;"] : [];
        return
        [
            .. _lexer.Bol ? ["_yyBol = _yyIsNextBol;", "_yyIsNextBol = false;"] : (string[])[],
            $"int state = {Start ()};",
            .. _lexer.Backup ? ["int acceptState = state;", "int acceptLength = 0;"] : (string[])[],
            "int at = _yyMatchStart;",
            "bool atEnd = false;",
            "global::System.ReadOnlySpan<char> buffer = new global::System.ReadOnlySpan<char> (_yyBuffer, 0, _yyBufferEnd);",
            "while (true)",
            "{",
            "    int to;",
            .. _compressed ? ["    int symbol;"] : (string[])[],
            "    if ((uint)at >= (uint)buffer.Length)",
            "    {",
            "        int length = at - _yyMatchStart;",
            "        bool more = YyRefreshBuffer ();",
            "        at = _yyMatchStart + length;",
            "        if (more)",
            "        {",
            "            buffer = new global::System.ReadOnlySpan<char> (_yyBuffer, 0, _yyBufferEnd);",
            "            continue;",
            "        }",
            "        atEnd = true;",
            .. CodeWriter.Indent (EndTransition (), 2),
            "        if (to != 0)",
            "        {",
            "            state = to;",
            "        }",
            .. _lexer.Backup ? ["        else", "        {", .. CodeWriter.Indent (restore, 3), "        }"] : (string[])[],
            "        break;",
            "    }",
            "    char c = buffer[at];",
            .. CodeWriter.Indent (Transition ()),
            "    if (to == 0)",
            "    {",
            .. CodeWriter.Indent (restore, 2),
            "        break;",
            "    }",
            "    state = to;",
            "    ++at;",
            .. _lexer.Backup
                ? [$"    if ({Accept ()} != 0)", "    {", "        acceptState = state;", "        acceptLength = at - _yyMatchStart;", "    }"]
                : (string[])[],
            .. _lexer.LineMode ? ["    if (c == '\\n')", "    {", .. CodeWriter.Indent (restore, 2), "        break;", "    }"] : (string[])[],
            "}",
            "",
            "_yyTextStart = _yyMatchStart;",
            "_yyMatchStart = at;",
            "_yyLength = at - _yyTextStart;",
            "_yyGroupCase = 0;",
            .. _newLines ? ["_yyTokenUnchecked = true;"] : (string[])[],
            .. _lexer.Position ? ["_yyStart.Set (_yyEnd);", "_yyTokenOpen = true;", "_yyTokenNewLine = false;"] : (string[])[],
            "global::System.IO.TextReader? input = _yyInput;",
            "int lexerState = _yyBaseState;",
            $"switch ({Accept ()})",
            "{",
            .. CodeWriter.Indent (_lexer.Cases.SelectMany (Case)),
            "    default:",
            "        throw new global::System.InvalidOperationException (\"The tables of the lexer are wrong.\");",
            "}",
            "if (atEnd && _yyLength == 0 && _yyMatchStart == _yyBufferEnd && _yyInput == input && _yyBaseState == lexerState)",
            "{",
            "    // the action at the end of the input gave nothing more to read, so it would come again for ever",
            .. NoValue ().Select (l => "    " + l),
            "    return 0;",
            "}",
            .. _newLines ? ["YyCheckNewLine ();"] : (string[])[],
            .. _lexer.Position ? ["YyEndToken ();"] : (string[])[],
        ];
    }

    private string Accept () => _compressed ? "accept[state]" : "next[state]";

    // The constants of the API number the lexer states in their own way.
    private string Start ()
    {
        string bol = _lexer.BolStates ? $" + (_yyBol ? {_rowLength} : 0)" : "";
        return (_lexer.States.Count == 1 ? Number (_lexer.States.Values.Single () * _rowLength) : "YyTables.Begin[_yyBaseState]") + bol;
    }

    private IEnumerable<string> Transition ()
    {
        return !_compressed ? ["to = next[state + classes[c]];"]
            : ["symbol = classes[c];", .. CompressedTransition ()];
    }

    private IEnumerable<string> EndTransition ()
    {
        int end = _lexer.Arrays["ecs"].Values[_lexer.Stats["eof"]];
        return !_compressed ? [$"to = next[state + {end + 1}];"]
            : [$"symbol = {end};", .. CompressedTransition ()];
    }

    private string[] CompressedTransition ()
    {
        if (!Has ("Default"))
        {
            return ["to = check[symbol + bases[state]] == state ? next[symbol + bases[state]] : 0;"];
        }
        return
        [
            "to = state;",
            "while (check[symbol + bases[to]] != to)",
            "{",
            "    to = defaults[to];",
            $"    if (to >= {_lexer.Stats["states"]})",
            "    {",
            $"        symbol = {(Has ("Meta") ? "meta[symbol]" : "0")};",
            "    }",
            "}",
            "to = next[symbol + bases[to]];",
        ];
    }

    // ---- the actions ----

    private IEnumerable<string> Case (XtxCase c)
    {
        if (c.Internal != null)
        {
            return
            [
                $"case {c.Value}: // {c.Internal}",
                .. CodeWriter.Indent (NewLine (c)),
                .. c.Internal == "eof" ? [.. CodeWriter.Indent (NoValue ()), "    return 0;"] : (string[])["    Echo ();", "    break;"],
            ];
        }
        LexModel lex = _model.Lexes[int.Parse (c.Id!.AsSpan (1), CultureInfo.InvariantCulture)];
        string call = $"this.{_model.Methods[lex.Method].Name} ()";
        string[] action = lex.Action switch
        {
            LexAction.Continue => [call + ";", "break;"],
            LexAction.ReturnToken => [call + ";", .. NoValue (), $"return {_tokens.Number (lex.Token)};"],
            LexAction.ReturnTokenWithValue => [_values.Set (_model.Methods[lex.Method].Result, call), $"return {_tokens.Number (lex.Token)};"],
            _ => [.. NoValue (), $"return {Result (lex, call)};"],
        };
        return
        [
            $"case {c.Value}: // {SymbolDisplay.FormatLiteral (lex.Pattern, true)}",
            .. CodeWriter.Indent ([.. Trail (c), .. NewLine (c), .. c.Groups.Count > 0 ? [$"_yyGroupCase = {c.Value};"] : (string[])[], .. action]),
        ];
    }

    private string[] NewLine (XtxCase c) => _lexer.Position && c.Newline ? ["_yyTokenNewLine = true;"] : [];

    // A parser clears the value before each token, so that YySetValue () can give one in an action.
    private string[] NoValue () => !_model.HasParser && _model.Lexes.Any (l => l.Action == LexAction.ReturnTokenWithValue) ? ["_yyValue = null;"] : [];

    private static string[] Trail (XtxCase c)
    {
        string? length = c.TrailSplit != null ? $"YyTrailSplit (YyTables.Head{c.Value}, YyTables.Tail{c.Value})"
            : c.Trail is XtxTrail trail ? Place (trail.Length, trail.FromEnd, trail.WholeChars) : null;
        return length == null ? [] : [$"_yyLength = {length};", "_yyMatchStart = _yyTextStart + _yyLength;"];
    }

    private static string Place (int offset, bool fromEnd, bool wholeChars)
    {
        return wholeChars ? $"YyMoveChars ({(fromEnd ? "_yyLength, -" : "0, ")}{Number (offset)})"
            : (fromEnd ? "_yyLength - " : "") + Number (offset);
    }

    private string Result (LexModel lex, string call)
    {
        return _model.Methods[lex.Method].Result.Kind == TypeKindModel.Int ? call
            : _tokens.AreValues ? "(int)" + call : $"YyTables.Token ({call})";
    }

    // For an enum whose values are not the numbers of the tokens.
    private IEnumerable<string> ResultToken ()
    {
        if (_tokens.AreValues)
        {
            return [];
        }
        string type = _model.Tokens!.Type;
        return
        [
            "",
            "private static partial class YyTables",
            "{",
            $"    public static int Token ({type} token)",
            "    {",
            "        switch (token)",
            "        {",
            .. _tokens.All.SelectMany (t => (string[])[
                $"            case {_tokens.Constant (t.Name)}:",
                $"                return {_tokens.Number (new TokenRef (TokenRefKind.Name, t.Name))};"]),
            "            default:",
            "                throw new global::System.InvalidOperationException (\"An action returned \" + token + \", which is not a token.\");",
            "        }",
            "    }",
            "}",
        ];
    }

    // ---- named groups ----

    private IEnumerable<string> GroupText ()
    {
        IEnumerable<string> cases = _lexer.Cases.Where (c => c.Groups.Count > 0).SelectMany (c => c.Groups.Select (g =>
            $"({c.Value}, {SymbolDisplay.FormatLiteral (g.Name, true)}) => YyGroupText ({Place (g.Start)}, {Place (g.End)}),"));
        const string None =
            "throw new global::System.ArgumentException (\"The current token has no group \" + name + \".\", nameof (name))";
        return
        [
            "public partial string YyText (string name)",
            "{",
            .. cases.Any ()
                ? ["    return (_yyGroupCase, name) switch", "    {", .. CodeWriter.Indent (cases, 2), $"        _ => {None},", "    };"]
                : (string[])[$"    {None};"],
            "}",
        ];
    }

    private static string Place (XtxPlace place)
    {
        string code = Place (place.Offset, place.FromEnd, place.WholeChars);
        foreach (XtxScan scan in place.Scans)
        {
            StringBuilder ranges = new StringBuilder ();
            foreach (int c in scan.Chars)
            {
                ranges.Append (CultureInfo.InvariantCulture, $"\\u{c:x4}");
            }
            code = $"YyGroupScan ({code}, \"{ranges}\")";
            code = scan.WholeChars ? $"YyMoveChars ({code}, {Number (scan.Skip)})"
                : scan.Skip != 0 ? $"{code} + {Number (scan.Skip)}" : code;
        }
        return code;
    }

    // ---- the tables ----

    private IEnumerable<string> Tables ()
    {
        List<IEnumerable<string>> tables = [];
        if (_lexer.States.Count > 1)
        {
            tables.Add (CodeWriter.Table ("Begin", _model.States.Select (s => _lexer.States[s] * _rowLength).ToList ()));
        }
        IEnumerable<int> classes = _lexer.Arrays["ecs"].Values.Take (char.MaxValue + 1);
        if (_compressed)
        {
            tables.Add (CodeWriter.Table ("Classes", classes.ToList ()));
            foreach (string name in new[] { "Accept", "Base", "Next", "Check", "Default", "Meta" }.Where (Has))
            {
                tables.Add (CodeWriter.Table (name, _lexer.Arrays[name.ToLowerInvariant ()].Values));
            }
        }
        else
        {
            XtxArray next = _lexer.Arrays["next"];
            // the accept value of the state comes before its row
            tables.Add (CodeWriter.Table ("Classes", classes.Select (c => c + 1).ToList ()));
            tables.Add (CodeWriter.Table ("Next", _lexer.Arrays["accept"].Values.SelectMany ((a, r) => next.Values
                .Skip (r * next.Columns).Take (next.Columns).Select (v => v * _rowLength).Prepend (a)).ToList ()));
        }
        foreach (XtxCase c in _lexer.Cases.Where (c => c.TrailSplit != null))
        {
            tables.Add (CodeWriter.Table ("Head" + c.Value, c.TrailSplit!.Head, "int"));
            tables.Add (CodeWriter.Table ("Tail" + c.Value, c.TrailSplit.Tail, "int"));
        }
        return tables.SelectMany ((t, i) => i == 0 ? t : t.Prepend (""));
    }

    private static string Number (int value) => value.ToString (CultureInfo.InvariantCulture);
}
