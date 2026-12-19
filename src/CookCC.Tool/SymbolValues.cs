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
using Microsoft.CodeAnalysis;

namespace CookCC.Tool;

/// <summary>
/// The types of the values of the symbols: checks the parameters of the rule actions, and writes the code that keeps the
/// values. A value type has a field of its own, so that it is not boxed.
/// </summary>
internal sealed class SymbolValues
{
    // the numbers of the fields: 0 is for no value and 1 for an object
    private const int FirstField = 2;

    private readonly GrammarModel _model;
    private readonly XtxParser? _parser;
    private readonly TypeConversions _types;

    // the value types; a lexer action can return int as a value, but a rule action cannot
    private readonly List<string> _fields;

    private readonly Dictionary<int, List<LexModel>> _tokens = [];
    private readonly ILookup<int, XtxRule>? _rules;

    /// <summary>Finds the values of a grammar.</summary>
    /// <param name="model">the grammar.</param>
    /// <param name="tables">its tables.</param>
    /// <param name="types">the types.</param>
    public SymbolValues (GrammarModel model, XtxFile tables, TypeConversions types)
    {
        _model = model;
        _parser = tables.Parser;
        _types = types;
        _rules = _parser?.Rules.ToLookup (r => r.Symbol);

        IEnumerable<TypeModel> results = model.Lexes.Where (l => l.Action == LexAction.ReturnTokenWithValue)
            .Select (l => model.Methods[l.Method].Result)
            .Concat (model.Rules.Select (r => model.Methods[r.Method].Result).Where (HasValue));
        _fields = results.Where (r => r.IsValueType).Select (r => r.Name).Distinct ().ToList ();

        foreach (LexModel lex in model.Lexes.Where (l => l.Token.Kind is TokenRefKind.Name or TokenRefKind.Character))
        {
            int token = lex.Token.Kind == TokenRefKind.Name ? tables.Tokens[lex.Token.Text] : lex.Token.Text[0];
            if (!_tokens.TryGetValue (token, out List<LexModel>? lexes))
            {
                _tokens.Add (token, lexes = []);
            }
            lexes.Add (lex);
        }
    }

    // ---- the checks ----

    /// <summary>Checks that each parameter of a rule action takes the values of its symbol.</summary>
    /// <param name="positions">where the parts of the grammar are.</param>
    /// <returns>the errors and warnings.</returns>
    public IReadOnlyList<ToolMessage> Check (IEnumerable<PositionOf> positions)
    {
        if (_parser == null)
        {
            return [];
        }
        Dictionary<string, SourceRange> places = positions.GroupBy (p => p.Part).ToDictionary (p => p.Key, p => p.First ().Range);
        List<GrammarMessage> messages = [];
        foreach (XtxRule production in _parser.Rules.Where (r => r.Internal == null))
        {
            RuleModel rule = Rule (production);
            for (int i = 0; i < rule.Args.Count; ++i)
            {
                CheckArgument (production, rule, i, places, messages);
            }
        }
        foreach (IGrouping<string, int> endless in FindEndless ().GroupBy (r => _model.Rules[r].Lhs))
        {
            messages.Add (Message (Messages.EndlessSymbol, places[$"r{endless.First ()}.lhs"], endless.Key));
        }
        // a rule with several alternatives can have the same error in each
        return messages.Distinct ().Select (m => new ToolMessage (
            Messages.Get (m.Id).DefaultSeverity == DiagnosticSeverity.Error, m.Id, m.Range,
            m.ToDiagnostic ().GetMessage (CultureInfo.InvariantCulture))).ToList ();
    }

    private void CheckArgument (
        XtxRule production, RuleModel rule, int index, Dictionary<string, SourceRange> places, List<GrammarMessage> messages)
    {
        MethodModel method = _model.Methods[rule.Method];
        ParameterModel parameter = method.Parameters[index];
        SourceRange place = places["r" + production.Id![1..]];
        int arg = rule.Args[index];
        if (arg > production.Symbols.Length)
        {
            messages.Add (Message (Messages.ArgumentMissing, place, parameter.Name, method.Name, Number (arg),
                Number (production.Symbols.Length)));
            return;
        }
        int symbol = production.Symbols[arg - 1];
        List<Source> sources = Sources (symbol);
        if (sources.Count == 0)
        {
            messages.Add (Message (
                Messages.ArgumentInt, places[$"m{rule.Method}.{index}"], parameter.Name, method.Name, Name (symbol)));
        }
        else if (sources.FirstOrDefault (s => !Takes (parameter.Type, s)) is Source wrong)
        {
            string can = sources.Count > 1 ? "can " : "";
            string has = wrong.Type == null ? (can == "" ? "has" : can + "have") + " no value" : (can == "" ? "is" : can + "be") + $" '{wrong.Type}'";
            string from = wrong.Method == null ? "" : $" from '{wrong.Method}'";
            // a string that can be missing only needs a string?
            string hint = wrong.Type == null && sources.TrueForAll (s => s.Type == null || Fits (parameter.Type, s))
                ? sources.Count > 1 ? $". Use '{parameter.Type.Name}?'" : ""
                : sources.Count > 1 ? ". A parameter of type object? takes any value" : "";
            messages.Add (Message (Messages.ArgumentType, place, parameter.Name, method.Name, parameter.Type.Name, Number (arg),
                Name (symbol), has + from + hint));
        }
        else if (!parameter.Type.CanBeNull && sources.FirstOrDefault (s => s.IsChecked && s.Type!.EndsWith ('?')) is Source missing)
        {
            // as the compiler does for a call
            messages.Add (Message (Messages.ArgumentNull, place, parameter.Name, method.Name, parameter.Type.Name, Number (arg),
                Name (symbol), missing.Type!, missing.Method!));
        }
    }

    private bool Takes (TypeModel parameter, Source source)
    {
        return !source.IsChecked || (source.Type == null ? parameter.CanBeNull : Fits (parameter, source));
    }

    private bool Fits (TypeModel parameter, Source source) => _types.Fits (source.Type!, parameter.Name);

    // The rules of the symbols that never come to an end.
    private IEnumerable<int> FindEndless ()
    {
        HashSet<int> good = [];
        bool more = true;
        while (more)
        {
            more = false;
            foreach (XtxRule rule in _parser!.Rules)
            {
                more |= rule.Symbols.All (s => good.Contains (s) || !_rules!.Contains (s)) && good.Add (rule.Symbol);
            }
        }
        return _parser!.Rules.Where (r => r.Internal == null && !good.Contains (r.Symbol)).Select (RuleIndex);
    }

    private static GrammarMessage Message (string id, SourceRange place, params string[] arguments)
    {
        return new GrammarMessage (id, place, new EquatableArray<string> (arguments.Select (a => a.Replace ("global::", ""))));
    }

    // ---- the values ----

    // What can be the value of a symbol.
    // Type: null for no value. Method: the action that it is from. IsChecked: false if only the running parser can check it.
    private sealed record Source (string? Type, string? Method = null, bool IsChecked = true);

    // Gets the different values of a symbol; none if all its rules end the parse.
    private List<Source> Sources (int symbol)
    {
        List<Source> sources = [];
        Collect (symbol, [], sources);
        return sources.DistinctBy (s => s.Type).ToList ();
    }

    private void Collect (int symbol, HashSet<int> seen, List<Source> sources)
    {
        if (!seen.Add (symbol))
        {
            return;
        }
        if (!_rules!.Contains (symbol))
        {
            // the error token is 1
            if (!_model.HasLexer && symbol != 1)
            {
                // YyValue () returns an object
                sources.Add (new Source ("object", null, false));
            }
            else if (!_tokens.TryGetValue (symbol, out List<LexModel>? lexes))
            {
                sources.Add (new Source (null));
            }
            else
            {
                sources.AddRange (lexes.Select (l => _model.Methods[l.Method]).Select (m => new Source (
                    m.Result.Kind == TypeKindModel.Void ? null : m.Result.Name, m.Name)));
            }
            return;
        }
        foreach (XtxRule rule in _rules[symbol])
        {
            if (rule.Internal == null)
            {
                MethodModel method = _model.Methods[Rule (rule).Method];
                if (method.Result.Kind != TypeKindModel.Int)
                {
                    sources.Add (new Source (HasValue (method.Result) ? method.Result.Name : null, method.Name));
                }
            }
            else if (PassesValue (rule))
            {
                if (rule.Symbols.Length == 0)
                {
                    sources.Add (new Source (null));
                }
                else
                {
                    Collect (rule.Symbols[0], seen, sources);
                }
            }
            else
            {
                sources.Add (new Source ("YyNode"));
            }
        }
    }

    // whether a rule of CookCC gives the value of its only symbol, or none, and not a node
    private static bool PassesValue (XtxRule rule)
    {
        return (rule.Internal == "?" && rule.Symbols.Length <= 1) || (rule.Internal == "|" && rule.Symbols.Length == 1);
    }

    private static bool HasValue (TypeModel type) => type.Kind is not (TypeKindModel.Void or TypeKindModel.Int);

    private string Name (int symbol)
    {
        return _parser!.Symbols.TryGetValue (symbol, out string? name) ? name.StartsWith ('@') ? "a part with an operator" : name
            : symbol == 1 ? "error" : ParserWriter.CharacterName (symbol);
    }

    /// <summary>Gets the rule of the model that a production is from.</summary>
    /// <param name="production">the production; not one that CookCC added.</param>
    /// <returns>the rule.</returns>
    public RuleModel Rule (XtxRule production) => _model.Rules[RuleIndex (production)];

    private static int RuleIndex (XtxRule production) => int.Parse (production.Id!.AsSpan (1), CultureInfo.InvariantCulture);

    // ---- the code ----

    /// <summary>Writes what makes the result of an action the value of the current symbol.</summary>
    /// <param name="type">the type of the result.</param>
    /// <param name="code">the call.</param>
    /// <returns>the statement.</returns>
    public string Set (TypeModel type, string code)
    {
        return _parser == null ? $"_yyValue = {code};"
            : type.IsValueType ? $"_yyValue.Set{_fields.IndexOf (type.Name) + FirstField} ({code});" : $"_yyValue.SetObject ({code});";
    }

    /// <summary>Writes the action of a production.</summary>
    /// <param name="production">the production.</param>
    /// <returns>the statements.</returns>
    public IEnumerable<string> Action (XtxRule production)
    {
        int count = production.Symbols.Length;
        if (production.Internal != null)
        {
            string code = PassesValue (production) ? "_yyValue = _yyStack[_yyRuleBase + 1].Value;"
                : count > 0 && production.Symbols[0] == production.Symbol ? $"_yyValue.SetObject (YyAddToNode (YyGetValue (1), 2, {count}));"
                : $"_yyValue.SetObject (YyMakeNode ({count}));";
            return PassesValue (production) && count == 0 ? ["return null;"] : [code, "return null;"];
        }
        RuleModel rule = Rule (production);
        MethodModel method = _model.Methods[rule.Method];
        IEnumerable<string> arguments = rule.Args.Select ((a, i) => Argument (method.Parameters[i].Type, a, Sources (production.Symbols[a - 1])));
        string call = $"this.{method.Name} ({string.Join (", ", arguments)})";
        return method.Result.Kind switch
        {
            TypeKindModel.Int => [$"return {call};"],
            TypeKindModel.Void => [call + ";", "return null;"],
            _ => [Set (method.Result, call), "return null;"],
        };
    }

    private string Argument (TypeModel parameter, int arg, List<Source> sources)
    {
        string value = $"_yyStack[_yyRuleBase + {Number (arg)}].Value.";
        if (_types.IsAny (parameter.Name))
        {
            return value + "Get ()!";
        }
        // one that is surely there can say so if it is not: an action that returned the number of a token gave it no value
        bool known = sources.TrueForAll (s => s.Type != null && s.IsChecked);
        return known && sources is [{ Type: string type }] && type == parameter.Name && parameter.IsValueType
            ? $"{value}Get{_fields.IndexOf (type) + FirstField} ()"
            : $"({parameter.Name}){value}{(known && !parameter.IsValueType ? "GetObject" : "Get")} ()!";
    }

    /// <summary>Writes the members of the type of a value.</summary>
    /// <returns>the lines.</returns>
    public IEnumerable<string> Struct ()
    {
        IEnumerable<(string Type, int Number)> fields = _fields.Select ((f, i) => (f, i + FirstField));
        return
        [
            "private partial struct YySymbolValue",
            "{",
            "    // 0 for no value, 1 for an object, or the number of the field",
            "    private int _field;",
            "    private object? _object;",
            .. fields.Select (f => $"    private {f.Type} _value{f.Number};"),
            "",
            "    public object? Get ()",
            "    {",
            .. fields.Any ()
                ? ["        switch (_field)", "        {",
                    .. fields.SelectMany (f => (string[])[$"            case {f.Number}:", $"                return _value{f.Number};"]),
                    "            default:", "                return _object;", "        }"]
                : (string[])["        return _object;"],
            "    }",
            .. Accessors ("object?", "Object", "_object", 1),
            .. fields.SelectMany (f => Accessors (f.Type, Number (f.Number), $"_value{f.Number}", f.Number)),
            "",
            "    private static global::System.InvalidOperationException NoValue ()",
            "    {",
            "        return new global::System.InvalidOperationException (",
            "            \"A token has no value: the action that returned it as a result did not call YySetValue ().\");",
            "    }",
            "}",
        ];
    }

    private static string[] Accessors (string type, string name, string field, int number)
    {
        return
        [
            "",
            $"    public {type} Get{name} ()",
            "    {",
            // YySetValue () gives an object
            $"        return _field == {number} ? {field} : {(number == 1 ? "" : $"_field == 1 ? ({type})_object! : ")}throw NoValue ();",
            "    }",
            "",
            $"    public void Set{name} ({type} value)",
            "    {",
            $"        _field = {number};",
            $"        {field} = value;",
            "    }",
        ];
    }

    private static string Number (int value) => value.ToString (CultureInfo.InvariantCulture);
}
