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
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CookCC.Grammar;

/// <summary>The messages about a grammar. An id is never used again for something else.</summary>
internal static class Messages
{
    private static readonly List<DiagnosticDescriptor> _all = [];

    // the class
    public static readonly string NotPartial = Add (1, "The grammar class '{0}' must be partial, since CookCC writes the rest of it");
    public static readonly string OuterNotPartial = Add (2, "'{0}' must be partial, since the grammar class '{1}' is inside it");
    public static readonly string StaticClass = Add (3, "The grammar class '{0}' cannot be static");
    public static readonly string FileLocal = Add (4, "The grammar class '{0}' cannot be in a file-local type, since CookCC writes the rest of it in another file");
    public static readonly string GeneratedMember = Add (5, "CookCC generates '{0}' in the grammar class; give this another name");
    public static readonly string HookDeclaration = Add (6, "'{0}' replaces a method of CookCC and must be declared as '{1}'");
    public static readonly string StrayAttribute = Add (7, "[{0}] has no effect here: it goes on {1}");

    // options
    public static readonly string OptionValue = Add (10, "{0} must be {1}, not \"{2}\"");
    public static readonly string UnknownStart = Add (11, "No [Rule] defines the start symbol '{0}'");

    // tokens
    public static readonly string SecondTokenEnum = Add (20, "'{0}' is a second token enum; the first is '{1}'");
    public static readonly string NotAnEnum = Add (21, "TokenClass must be an enum, and '{0}' is not one");
    public static readonly string NotAToken = Add (22, "Token must be a constant of the token enum, a character, \"$\" for the end of the input or \"error\"");
    public static readonly string OtherEnum = Add (23, "'{0}' is not the token enum of this grammar, which is '{1}'");
    public static readonly string UnmarkedEnum = Add (24, "'{0}' is not the token enum of this grammar: name it with TokenClass, or put it into the grammar class and mark it with [CookCCToken]");
    public static readonly string ErrorToken = Add (25, "A token cannot be named 'error', which is the error token of the grammar");
    public static readonly string SameValue = Add (26, "The token '{0}' has the same value as '{1}'");
    public static readonly string TokenName = Add (27, "The name of a token cannot be empty, or have control characters or half of a surrogate pair");
    public static readonly string TokenTypeValue = Add (28, "TokenGroup must have a value of TokenType");
    public static readonly string TokenCharacter = Add (29, "A character token must be from '\\u0005' to '\\u00ff'");

    public static readonly string GenericTokenEnum = Add (30, "The token enum '{0}' is in a generic class, and C# does not allow its constants in attributes: move it out, and name it with TokenClass");
    public static readonly string FileLocalTokenEnum = Add (31, "The token enum '{0}' is file-local, so the code that CookCC writes in another file cannot use it");
    public static readonly string TokenValue = Add (32, "{0} gives tokens as numbers, where 0 is the end of the input and 1 to 255 are characters. So the value of '{1}' must be from 256 to 2147483647, not {2}; give '{3}', the first token, the value 256");

    // patterns
    public static readonly string EmptyPattern = Add (40, "The pattern is empty");
    public static readonly string StateName = Add (41, "'{0}' cannot be the name of a lexer state");
    public static readonly string ShortcutName = Add (42, "'{0}' cannot be the name of a shortcut");
    public static readonly string SecondShortcut = Add (43, "The shortcut '{0}' is already defined");
    public static readonly string StateMember = Add (44, "The lexer state '{0}' gets a constant with its name, but the class has another member with that name; give the state another name");

    // rules
    public static readonly string SymbolName = Add (50, "'{0}' cannot be the name of a grammar symbol");
    public static readonly string ArgsCount = Add (51, "'{0}' has {1} parameter(s), but Args has {2} value(s)");
    public static readonly string ArgsRange = Add (52, "There is no symbol {0}: the rule has {1} symbol(s)");
    public static readonly string TooManyParameters = Add (53, "'{0}' has {1} parameter(s), but the rule has {2} symbol(s); Args says which symbols to pass");
    public static readonly string Precedence = Add (54, "Precedence must be a constant of the token enum: only those have a precedence");
    public static readonly string IgnoreNothing = Add (55, "[Ignore] names no token");
    public static readonly string IgnoreToken = Add (56, "[Ignore] takes constants of the token enum and characters");
    public static readonly string RuleCharacter = Add (57, "A rule cannot have the character U+{0} here: a control character has to be a character token in quotes");
    public static readonly string ChoiceSymbol = Add (58, "A choice is one symbol, so this rule has only symbol 1: write a [Rule] for each alternative to pass their symbols");
    public static readonly string RuleResult = Add (59, "Value = false ends the parse with the int that the method returns, but '{0}' returns '{1}'");

    // methods
    public static readonly string GenericMethod = Add (60, "The action '{0}' cannot be generic");
    public static readonly string StaticMethod = Add (61, "The action '{0}' cannot be static");
    public static readonly string NotAMethod = Add (62, "An action must be an ordinary method");
    public static readonly string LexParameters = Add (63, "'{0}' is called for a pattern and cannot have parameters; YyText () has the text");
    public static readonly string LexResult = Add (64, "'{0}' returns '{1}' without a Token: it must return void, int or the token enum, or name the Token that it is the value of");
    public static readonly string ByReference = Add (65, "'{0}' cannot use ref, out or in: CookCC passes values");
    public static readonly string NotStorable = Add (66, "A value of the type '{0}' cannot be kept by the parser");
    public static readonly string UnknownType = Add (67, "The type '{0}' is not known. If another source generator writes it, declare it in the project or in a referenced one: source generators cannot see each other's types");

    // values, which only the build step checks, since CookCC has to take the rules apart first
    public static readonly string ArgumentType = Add (70, "The parameter '{0}' of '{1}' is '{2}', but symbol {3} of the rule, {4}, {5}");
    public static readonly string ArgumentEnds = Add (71, "The parameter '{0}' of '{1}' gets no value: all rules of {2} have Value = false, which ends the parse");
    public static readonly string EndlessSymbol = Add (73, "No input can match '{0}': every one of its rules leads back to it");
    public static readonly string ArgumentNull = Add (74, "The parameter '{0}' of '{1}' is '{2}', but symbol {3} of the rule, {4}, can be null: it is '{5}' from '{6}'", DiagnosticSeverity.Warning);

    // the two generated parts
    public static readonly string OutOfDate = Add (80, "The generated parser or lexer of '{0}' is not from this grammar. Build the project to update it. A grammar with #if has to be the same for all target frameworks", DiagnosticSeverity.Warning);

    public static IReadOnlyList<DiagnosticDescriptor> All => _all;

    public static DiagnosticDescriptor Get (string id) => _all.Single (d => d.Id == id);

    private static string Add (int number, string text, DiagnosticSeverity severity = DiagnosticSeverity.Error)
    {
        string id = $"COOKCC{number:000}";
        _all.Add (new DiagnosticDescriptor (id, "CookCC grammar", text, "CookCC", severity, true));
        return id;
    }
}
