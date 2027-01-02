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
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CookCC.Grammar;

/// <content>This part reads the attributes on the methods.</content>
internal sealed partial class ClassReader
{
    // What can be on the class as well as on a method.
    private void ReadShared (ISymbol symbol)
    {
        foreach (AttributeData attribute in Attributes (symbol, AttributeSource.Shortcut))
        {
            string? name = Text (attribute, 0);
            string? pattern = Pattern (attribute, 1);
            if (name == null || pattern == null)
            {
                continue;
            }
            if (!IsSymbolName (name))
            {
                Report (Messages.ShortcutName, ArgumentSyntax (attribute, 0, "name"), name);
            }
            else if (_shortcuts.Any (s => s.Name == name))
            {
                Report (Messages.SecondShortcut, ArgumentSyntax (attribute, 0, "name"), name);
            }
            string id = "s" + _shortcuts.Count;
            AddPosition (id, Syntax (attribute));
            AddPosition (id + ".pattern", ArgumentSyntax (attribute, 1, "pattern"));
            _shortcuts.Add (new ShortcutModel (name, pattern));
        }

        foreach (AttributeData attribute in Attributes (symbol, AttributeSource.Ignore))
        {
            TypedConstant list = Argument (attribute, 0);
            List<AttributeArgumentSyntax> places = Syntax (attribute)?.ArgumentList?.Arguments
                .Where (a => a.NameEquals == null).ToList () ?? [];
            // the tokens are written one by one, or as one array
            List<TokenRef> tokens = Elements (list).Select ((t, i) => ReadToken (t,
                places.Count == 1 ? ElementSyntax (places[0].Expression, i) : ArgumentSyntax (attribute, i, "tokens"),
                Messages.IgnoreToken)).ToList ();
            List<TokenRef> captured = Elements (Named (attribute, "Capture")).Select ((t, i) => ReadToken (t,
                ElementSyntax (NamedSyntax (attribute, "Capture"), i), Messages.IgnoreToken)).ToList ();
            if (tokens.Count + captured.Count == 0)
            {
                // With a name that the compiler does not know, such as a property of ours with a typing error, Roslyn gives no
                // tokens at all. The compiler has a message for that name.
                if (Syntax (attribute)?.ArgumentList?.DescendantNodes ().OfType<IdentifierNameSyntax> ()
                    .Any (n => n.Parent is not (NameEqualsSyntax or NameColonSyntax)) != true)
                {
                    Report (Messages.IgnoreNothing, Syntax (attribute));
                }
                continue;
            }
            AddPosition ("i" + _ignores.Count, Syntax (attribute));
            _ignores.Add (new IgnoreModel (new EquatableArray<TokenRef> (tokens), new EquatableArray<TokenRef> (captured)));
        }
    }

    private void ReadActions (IMethodSymbol method)
    {
        List<AttributeData> lexes = Attributes (method, AttributeSource.Lex).ToList ();
        List<AttributeData> rules = Attributes (method, AttributeSource.Rule).ToList ();
        if (lexes.Count + rules.Count == 0)
        {
            return;
        }
        if (method.MethodKind != MethodKind.Ordinary)
        {
            Report (Messages.NotAMethod, Syntax (lexes.Concat (rules).First ()));
            return;
        }
        if (method.IsGenericMethod)
        {
            Report (Messages.GenericMethod, NameOf (method), method.Name);
            return;
        }
        if (method.IsStatic)
        {
            Report (Messages.StaticMethod, NameOf (method), method.Name);
        }

        MethodDeclarationSyntax syntax = (MethodDeclarationSyntax)method.DeclaringSyntaxReferences[0].GetSyntax (_cancel);
        TypeModel result = ReadType (method.ReturnType, syntax.ReturnType);
        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            Report (Messages.ByReference, syntax.ReturnType, method.Name);
        }
        List<ParameterModel> parameters = [];
        foreach (IParameterSymbol parameter in method.Parameters)
        {
            ParameterSyntax place = syntax.ParameterList.Parameters[parameter.Ordinal];
            if (parameter.RefKind != RefKind.None)
            {
                Report (Messages.ByReference, place, method.Name);
            }
            AddPosition ($"m{_methods.Count}.{parameters.Count}", place);
            parameters.Add (new ParameterModel (Identifier (parameter.Name), ReadType (parameter.Type, place.Type)));
        }
        _methods.Add (new MethodModel (Identifier (method.Name), result, new EquatableArray<ParameterModel> (parameters)));

        if (lexes.Count > 0 && parameters.Count > 0)
        {
            Report (Messages.LexParameters, syntax.ParameterList, method.Name);
        }
        foreach (AttributeData attribute in lexes)
        {
            ReadLex (attribute, method, result);
        }
        foreach (AttributeData attribute in rules)
        {
            ReadRule (attribute, method);
        }
    }

    private TypeModel ReadType (ITypeSymbol type, TypeSyntax? place)
    {
        TypeKindModel kind = TypeKindModel.Other;
        if (type.SpecialType == SpecialType.System_Void)
        {
            kind = TypeKindModel.Void;
        }
        else if (type.SpecialType == SpecialType.System_Int32)
        {
            kind = TypeKindModel.Int;
        }
        else if (SymbolEqualityComparer.Default.Equals (type, _tokenType))
        {
            kind = TypeKindModel.TokenEnum;
        }
        else if (FindUnknown (type) is ITypeSymbol unknown)
        {
            Report (Messages.UnknownType, place, unknown.Name);
        }
        else if (type.IsRefLikeType || type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
        {
            Report (Messages.NotStorable, place, type.ToDisplayString ());
        }
        bool canBeNull = type.IsValueType ? type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            : type.NullableAnnotation != NullableAnnotation.NotAnnotated && type is not ITypeParameterSymbol { IsReferenceType: false };
        return new TypeModel (kind, type.ToDisplayString (_typeFormat), type.IsValueType, canBeNull);
    }

    private static ITypeSymbol? FindUnknown (ITypeSymbol type)
    {
        return type switch
        {
            IErrorTypeSymbol => type,
            IArrayTypeSymbol array => FindUnknown (array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Select (FindUnknown).FirstOrDefault (t => t != null),
            _ => null,
        };
    }

    private void ReadLex (AttributeData attribute, IMethodSymbol method, TypeModel result)
    {
        string? pattern = Pattern (attribute, 0);
        if (pattern == null)
        {
            return;
        }

        // no Token and a wrong one differ: the second is reported, and says nothing about the result
        ExpressionSyntax? tokenSyntax = NamedSyntax (attribute, "Token");
        TypedConstant tokenValue = Named (attribute, "Token");
        bool hasToken = tokenSyntax != null && (tokenValue.Kind == TypedConstantKind.Error || !tokenValue.IsNull);
        TokenRef token = hasToken ? ReadToken (tokenValue, tokenSyntax) : default;

        LexAction action;
        if (hasToken)
        {
            action = result.Kind == TypeKindModel.Void ? LexAction.ReturnToken : LexAction.ReturnTokenWithValue;
        }
        else if (result.Kind == TypeKindModel.Void)
        {
            action = LexAction.Continue;
        }
        else
        {
            action = LexAction.ReturnResult;
            if (result.Kind == TypeKindModel.Other && FindUnknown (method.ReturnType) == null)
            {
                Report (Messages.LexResult, Syntax (attribute), method.Name, method.ReturnType.ToDisplayString ());
            }
        }

        string id = "l" + _lexes.Count;
        AddPosition (id, Syntax (attribute));
        AddPosition (id + ".pattern", ArgumentSyntax (attribute, 0, "pattern"));
        _lexes.Add (new LexModel (_methods.Count - 1, pattern, new EquatableArray<string> (ReadStates (attribute)),
            Flag (attribute, "NoCase"), token, action));
    }

    private List<string> ReadStates (AttributeData attribute)
    {
        List<string> states = [];
        string list = Named (attribute, "State").Value as string ?? "";
        foreach (string name in list.Split ([' ', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!IsSymbolName (name))
            {
                Report (Messages.StateName, NamedSyntax (attribute, "State"), name);
            }
            else if (!states.Contains (name))
            {
                states.Add (name);
                if (!_statePlaces.ContainsKey (name))
                {
                    _statePlaces.Add (name, NamedSyntax (attribute, "State")!);
                }
            }
        }
        if (states.Count == 0)
        {
            states.Add ("INITIAL");
        }
        return states;
    }

    private void ReadRule (AttributeData attribute, IMethodSymbol method)
    {
        string? lhs = Text (attribute, 0);
        string? rhs = Text (attribute, 1);
        if (lhs == null || rhs == null)
        {
            return;
        }
        if (!IsSymbolName (lhs) || lhs == "error")
        {
            Report (Messages.SymbolName, ArgumentSyntax (attribute, 0, "lhs"), lhs);
        }

        TypedConstant precedence = Named (attribute, "Precedence");
        TokenRef token = precedence.IsNull
            ? default : ReadToken (precedence, NamedSyntax (attribute, "Precedence"), Messages.Precedence);

        if (token.Kind == TokenRefKind.Character)
        {
            Report (Messages.Precedence, NamedSyntax (attribute, "Precedence"));
            token = default;
        }
        for (int i = XmlText.FindInvalid (rhs); i >= 0; i = XmlText.FindInvalid (rhs, i + 1))
        {
            if (rhs[i] >= ' ' || !XmlText.IsQuoted (rhs, i))
            {
                Report (Messages.RuleCharacter, ArgumentSyntax (attribute, 1, "rhs"), ((int)rhs[i]).ToString ("X4"));
                break;
            }
        }

        bool endsParse = Named (attribute, "Value").Value is false;
        if (endsParse && method.ReturnType.SpecialType != SpecialType.System_Int32 && FindUnknown (method.ReturnType) == null)
        {
            Report (Messages.RuleResult, NamedSyntax (attribute, "Value"), method.Name, method.ReturnType.ToDisplayString ());
        }

        string id = "r" + _rules.Count;
        AddPosition (id, Syntax (attribute));
        AddPosition (id + ".lhs", ArgumentSyntax (attribute, 0, "lhs"));
        AddPosition (id + ".rhs", ArgumentSyntax (attribute, 1, "rhs"));
        _rules.Add (new RuleModel (_methods.Count - 1, lhs, rhs,
            new EquatableArray<int> (ReadArgs (attribute, method, CountSymbols (rhs, out bool isChoice), isChoice)), token, endsParse));
    }

    private IEnumerable<int> ReadArgs (AttributeData attribute, IMethodSymbol method, int symbols, bool isChoice)
    {
        int count = method.Parameters.Length;
        TypedConstant constant = Named (attribute, "Args");
        ExpressionSyntax? syntax = NamedSyntax (attribute, "Args");
        if (constant.Kind != TypedConstantKind.Array || constant.IsNull)
        {
            if (syntax != null && constant.Kind != TypedConstantKind.Array)
            {
                // The compiler reports this Args, but after the build step, which needs symbols that the rule has.
                return Enumerable.Range (1, symbols >= 0 ? Math.Min (count, symbols) : count);
            }
            if (isChoice && count > 1)
            {
                Report (Messages.ChoiceSymbol, Syntax (attribute));
            }
            else if (symbols >= 0 && count > symbols)
            {
                Report (Messages.TooManyParameters, Syntax (attribute), method.Name, Number (count), Number (symbols));
            }
            return Enumerable.Range (1, count);
        }
        List<int> args = Elements (constant).Select (c => c.Value as int? ?? 0).ToList ();
        if (args.Count != count)
        {
            Report (Messages.ArgsCount, syntax, method.Name, Number (count), Number (args.Count));
        }
        for (int i = 0; i < args.Count; ++i)
        {
            if (isChoice && args[i] > 1)
            {
                Report (Messages.ChoiceSymbol, ElementSyntax (syntax, i));
            }
            else if (args[i] < 1 || (symbols >= 0 && args[i] > symbols))
            {
                Report (Messages.ArgsRange, ElementSyntax (syntax, i), Number (args[i]), Number (Math.Max (symbols, 0)));
            }
        }
        return args;
    }

    /// <summary>
    /// Counts the symbols on the right side of a rule. A group with an operator and a choice are one symbol, also a choice
    /// without parentheses, which is the whole right side; CookCC ignores other parentheses, so each symbol inside counts.
    /// </summary>
    /// <param name="rhs">the right side.</param>
    /// <param name="isChoice">whether it is a choice without parentheses. Only if the rule is well formed.</param>
    /// <returns>the number, or -1 if the rule is not well formed, which CookCC reports.</returns>
    public static int CountSymbols (string rhs, out bool isChoice)
    {
        isChoice = false;
        int count = 0;
        bool choice = false;
        // what comes before each open parenthesis: the number of symbols, and whether it is in a choice
        Stack<(int Count, bool Choice)> outer = new Stack<(int Count, bool Choice)> ();
        for (int i = 0; i < rhs.Length; ++i)
        {
            switch (rhs[i])
            {
                case ' ' or '\t' or '\n' or '\r' or '?' or '*' or '+':
                    break;
                case '\'':
                    // what comes first is never the end: it is the character, or a backslash and then the character
                    int first = i + (i + 1 < rhs.Length && rhs[i + 1] == '\\' ? 3 : 2);
                    i = first < rhs.Length ? rhs.IndexOf ('\'', first) : -1;
                    if (i < 0)
                    {
                        return -1;
                    }
                    ++count;
                    break;
                case '(':
                    outer.Push ((count, choice));
                    count = 0;
                    choice = false;
                    break;
                case ')':
                    if (outer.Count == 0 || count == 0)
                    {
                        return -1;
                    }
                    (int before, bool outerChoice) = outer.Pop ();
                    count = before + (choice || IsBeforeOperator (rhs, i + 1) ? 1 : count);
                    choice = outerChoice;
                    break;
                case '|':
                    if (count == 0)
                    {
                        return -1;
                    }
                    choice = true;
                    count = 0;
                    break;
                case char c when IsNameStart (c):
                    while (i + 1 < rhs.Length && IsNamePart (rhs[i + 1]))
                    {
                        ++i;
                    }
                    ++count;
                    break;
                default:
                    return -1;
            }
        }
        if (outer.Count > 0 || (choice && count == 0))
        {
            return -1;
        }
        isChoice = choice;
        return choice ? 1 : count;
    }

    private static bool IsBeforeOperator (string rhs, int index)
    {
        while (index < rhs.Length && rhs[index] is ' ' or '\t' or '\n' or '\r')
        {
            ++index;
        }
        return index < rhs.Length && rhs[index] is '?' or '*' or '+';
    }

    private static bool IsSymbolName (string name) => name != "" && IsNameStart (name[0]) && name.All (IsNamePart);

    private static bool IsNameStart (char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_';

    private static bool IsNamePart (char c) => IsNameStart (c) || c is >= '0' and <= '9';

    private static string Number (int number) => number.ToString (CultureInfo.InvariantCulture);

    // ---- attributes ----

    // The compiler reports a wrong argument itself; null then means not to say more about it.
    private static string? Text (AttributeData attribute, int index)
    {
        TypedConstant constant = Argument (attribute, index);
        return constant.Kind == TypedConstantKind.Error ? null : constant.Value as string ?? "";
    }

    private string? Pattern (AttributeData attribute, int index)
    {
        string? pattern = Text (attribute, index);
        if (pattern == "")
        {
            Report (Messages.EmptyPattern, ArgumentSyntax (attribute, index, "pattern"));
        }
        return pattern;
    }

    // A missing argument has the kind Error, like one that the compiler does not accept.
    private static TypedConstant Argument (AttributeData attribute, int index)
    {
        return index < attribute.ConstructorArguments.Length ? attribute.ConstructorArguments[index] : default;
    }

    private static TypedConstant Named (AttributeData attribute, string name)
    {
        return attribute.NamedArguments.FirstOrDefault (a => a.Key == name).Value;
    }

    private static bool Flag (AttributeData attribute, string name) => Named (attribute, name).Value is true;

    private static IEnumerable<TypedConstant> Elements (TypedConstant array)
    {
        return array.Kind == TypedConstantKind.Array && !array.IsNull ? array.Values : ImmutableArray<TypedConstant>.Empty;
    }

    private static AttributeSyntax? Syntax (AttributeData attribute)
    {
        return attribute.ApplicationSyntaxReference?.GetSyntax () as AttributeSyntax;
    }

    private static ExpressionSyntax? NamedSyntax (AttributeData attribute, string name)
    {
        return Syntax (attribute)?.ArgumentList?.Arguments
            .FirstOrDefault (a => a.NameEquals?.Name.Identifier.ValueText == name)?.Expression;
    }

    // The place of a constructor argument, or the attribute if it is not there.
    private static SyntaxNode? ArgumentSyntax (AttributeData attribute, int index, string name)
    {
        AttributeSyntax? syntax = Syntax (attribute);
        List<AttributeArgumentSyntax> arguments = syntax?.ArgumentList?.Arguments
            .Where (a => a.NameEquals == null).ToList () ?? [];
        AttributeArgumentSyntax? argument = arguments.FirstOrDefault (a => a.NameColon?.Name.Identifier.ValueText == name)
            ?? (index < arguments.Count && arguments[index].NameColon == null ? arguments[index] : null);
        return (SyntaxNode?)argument?.Expression ?? syntax;
    }

    private static SyntaxNode? ElementSyntax (ExpressionSyntax? array, int index)
    {
        IReadOnlyList<SyntaxNode>? elements = array switch
        {
            ArrayCreationExpressionSyntax creation => creation.Initializer?.Expressions,
            ImplicitArrayCreationExpressionSyntax creation => creation.Initializer.Expressions,
            CollectionExpressionSyntax collection => collection.Elements,
            _ => null,
        };
        return elements != null && index < elements.Count ? elements[index] : array;
    }

    // ---- messages ----

    // The name of a symbol; nothing for one from another project.
    private SyntaxNodeOrToken? NameOf (ISymbol symbol)
    {
        Location location = symbol.Locations[0];
        return location.IsInSource ? location.SourceTree!.GetRoot (_cancel).FindToken (location.SourceSpan.Start) : null;
    }

    // Without a place, such as that of a constant in an enum of another project, it is the attribute of the class.
    private SourceRange RangeOf (SyntaxNodeOrToken? place)
    {
        return SourceRange.Of (place is SyntaxNodeOrToken syntax && syntax.RawKind != 0 ? syntax : Syntax (_option)!);
    }

    private void AddPosition (string part, SyntaxNodeOrToken? place)
    {
        _positions.Add (new PositionOf (part, RangeOf (place)));
    }

    private void Report (string id, SyntaxNodeOrToken? place, params string[] arguments)
    {
        _messages.Add (new GrammarMessage (id, RangeOf (place), new EquatableArray<string> (arguments)));
    }
}
