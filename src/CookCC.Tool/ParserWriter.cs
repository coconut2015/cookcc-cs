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
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tool;

/// <summary>
/// Writes <c>YyParse ()</c>, the calls of the rule actions and the tables of the parser with the template Parser.scriban, and
/// computes what it needs.
/// </summary>
internal sealed partial class ParserWriter
{
    // the classes of the error token, of tokens that no rule has, and of those in [Ignore]
    private const int Unhandled = 2;
    private const int Ignored = 3;
    private const int Captured = 4;

    private readonly GrammarModel _model;
    private readonly XtxParser _parser;
    private readonly TokenNumbers _tokens;
    private readonly SymbolValues _values;

    /// <summary>Prepares to write a parser.</summary>
    /// <param name="model">the grammar.</param>
    /// <param name="parser">its tables.</param>
    /// <param name="tokens">the numbers of the tokens.</param>
    /// <param name="values">the values of the symbols.</param>
    public ParserWriter (GrammarModel model, XtxParser parser, TokenNumbers tokens, SymbolValues values)
    {
        _model = model;
        _parser = parser;
        _tokens = tokens;
        _values = values;
    }

    /// <summary>Writes the members.</summary>
    /// <returns>the lines.</returns>
    public string[] Write ()
    {
        bool same = Tokens.All (t => _tokens.Value (t) == CookCCNumber (t));
        return Templates.Write ("Parser", new
        {
            _model.HasLexer,
            Compressed = _parser.Table == "compressed",
            Position = _model.HasLexer && _model.Options.Position,
            _parser.Ignore,
            _parser.Capture,
            HasDefault = Has ("default"),
            HasGotoDefault = Has ("gotodefault"),
            HasMeta = Has ("meta"),
            Columns = _parser.Table == "ecs" ? _parser.Arrays["next"].Columns : 0,
            TableStates = _parser.Stats["states"],
            UsedTerminals = _parser.Stats["usedterminals"],
            BaseAdd = _parser.BaseAdd ?? 0,
            Rules = _parser.Rules.Select (Rule).ToArray (),
            _values.Fields,
            // for an enum whose values are not the numbers of the tokens
            ColumnsOfTokens = same ? null
                : Tokens.Where (t => Class (t) != Unhandled).Select (t => new { Number = TokenNumber (t), Column = Class (t) }).ToArray (),
            TokenCount = _parser.Arrays["ecs"].Values.Length,
            Unhandled,
            TokenNames = Tokens.Select (t => Name (t, t.Name)).ToArray (),
            ReadableNames = Tokens.Where (t => t.ReadableName != null).Select (t => Name (t, t.ReadableName!)).ToArray (),
            Tables = Tables ().ToArray (),
        });

        object Name (TokenModel token, string name) => new { Number = TokenNumber (token), Name = SymbolDisplay.FormatLiteral (name, true) };
    }

    /// <summary>Gets the name of a character token.</summary>
    /// <param name="c">the number of the character.</param>
    /// <returns>the name, as CookCC's Java parsers have it.</returns>
    public static string CharacterName (int c) => c switch
    {
        '\n' => "'\\n'",
        '\r' => "'\\r'",
        '\t' => "'\\t'",
        '\\' => "'\\\\'",
        < ' ' or >= 127 => $"'\\x{c:x}'",
        _ => $"'{(char)c}'",
    };

    private bool Has (string array) => _parser.Arrays.ContainsKey (array);

    private object Rule (XtxRule production)
    {
        string text = production.Internal == null ? _values.Rule (production).Rhs : production.Terms ?? "";
        (string? statement, string result) = _values.Action (production);
        return new
        {
            production.Value,
            Comment = WhiteSpace ().Replace ($"{production.Lhs} : {text}", " "),
            Statement = statement,
            Result = result,
        };
    }

    [GeneratedRegex (@"\s+")]
    private static partial Regex WhiteSpace ();

    // ---- tokens ----

    private IEnumerable<TokenModel> Tokens => _tokens.All.OrderBy (_tokens.Value);

    // CookCC's class of a token, whose number can be another one than CookCC's.
    private int Class (TokenModel token) => _parser.Arrays["ecs"].Values[CookCCNumber (token)];

    private int CookCCNumber (TokenModel token) => _parser.Symbols.First (s => s.Value == token.Name && s.Key >= 256).Key;

    private string TokenNumber (TokenModel token) => _tokens.Number (new TokenRef (TokenRefKind.Name, token.Name));

    // ---- tables ----

    private IEnumerable<Table> Tables ()
    {
        // CookCC uses the numbers 1 to 4 for the classes themselves; from the lexer, no rule has them
        IReadOnlyList<int> classes = _parser.Arrays["ecs"].Values.Select ((c, token) => token is >= 1 and <= 4 ? Unhandled : c).ToList ();
        // the tokens that an error message can list, in ascending order
        IEnumerable<int> known = Enumerable.Range (0, 256).Where (c => IsExpected (classes[c]))
            .Concat (Tokens.Where (t => IsExpected (Class (t))).Select (_tokens.Value));
        IEnumerable<(string Name, IReadOnlyList<int> Values)> tables =
        [
            ("Tokens", known.ToList ()),
            ("Classes", classes),
            ("Lengths", _parser.Arrays["rules"].Values),
            ("Left", _parser.Arrays["lhs"].Values),
            .. new[] { "Base", "Next", "Check", "Default", "Meta", "GotoDefault" }.Where (t => Has (t.ToLowerInvariant ()))
                .Select (t => (t, (IReadOnlyList<int>)_parser.Arrays[t.ToLowerInvariant ()].Values)),
        ];
        return tables.Select (t => new Table ("Parser" + t.Name, t.Values));
    }

    private bool IsExpected (int column)
    {
        return column is not (1 or Unhandled) && !(_parser.Ignore && column == Ignored) && !(_parser.Capture && column == Captured);
    }
}
