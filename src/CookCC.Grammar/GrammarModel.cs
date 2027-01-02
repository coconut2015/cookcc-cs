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
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CookCC.Grammar;

/// <summary>
/// What the attributes of one grammar class say. It has no positions, so that it stays equal when text above a method
/// moves; those are in <see cref="GrammarResult.Positions"/>. Names that go into generated code are written as C# needs
/// them, such as <c>@class</c>, and types with <c>global::</c>.
/// </summary>
internal sealed record GrammarModel (
    string Namespace,
    EquatableArray<TypeDeclaration> Types,
    string FileName,
    string FileHeader,
    GrammarOptions Options,
    TokenEnum? Tokens,
    EquatableArray<ShortcutModel> Shortcuts,
    EquatableArray<MethodModel> Methods,
    EquatableArray<LexModel> Lexes,
    EquatableArray<RuleModel> Rules,
    EquatableArray<IgnoreModel> Ignores,
    EquatableArray<string> Hooks)
{
    /// <summary>Whether there is a lexer. A class without any rule or pattern yet gets both parts.</summary>
    public bool HasLexer => Lexes.Count > 0 || Rules.Count == 0;

    /// <summary>Whether there is a parser.</summary>
    public bool HasParser => Rules.Count > 0 || Lexes.Count == 0;

    /// <summary>Whether the class has its own <c>YYWrap ()</c>.</summary>
    public bool HasWrap => HasLexer && Hooks.Contains ("YYWrap()");

    /// <summary>Whether a <c>YYWrap ()</c> in the class can call <c>YYSetBol ()</c>.</summary>
    public bool HasWrapBol => HasWrap && Options.Bol;

    /// <summary>The lexer states. The index of a state is the value of its constant.</summary>
    public EquatableArray<string> States =>
        new EquatableArray<string> (new[] { "INITIAL" }.Concat (Lexes.SelectMany (l => l.States)).Distinct ());

    /// <summary>
    /// Gets a number for the grammar and the version of cookcc-cs, which the build step writes into its file. With it, the
    /// source generator finds out whether that file is still right.
    /// </summary>
    /// <returns>16 hexadecimal digits, the same on every machine.</returns>
    public string GetHash ()
    {
        string version = typeof (GrammarModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute> ()!
            .InformationalVersion;
        // the line ends of a file can be others on the next machine
        string text = (version + " " + this).Replace ("\r\n", "\n");
        using SHA256 sha = SHA256.Create ();
        return string.Concat (sha.ComputeHash (Encoding.UTF8.GetBytes (text)).Take (8).Select (b => b.ToString ("x2")));
    }
}

/// <summary>The grammar class or a type around it, outermost first.</summary>
/// <param name="Keyword">class, record, struct, record struct or interface.</param>
/// <param name="Name">the name with its type parameters.</param>
internal sealed record TypeDeclaration (string Keyword, string Name);

internal sealed record GrammarOptions (
    string LexerTable, string ParserTable, bool LineMode, bool Position, bool Bol, bool WarnBackup, string Start);

/// <summary>The token enum.</summary>
/// <param name="Type">its full name.</param>
/// <param name="Groups">the tokens by precedence, lowest first.</param>
internal sealed record TokenEnum (string Type, EquatableArray<TokenGroupModel> Groups);

/// <summary>Tokens of one precedence.</summary>
/// <param name="Association">left, right or nonassoc; empty for the tokens before the first [TokenGroup].</param>
/// <param name="Tokens">the tokens.</param>
internal sealed record TokenGroupModel (string Association, EquatableArray<TokenModel> Tokens);

/// <summary>A token.</summary>
/// <param name="Name">the name of the enum constant, without @.</param>
/// <param name="Value">the value of the enum constant.</param>
/// <param name="ReadableName">the name for error messages, or null.</param>
internal sealed record TokenModel (string Name, string Value, string? ReadableName);

internal enum TokenRefKind
{
    None,
    Name,
    EndOfInput,
    Error,
    Character,
}

/// <summary>A token named in an attribute.</summary>
/// <param name="Kind">what it is.</param>
/// <param name="Text">the name of the constant, or the character.</param>
internal readonly record struct TokenRef (TokenRefKind Kind, string Text);

internal enum TypeKindModel
{
    Void,
    Int,
    TokenEnum,
    Other,
}

/// <summary>The type of a parameter or a result.</summary>
/// <param name="Kind">what it means for a grammar.</param>
/// <param name="Name">its full name.</param>
/// <param name="IsValueType">whether it is a value type.</param>
/// <param name="CanBeNull">whether null is a value of it, as far as the code says. Without nullable annotations, it is for
/// all reference types.</param>
internal sealed record TypeModel (TypeKindModel Kind, string Name, bool IsValueType, bool CanBeNull);

internal sealed record ParameterModel (string Name, TypeModel Type);

internal sealed record MethodModel (string Name, TypeModel Result, EquatableArray<ParameterModel> Parameters);

internal sealed record ShortcutModel (string Name, string Pattern);

/// <summary>What the lexer does with the result of an action.</summary>
internal enum LexAction
{
    /// <summary>void and no token: go on.</summary>
    Continue,

    /// <summary>int or the token enum, and no token: the result is the token.</summary>
    ReturnResult,

    /// <summary>void and a token: return the token.</summary>
    ReturnToken,

    /// <summary>a result and a token: return the token, and the result is its value.</summary>
    ReturnTokenWithValue,
}

/// <summary>A [Lex]. Its id for CookCC is <c>l</c> and its index.</summary>
/// <param name="Method">the index of the method.</param>
/// <param name="Pattern">the pattern.</param>
/// <param name="States">the lexer states.</param>
/// <param name="NoCase">whether case does not matter.</param>
/// <param name="Token">the token it returns.</param>
/// <param name="Action">what happens with the result.</param>
internal sealed record LexModel (
    int Method, string Pattern, EquatableArray<string> States, bool NoCase, TokenRef Token, LexAction Action);

/// <summary>A [Rule]. Its id for CookCC is <c>r</c> and its index.</summary>
/// <param name="Method">the index of the method, whose result type says what the rule does.</param>
/// <param name="Lhs">the symbol that the rule defines.</param>
/// <param name="Rhs">the symbols that it consists of.</param>
/// <param name="Args">for each parameter, the position of its symbol, from 1.</param>
/// <param name="Precedence">the token whose precedence the rule has.</param>
/// <param name="EndsParse">whether the result is the number that ends the parse, and not a value.</param>
internal sealed record RuleModel (
    int Method, string Lhs, string Rhs, EquatableArray<int> Args, TokenRef Precedence, bool EndsParse);

internal sealed record IgnoreModel (EquatableArray<TokenRef> Tokens, EquatableArray<TokenRef> Captured);
