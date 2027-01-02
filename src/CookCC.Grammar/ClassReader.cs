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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CookCC.Grammar;

/// <summary>
/// Reads the attributes of one grammar class. The source generator and the tool both use it, so they cannot disagree
/// about what a grammar says. This part reads the class, its options and its tokens.
/// </summary>
internal sealed partial class ClassReader
{
    private static readonly SymbolDisplayFormat _typeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions (SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private readonly INamedTypeSymbol _class;
    private readonly AttributeData _option;
    private readonly SyntaxTree? _tree;
    private readonly CancellationToken _cancel;

    private readonly List<GrammarMessage> _messages = [];
    private readonly List<PositionOf> _positions = [];
    private readonly List<ShortcutModel> _shortcuts = [];
    private readonly List<MethodModel> _methods = [];
    private readonly List<LexModel> _lexes = [];
    private readonly List<RuleModel> _rules = [];
    private readonly List<IgnoreModel> _ignores = [];

    // where each lexer state is named first
    private readonly Dictionary<string, ExpressionSyntax> _statePlaces = [];

    private INamedTypeSymbol? _tokenType;
    private TokenEnum? _tokens;

    private ClassReader (INamedTypeSymbol grammar, AttributeData option, CancellationToken cancel)
    {
        _class = grammar;
        _option = option;
        _tree = option.ApplicationSyntaxReference?.SyntaxTree;
        _cancel = cancel;
    }

    /// <summary>Finds out whether a node declares a class, where [CookCCOption] can be. The compiler reports others.</summary>
    /// <param name="node">the node.</param>
    /// <returns>whether it does.</returns>
    public static bool IsClass (SyntaxNode node)
    {
        return node.IsKind (SyntaxKind.ClassDeclaration) || node.IsKind (SyntaxKind.RecordDeclaration);
    }

    /// <summary>Reads a grammar class.</summary>
    /// <param name="grammar">a class with [CookCCOption].</param>
    /// <param name="cancel">stops the work, for example because the user typed on.</param>
    /// <returns>the grammar and what is wrong with it.</returns>
    public static GrammarResult Read (INamedTypeSymbol grammar, CancellationToken cancel)
    {
        return new ClassReader (grammar, Attributes (grammar, AttributeSource.CookCCOption).First (), cancel).Read ();
    }

    /// <summary>Finds the attributes of a type on a symbol.</summary>
    /// <param name="symbol">the symbol.</param>
    /// <param name="type">the full name of the attribute type.</param>
    /// <returns>the attributes, in the order of the source.</returns>
    public static IEnumerable<AttributeData> Attributes (ISymbol symbol, string type)
    {
        return symbol.GetAttributes ().Where (a => a.AttributeClass?.ToDisplayString () == type);
    }

    /// <summary>Finds out whether an attribute is at a place where nothing reads it.</summary>
    /// <param name="symbol">what the attribute is on.</param>
    /// <param name="attribute">one of our attributes.</param>
    /// <returns>the message, or null if it is in a grammar class or a token enum.</returns>
    public static GrammarMessage? CheckPlace (ISymbol symbol, AttributeData attribute)
    {
        string type = attribute.AttributeClass!.ToDisplayString ();
        string place;
        if (type is AttributeSource.TokenGroup or AttributeSource.TokenName)
        {
            if (symbol.ContainingType?.TypeKind == TypeKind.Enum)
            {
                return null;
            }
            place = "a constant of the token enum";
        }
        else
        {
            INamedTypeSymbol? grammar = symbol as INamedTypeSymbol ?? symbol.ContainingSymbol as INamedTypeSymbol;
            if (grammar != null && Attributes (grammar, AttributeSource.CookCCOption).Any ())
            {
                return null;
            }
            place = type is AttributeSource.Shortcut or AttributeSource.Ignore
                ? "a class with [CookCCOption] or one of its methods"
                : "a method of a class with [CookCCOption]";
        }
        string name = attribute.AttributeClass.Name;
        return new GrammarMessage (Messages.StrayAttribute, SourceRange.Of (Syntax (attribute)!),
            new EquatableArray<string> ([name.Substring (0, name.Length - "Attribute".Length), place]));
    }

    /// <summary>
    /// Checks the values of the tokens where the code of the user and ours pass tokens as int, so that a value has to
    /// tell a token from a character. Elsewhere only the constants themselves are used, and their values do not matter.
    /// </summary>
    /// <param name="model">the grammar.</param>
    /// <param name="positions">where its parts are.</param>
    /// <param name="complete">whether the grammar is built. A lexer without a parser then stays one; in an editor, the
    /// first rule may just not be there yet.</param>
    /// <returns>the message, or null if all is well.</returns>
    public static GrammarMessage? CheckTokenValues (GrammarModel model, IEnumerable<PositionOf> positions, bool complete)
    {
        string reason;
        if (model.Lexes.FirstOrDefault (l => l.Action == LexAction.ReturnResult
            && model.Methods[l.Method].Result.Kind == TypeKindModel.Int) is LexModel lex)
        {
            reason = $"'{model.Methods[lex.Method].Name}' returns int, which";
        }
        else if (complete && model.HasLexer != model.HasParser)
        {
            reason = model.HasLexer ? "YYLex () of a lexer without a parser" : "YYLex () of a parser without a lexer";
        }
        else
        {
            return null;
        }
        List<TokenModel> tokens = model.Tokens?.Groups.SelectMany (g => g.Tokens).ToList () ?? [];
        TokenModel? wrong = tokens.FirstOrDefault (t => !int.TryParse (t.Value, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out int value) || value < 256);
        return wrong == null ? null : new GrammarMessage (Messages.TokenValue,
            positions.First (p => p.Part == "t." + wrong.Name).Range,
            new EquatableArray<string> ([reason, wrong.Name, wrong.Value, tokens[0].Name]));
    }

    private GrammarResult Read ()
    {
        bool extendable = CheckDeclaration ();
        AddPosition ("class", Syntax (_option)?.FirstAncestorOrSelf<TypeDeclarationSyntax> ()?.Identifier);
        FindTokens ();
        ReadShared (_class);
        // The order of the files in a project is that of the file system. The order of patterns and rules matters, so
        // a grammar in several files is read in an order that is the same everywhere.
        foreach (IMethodSymbol method in _class.GetMembers ().OfType<IMethodSymbol> ()
            .Where (m => m.DeclaringSyntaxReferences.Length > 0)
            .OrderBy (m => m.DeclaringSyntaxReferences[0].SyntaxTree != _tree)
            .ThenBy (m => m.DeclaringSyntaxReferences[0].SyntaxTree.FilePath.Replace ('\\', '/'), StringComparer.Ordinal)
            .ThenBy (m => m.DeclaringSyntaxReferences[0].Span.Start))
        {
            _cancel.ThrowIfCancellationRequested ();
            ReadShared (method);
            ReadActions (method);
        }

        INamespaceSymbol space = _class.ContainingNamespace;
        GrammarModel model = new GrammarModel (
            space.IsGlobalNamespace ? "" : space.ToDisplayString (_typeFormat).Substring ("global::".Length),
            new EquatableArray<TypeDeclaration> (OuterTypes ().Reverse ().Select (Declaration)),
            Path.GetFileName (_tree?.FilePath ?? ""),
            _tree == null ? "" : FileHeader (_tree.GetRoot (_cancel)),
            ReadOptions (),
            _tokens,
            new EquatableArray<ShortcutModel> (_shortcuts),
            new EquatableArray<MethodModel> (_methods),
            new EquatableArray<LexModel> (_lexes),
            new EquatableArray<RuleModel> (_rules),
            new EquatableArray<IgnoreModel> (_ignores),
            default);
        if (CheckTokenValues (model, _positions, false) is GrammarMessage message)
        {
            _messages.Add (message);
        }
        List<string> hooks = [];
        List<string> implemented = [];
        CheckMembers (model, hooks, implemented, out string? builtFrom);
        return new GrammarResult (
            extendable ? model with { Hooks = new EquatableArray<string> (hooks) } : null,
            new EquatableArray<GrammarMessage> (_messages),
            new EquatableArray<PositionOf> (_positions),
            new EquatableArray<string> (implemented),
            builtFrom);
    }

    // ---- the class ----

    private IEnumerable<INamedTypeSymbol> OuterTypes ()
    {
        for (INamedTypeSymbol? type = _class; type != null; type = type.ContainingType)
        {
            yield return type;
        }
    }

    private bool CheckDeclaration ()
    {
        foreach (INamedTypeSymbol type in OuterTypes ())
        {
            TypeDeclarationSyntax? declaration = type.DeclaringSyntaxReferences
                .Select (r => r.GetSyntax (_cancel)).OfType<TypeDeclarationSyntax> ()
                .FirstOrDefault (d => !d.Modifiers.Any (SyntaxKind.PartialKeyword));
            if (declaration != null && SymbolEqualityComparer.Default.Equals (type, _class))
            {
                Report (Messages.NotPartial, declaration.Identifier, _class.Name);
            }
            else if (declaration != null)
            {
                Report (Messages.OuterNotPartial, declaration.Identifier, type.Name, _class.Name);
            }
        }
        if (_class.IsStatic)
        {
            Report (Messages.StaticClass, NameOf (_class), _class.Name);
        }
        if (OuterTypes ().Any (t => t.IsFileLocal))
        {
            Report (Messages.FileLocal, NameOf (_class), _class.Name);
        }
        return _messages.Count == 0;
    }

    private static TypeDeclaration Declaration (INamedTypeSymbol type)
    {
        string keyword = type.TypeKind switch
        {
            TypeKind.Interface => "interface",
            TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
            _ => type.IsRecord ? "record" : "class",
        };
        string parameters = string.Join (", ", type.TypeParameters.Select (p => Identifier (p.Name)));
        return new TypeDeclaration (keyword, Identifier (type.Name) + (parameters == "" ? "" : $"<{parameters}>"));
    }

    /// <summary>Writes a name with @ if it is a word of the language, also one like <c>file</c> or <c>required</c>.</summary>
    /// <param name="name">the name.</param>
    /// <returns>the name for C# code.</returns>
    public static string Identifier (string name)
    {
        bool word = SyntaxFacts.GetKeywordKind (name) != SyntaxKind.None
            || SyntaxFacts.GetContextualKeywordKind (name) != SyntaxKind.None;
        return word ? "@" + name : name;
    }

    // The comments before the first code, usually copyright and license. The doc comment of the class is not one of
    // them: the compiler joins those of all parts of the class.
    private static string FileHeader (SyntaxNode root)
    {
        StringBuilder header = new StringBuilder ();
        foreach (SyntaxTrivia trivia in root.GetFirstToken (includeZeroWidth: true).LeadingTrivia)
        {
            switch (trivia.Kind ())
            {
                case SyntaxKind.SingleLineCommentTrivia:
                case SyntaxKind.MultiLineCommentTrivia:
                    header.Append (trivia.ToFullString ().Replace ("\r\n", "\n").Replace ('\r', '\n')).Append ('\n');
                    break;
                case SyntaxKind.WhitespaceTrivia:
                case SyntaxKind.EndOfLineTrivia:
                case SyntaxKind.RegionDirectiveTrivia:
                case SyntaxKind.EndRegionDirectiveTrivia:
                case SyntaxKind.NullableDirectiveTrivia:
                case SyntaxKind.PragmaWarningDirectiveTrivia:
                    break;
                default:
                    return header.ToString ();
            }
        }
        return header.ToString ();
    }

    private GrammarOptions ReadOptions ()
    {
        string start = Named (_option, "Start").Value as string ?? "";
        if (start != "" && !_rules.Any (r => r.Lhs == start))
        {
            Report (Messages.UnknownStart, NamedSyntax (_option, "Start"), start);
        }
        return new GrammarOptions (
            Choice ("LexerTable", "compressed", "ecs"),
            Choice ("ParserTable", "compressed", "ecs"),
            Flag (_option, "LineMode"),
            Flag (_option, "Position"),
            Flag (_option, "Bol"),
            Flag (_option, "WarnBackup"),
            start != "" ? start : _rules.FirstOrDefault ()?.Lhs ?? "");
    }

    private string Choice (string option, params string[] values)
    {
        TypedConstant constant = Named (_option, option);
        if (constant.Kind == TypedConstantKind.Error)
        {
            return values[0];
        }
        string value = constant.Value as string ?? "";
        if (!values.Contains (value))
        {
            string list = string.Join (", ", values.Take (values.Length - 1).Select (v => $"\"{v}\""));
            Report (Messages.OptionValue, NamedSyntax (_option, option),
                option, $"{list} or \"{values[values.Length - 1]}\"", value);
            return values[0];
        }
        return value;
    }

    // Finds members of the user that have a name of ours: the ones that replace a default one, the methods that the
    // build step wrote, and mistakes.
    private void CheckMembers (GrammarModel model, List<string> hooks, List<string> implemented, out string? builtFrom)
    {
        builtFrom = null;
        HashSet<string> members = ApiWriter.Members (model);
        CheckStates (members);
        HashSet<string> generated = new HashSet<string> (model.HasLexer ? members.Concat (model.States) : members);
        // a member cannot have the name of its class or of a type parameter either
        foreach (ISymbol symbol in _class.TypeParameters.Prepend<ISymbol> (_class))
        {
            if (HasName (generated, symbol.Name))
            {
                Report (Messages.GeneratedMember, NameOf (symbol), symbol.Name);
            }
        }
        foreach (ISymbol member in _class.GetMembers ())
        {
            if (member.IsImplicitlyDeclared || !member.Locations[0].IsInSource)
            {
                continue;
            }
            IMethodSymbol? method = member as IMethodSymbol;
            // a generic method, or one with ref, is another overload than ours and may be there
            bool plain = method != null && !method.IsGenericMethod && method.Parameters.All (p => p.RefKind == RefKind.None);
            string key = method == null ? member.Name : Signature (method);
            if (member is INamedTypeSymbol { Name: "YYTables" or "YYSymbolValue" } built && built.DeclaringSyntaxReferences.All (r =>
                r.GetSyntax (_cancel) is TypeDeclarationSyntax t && t.Modifiers.Any (SyntaxKind.PartialKeyword)))
            {
                // a type that the file of the build step adds to
                builtFrom ??= built.GetMembers (ApiWriter.HashName).OfType<IFieldSymbol> ().FirstOrDefault ()?.ConstantValue as string;
                continue;
            }
            if (plain && IsPartialWithBody (method!))
            {
                if (generated.Contains (key))
                {
                    implemented.Add (key);
                }
            }
            else if ((ApiWriter.Hook (model, key) ?? ApiWriter.Hook (model, member.Name)) is (SpecialType result, string declaration))
            {
                // but with the name of a hook, it is one that was meant to be called
                bool fits = member switch
                {
                    // a method cannot replace a property
                    IMethodSymbol m => ApiWriter.Hook (model, key) != null && plain && !m.ReturnsByRef && m.ReturnType.SpecialType == result,
                    IPropertySymbol p => p.GetMethod != null && !p.ReturnsByRef && p.Type.SpecialType == result,
                    _ => false,
                };
                if (fits)
                {
                    hooks.Add (key);
                }
                else
                {
                    Report (Messages.HookDeclaration, NameOf (member), member.Name, declaration);
                }
            }
            else if ((plain && generated.Contains (key)) || generated.Contains (member.Name)
                || member.Name.StartsWith ("_yy", StringComparison.Ordinal)
                || (method == null && HasName (generated, member.Name)))
            {
                Report (Messages.GeneratedMember, NameOf (member), member.Name);
            }
        }
    }

    // The constant of a lexer state cannot have the name of another member of ours, or of one that the compiler adds to
    // a record. With a member of the user, that one is reported.
    private void CheckStates (HashSet<string> members)
    {
        HashSet<string> added = new HashSet<string> (
            _class.GetMembers ().Where (m => m.IsImplicitlyDeclared).Select (m => m.Name));
        foreach (KeyValuePair<string, ExpressionSyntax> state in _statePlaces)
        {
            if (HasName (members, state.Key) || added.Contains (state.Key)
                || state.Key.StartsWith ("_yy", StringComparison.Ordinal))
            {
                Report (Messages.StateMember, state.Value, state.Key);
            }
        }
    }

    // whether there is a member with the name, or a method with any parameters
    private static bool HasName (HashSet<string> members, string name)
    {
        return members.Contains (name) || members.Any (m => m.StartsWith (name + "(", StringComparison.Ordinal));
    }

    private bool IsPartialWithBody (IMethodSymbol method)
    {
        return method.DeclaringSyntaxReferences.Select (r => r.GetSyntax (_cancel)).OfType<MethodDeclarationSyntax> ()
            .Any (m => m.Modifiers.Any (SyntaxKind.PartialKeyword) && (m.Body != null || m.ExpressionBody != null));
    }

    private static string Signature (IMethodSymbol method)
    {
        IEnumerable<string> types = method.Parameters
            .Select (p => p.Type.ToDisplayString (SymbolDisplayFormat.FullyQualifiedFormat));
        return $"{method.Name}({string.Join (",", types)})";
    }

    // ---- tokens ----

    private void FindTokens ()
    {
        if (Named (_option, "TokenClass").Value is ITypeSymbol option && option.TypeKind != TypeKind.Error)
        {
            if (option is INamedTypeSymbol { TypeKind: TypeKind.Enum } tokenType)
            {
                _tokenType = tokenType;
            }
            else
            {
                Report (Messages.NotAnEnum, NamedSyntax (_option, "TokenClass"), option.ToDisplayString ());
            }
        }
        foreach (INamedTypeSymbol nested in _class.GetTypeMembers ()
            .Where (t => Attributes (t, AttributeSource.CookCCToken).Any ()))
        {
            if (_tokenType == null)
            {
                _tokenType = nested;
            }
            else if (!SymbolEqualityComparer.Default.Equals (_tokenType, nested))
            {
                Report (Messages.SecondTokenEnum, NameOf (nested), nested.Name, _tokenType.Name);
            }
        }
        for (INamedTypeSymbol? outer = _tokenType?.ContainingType; outer != null; outer = outer.ContainingType)
        {
            if (outer.IsUnboundGenericType || outer.TypeArguments.Any (HasTypeParameter))
            {
                Report (Messages.GenericTokenEnum, NameOf (_tokenType!), _tokenType!.Name);
                break;
            }
        }
        // in a file-local grammar class, that is already reported
        for (INamedTypeSymbol? type = _tokenType; type != null; type = type.ContainingType)
        {
            if (type.IsFileLocal && !OuterTypes ().Any (t => t.IsFileLocal))
            {
                Report (Messages.FileLocalTokenEnum, NameOf (_tokenType!), _tokenType!.Name);
                break;
            }
        }
        if (_tokenType != null)
        {
            _tokens = ReadTokens (_tokenType);
        }
    }

    // H<int> has a constant for an attribute, and the T of H<T> or H<T[]> does not
    private static bool HasTypeParameter (ITypeSymbol type)
    {
        return type switch
        {
            ITypeParameterSymbol => true,
            IArrayTypeSymbol array => HasTypeParameter (array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Any (HasTypeParameter)
                || (named.ContainingType != null && HasTypeParameter (named.ContainingType)),
            _ => false,
        };
    }

    private TokenEnum ReadTokens (INamedTypeSymbol type)
    {
        List<TokenGroupModel> groups = [];
        Dictionary<string, string> values = [];
        string association = "";
        List<TokenModel> tokens = [];
        foreach (IFieldSymbol constant in type.GetMembers ().OfType<IFieldSymbol> ().Where (f => f.HasConstantValue))
        {
            AttributeData? group = Attributes (constant, AttributeSource.TokenGroup).FirstOrDefault ();
            if (group != null)
            {
                AddGroup ();
                association = ReadAssociation (group);
            }

            string value = Convert.ToString (constant.ConstantValue, CultureInfo.InvariantCulture)!;
            if (constant.Name == "error")
            {
                Report (Messages.ErrorToken, NameOf (constant));
            }
            else if (!IsSymbolName (constant.Name))
            {
                Report (Messages.SymbolName, NameOf (constant), constant.Name);
            }
            if (values.TryGetValue (value, out string? other))
            {
                Report (Messages.SameValue, NameOf (constant), constant.Name, other);
            }
            else
            {
                values.Add (value, constant.Name);
            }
            tokens.Add (new TokenModel (constant.Name, value, ReadReadableName (constant)));
            AddPosition ("t." + constant.Name, NameOf (constant));
        }
        AddGroup ();
        return new TokenEnum (type.ToDisplayString (_typeFormat), new EquatableArray<TokenGroupModel> (groups));

        void AddGroup ()
        {
            if (tokens.Count > 0)
            {
                groups.Add (new TokenGroupModel (association, new EquatableArray<TokenModel> (tokens)));
                tokens.Clear ();
            }
        }
    }

    private string ReadAssociation (AttributeData group)
    {
        switch (Argument (group, 0).Value)
        {
            case 0:
                return "left";
            case 1:
                return "right";
            case 2 or null:
                return "nonassoc";
            default:
                Report (Messages.TokenTypeValue, ArgumentSyntax (group, 0, "type"));
                return "nonassoc";
        }
    }

    private string? ReadReadableName (IFieldSymbol constant)
    {
        AttributeData? attribute = Attributes (constant, AttributeSource.TokenName).FirstOrDefault ();
        string? name = attribute == null ? null : Text (attribute, 0);
        if (name != null && (string.IsNullOrWhiteSpace (name) || name.Any (char.IsControl) || XmlText.FindInvalid (name) >= 0))
        {
            Report (Messages.TokenName, ArgumentSyntax (attribute!, 0, "name"));
        }
        return name;
    }

    // Reads a token in an attribute. "$" and "error" are only for [Lex]; the others have a message of their own that
    // says what they take.
    private TokenRef ReadToken (TypedConstant constant, SyntaxNodeOrToken? place, string? otherMessage = null)
    {
        switch (constant.Kind)
        {
            case TypedConstantKind.Error:
                return default;
            case TypedConstantKind.Enum when !SymbolEqualityComparer.Default.Equals (constant.Type, _tokenType):
                if (_tokenType == null)
                {
                    Report (Messages.UnmarkedEnum, place, constant.Type!.Name);
                }
                else
                {
                    Report (Messages.OtherEnum, place, constant.Type!.Name, _tokenType.Name);
                }
                return default;
            case TypedConstantKind.Enum:
                string value = Convert.ToString (constant.Value, CultureInfo.InvariantCulture)!;
                TokenModel? token = _tokens!.Groups.SelectMany (g => g.Tokens).FirstOrDefault (t => t.Value == value);
                if (token != null)
                {
                    return new TokenRef (TokenRefKind.Name, token.Name);
                }
                break;
            case TypedConstantKind.Primitive when constant.Value is char c:
                // 0 is the end of the input, CookCC's parsers use 1 to 4 themselves, and the tokens of the enum start at 256
                if (c is >= '\u0005' and <= '\u00ff')
                {
                    return new TokenRef (TokenRefKind.Character, c.ToString ());
                }
                Report (Messages.TokenCharacter, place);
                return default;
            case TypedConstantKind.Primitive when otherMessage == null && constant.Value is "$":
                return new TokenRef (TokenRefKind.EndOfInput, "$");
            case TypedConstantKind.Primitive when otherMessage == null && constant.Value is "error":
                return new TokenRef (TokenRefKind.Error, "error");
        }
        Report (otherMessage ?? Messages.NotAToken, place);
        return default;
    }
}
