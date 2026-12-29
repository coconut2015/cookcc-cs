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
/// Writes <c>YyLex ()</c> and the tables of the lexer with the template Lexer.scriban, and computes what it needs.
/// </summary>
internal sealed class LexerWriter
{
    private readonly GrammarModel _model;
    private readonly XtxLexer _lexer;
    private readonly TokenNumbers _tokens;
    private readonly SymbolValues _values;
    private readonly bool _compressed;

    // the distance between two states: with ecs, that of their rows in the table
    private readonly int _rowLength;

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
    }

    /// <summary>Writes the members.</summary>
    /// <returns>the lines.</returns>
    public string[] Write ()
    {
        return Templates.Write ("Lexer", new
        {
            Compressed = _compressed,
            HasMeta = Has ("Meta"),
            // the number of states in the tables
            TableStates = _compressed ? _lexer.Stats["states"] : 0,
            RowLength = _rowLength,
            // the class of the end of the input
            EndClass = _lexer.Arrays["ecs"].Values[_lexer.Stats["eof"]],
            // the constants of the API number the lexer states in their own way, so several need a table
            OnlyState = _lexer.States.Count == 1 ? Number (_lexer.States.Values.Single () * _rowLength) : null,
            _lexer.BolStates,
            _lexer.Bol,
            _lexer.LineMode,
            _lexer.Position,
            _lexer.Backup,
            // whether the class has SetBol (), and whether a YyWrap () in the class can call it
            HasSetBol = _model.Options.Bol,
            _model.HasWrapBol,
            // whether a YyWrap () in the class can call Begin () for another state
            HasWrapState = _lexer.States.Count > 1 && _model.Hooks.Contains ("YyWrap()"),
            // a parser clears the value before each token, so that YySetValue () can give one in an action
            ClearsValue = !_model.HasParser && _model.Lexes.Any (l => l.Action == LexAction.ReturnTokenWithValue),
            _model.HasParser,
            Cases = _lexer.Cases.Select (Case).ToArray (),
            Groups = _lexer.Cases.SelectMany (c => c.Groups.Select (g => new
            {
                Case = c.Value,
                Name = SymbolDisplay.FormatLiteral (g.Name, true),
                Start = Place (g.Start),
                End = Place (g.End),
            })).ToArray (),
            // for an enum whose values are not the numbers of the tokens
            TokenType = _model.Tokens?.Type,
            Tokens = _tokens.AreValues ? null : _tokens.All.Select (t => new
            {
                Constant = _tokens.Constant (t.Name),
                Number = _tokens.Number (new TokenRef (TokenRefKind.Name, t.Name)),
            }).ToArray (),
            Tables = Tables ().ToArray (),
        });
    }

    private bool Has (string table) => _lexer.Arrays.ContainsKey (table.ToLowerInvariant ());

    // ---- the actions ----

    private object Case (XtxCase c)
    {
        bool newLine = _lexer.Position && c.Newline;
        // a token before a trailing context can be empty, and then the next one is at the same place
        bool checksNewLine = (_lexer.Bol || _lexer.LineMode) && (c.Newline || c.Trail != null || c.TrailSplit != null);
        if (c.Internal != null)
        {
            return new
            {
                c.Value,
                Comment = c.Internal,
                Trail = (string?)null,
                NewLine = newLine,
                ChecksNewLine = checksNewLine,
                HasGroups = false,
                Kind = c.Internal == "eof" ? "end" : "default",
            };
        }
        LexModel lex = _model.Lexes[int.Parse (c.Id!.AsSpan (1), CultureInfo.InvariantCulture)];
        string call = $"this.{_model.Methods[lex.Method].Name} ()";
        return new
        {
            c.Value,
            Comment = SymbolDisplay.FormatLiteral (lex.Pattern, true),
            Trail = Trail (c),
            NewLine = newLine,
            ChecksNewLine = checksNewLine,
            HasGroups = c.Groups.Count > 0,
            Kind = lex.Action switch
            {
                LexAction.Continue => "continue",
                LexAction.ReturnToken => "token",
                LexAction.ReturnTokenWithValue => "value",
                _ => "result",
            },
            Call = lex.Action switch
            {
                LexAction.Continue or LexAction.ReturnToken => call,
                LexAction.ReturnTokenWithValue => _values.Set (_model.Methods[lex.Method].Result, call),
                _ => Result (lex, call),
            },
            Token = lex.Action is LexAction.ReturnToken or LexAction.ReturnTokenWithValue ? _tokens.Number (lex.Token) : null,
        };
    }

    // The length of a token that the characters after it have to follow, or null.
    private static string? Trail (XtxCase c)
    {
        return c.TrailSplit != null ? $"YyTrailSplit (YyTables.Head{c.Value}, YyTables.Tail{c.Value})"
            : c.Trail is XtxTrail trail ? Place (trail.Length, trail.FromEnd, trail.WholeChars) : null;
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

    // ---- named groups ----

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

    private List<Table> Tables ()
    {
        List<Table> tables = [];
        if (_lexer.States.Count > 1)
        {
            tables.Add (new Table ("Begin", _model.States.Select (s => _lexer.States[s] * _rowLength).ToList ()));
        }
        IEnumerable<int> classes = _lexer.Arrays["ecs"].Values.Take (char.MaxValue + 1);
        if (_compressed)
        {
            tables.Add (new Table ("Classes", classes.ToList ()));
            foreach (string name in new[] { "Accept", "Base", "Next", "Check", "Default", "Meta" }.Where (Has))
            {
                tables.Add (new Table (name, _lexer.Arrays[name.ToLowerInvariant ()].Values));
            }
        }
        else
        {
            XtxArray next = _lexer.Arrays["next"];
            // the accept value of the state comes before its row
            tables.Add (new Table ("Classes", classes.Select (c => c + 1).ToList ()));
            tables.Add (new Table ("Next", _lexer.Arrays["accept"].Values.SelectMany ((a, r) => next.Values
                .Skip (r * next.Columns).Take (next.Columns).Select (v => v * _rowLength).Prepend (a)).ToList ()));
        }
        foreach (XtxCase c in _lexer.Cases.Where (c => c.TrailSplit != null))
        {
            tables.Add (new Table ("Head" + c.Value, c.TrailSplit!.Head, "int"));
            tables.Add (new Table ("Tail" + c.Value, c.TrailSplit.Tail, "int"));
        }
        return tables;
    }

    private static string Number (int value) => value.ToString (CultureInfo.InvariantCulture);
}
