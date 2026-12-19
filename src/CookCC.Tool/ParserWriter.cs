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
/// Writes <c>YyParse ()</c>, after the Java template of CookCC, the calls of the rule actions, and the tables of the parser.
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
    private readonly HashSet<string> _features = [];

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
        _features.Add (parser.Table);
        _features.Add (model.HasLexer ? "lexer" : "parseronly");
        Add (model.HasLexer && model.Options.Position, "position");
        Add (parser.Ignore, "ignore");
        Add (parser.Capture, "capture");
        Add (Has ("default"), "default");
        Add (Has ("gotodefault"), "gotodefault");
        Add (!Has ("default"), "nodefault");
        Add (!Has ("gotodefault"), "nogotodefault");

        void Add (bool condition, string feature)
        {
            if (condition)
            {
                _features.Add (feature);
            }
        }
    }

    /// <summary>Writes the members.</summary>
    /// <returns>the lines.</returns>
    public IEnumerable<string> Write ()
    {
        return
        [
            .. ApiWriter.Select (ParserTemplate.Text, _features),
            "",
            "private partial int? YyReduce (int rule)",
            "{",
            "    switch (rule)",
            "    {",
            .. CodeWriter.Indent (_parser.Rules.SelectMany (Case), 2),
            "        default:",
            "            throw new global::System.InvalidOperationException (\"The tables of the parser are wrong.\");",
            "    }",
            "}",
            "",
            .. _values.Struct (),
            "",
            "private static partial class YyTables",
            "{",
            .. CodeWriter.Indent ([.. Column (), "", .. ApiWriter.Select (Numbers (ParserTemplate.Tables), _features), "", .. Names (), .. Tables ()]),
            "}",
        ];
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

    private IEnumerable<string> Case (XtxRule production)
    {
        string text = production.Internal == null ? _values.Rule (production).Rhs : production.Terms ?? "";
        return
        [
            $"case {Number (production.Value)}: // {WhiteSpace ().Replace ($"{production.Lhs} : {text}", " ")}",
            .. CodeWriter.Indent (_values.Action (production)),
        ];
    }

    [GeneratedRegex (@"\s+")]
    private static partial Regex WhiteSpace ();

    // ---- tokens ----

    private IEnumerable<TokenModel> Tokens => _tokens.All.OrderBy (_tokens.Value);

    // CookCC's class of a token, whose number can be another one than CookCC's.
    private int Class (TokenModel token) => _parser.Arrays["ecs"].Values[CookCCNumber (token)];

    private int CookCCNumber (TokenModel token) => _parser.Symbols.First (s => s.Value == token.Name && s.Key >= 256).Key;

    private IEnumerable<string> Column ()
    {
        bool same = Tokens.All (t => _tokens.Value (t) == CookCCNumber (t));
        return
        [
            "// The column of a token in the tables.",
            "public static int Column (int token)",
            "{",
            .. same
                ? [$"    return (uint)token < {_parser.Arrays["ecs"].Values.Length} ? ParserClasses[token] : {Unhandled};"]
                : (string[])[
                    "    if ((uint)token < 256)",
                    "    {",
                    "        return ParserClasses[token];",
                    "    }",
                    "    switch (token)",
                    "    {",
                    .. Tokens.Where (t => Class (t) != Unhandled).SelectMany (t => (string[])[
                        $"        case {TokenNumber (t)}:", $"            return {Class (t)};"]),
                    "        default:",
                    $"            return {Unhandled};",
                    "    }"],
            "}",
        ];
    }

    private string TokenNumber (TokenModel token) => _tokens.Number (new TokenRef (TokenRefKind.Name, token.Name));

    private IEnumerable<string> Names ()
    {
        IEnumerable<TokenModel> readable = Tokens.Where (t => t.ReadableName != null);
        return
        [
            "// The name of a token in the grammar, or null.",
            .. NameSwitch ("TokenName", Tokens, t => t.Name),
            "",
            "// The name of a token from [TokenName], or null.",
            .. NameSwitch ("ReadableName", readable, t => t.ReadableName!),
            "",
        ];
    }

    private IEnumerable<string> NameSwitch (string method, IEnumerable<TokenModel> tokens, Func<TokenModel, string> name)
    {
        return
        [
            $"public static string? {method} (int token)",
            "{",
            "    switch (token)",
            "    {",
            .. tokens.SelectMany (t => (string[])[
                $"        case {TokenNumber (t)}:", $"            return {SymbolDisplay.FormatLiteral (name (t), true)};"]),
            "        default:",
            "            return null;",
            "    }",
            "}",
        ];
    }

    // ---- tables ----

    private string Numbers (string template)
    {
        return template
            .Replace ("$COLUMNS", _parser.Table == "ecs" ? Number (_parser.Arrays["next"].Columns) : "")
            .Replace ("$STATES", Number (_parser.Stats["states"]))
            .Replace ("$TERMINALS", Number (_parser.Stats["usedterminals"]))
            .Replace ("$BASEADD", Number (_parser.BaseAdd ?? 0))
            .Replace ("$META", Has ("meta") ? "ParserMeta[symbol]" : "0");
    }

    private IEnumerable<string> Tables ()
    {
        // the tokens that an error message can list, in ascending order
        int[] classes = _parser.Arrays["ecs"].Values;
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
        return tables.SelectMany ((t, i) => (i == 0 ? [] : (string[])[""]).Concat (CodeWriter.Table ("Parser" + t.Name, t.Values)));
    }

    private bool IsExpected (int column)
    {
        return column is not (1 or Unhandled) && !(_parser.Ignore && column == Ignored) && !(_parser.Capture && column == Captured);
    }

    private static string Number (int value) => value.ToString (CultureInfo.InvariantCulture);
}
