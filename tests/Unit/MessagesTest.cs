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
using System.Reflection;
using CookCC.Generator;
using Microsoft.CodeAnalysis;

namespace CookCC.Tests.Unit;

/// <summary>
/// Every message about a grammar. In a source here, <c>«</c> and <c>»</c> are around the place that has to be marked.
/// </summary>
public class MessagesTest
{
    private const string Enum = "[CookCCToken] enum Tokens { A, B }";

    // Each one is a file. Short ones are the members of a grammar class with a token enum.
    private static readonly (string Id, string Text, string Source)[] _cases =
    [
        ("001", "'G' must be partial", "[CookCCOption] class «G» { }"),
        ("002", "'Outer' must be partial, since the grammar class 'G' is inside it",
            "class «Outer» { [CookCCOption] partial class G { } }"),
        ("002", "'Outer' must be partial", "struct «Outer»<T> { partial class Middle { [CookCCOption] partial class G { } } }"),
        ("003", "'G' cannot be static", "[CookCCOption] static partial class «G» { }"),
        ("004", "'G' cannot be in a file-local type", "[CookCCOption] file partial class «G» { }"),
        ("005", "CookCC generates 'YYText'", "[Lex (\"a\")] void «YYText» () { }"),
        ("005", "CookCC generates 'YYText'", "[Lex (\"a\")] void L () { } int «YYText» (int other) => other;"),
        ("005", "CookCC generates 'YYText'", "[Lex (\"a\")] void L () { } int «YYText»<T> () => 1;"),
        ("005", "CookCC generates 'YYText'", "[Lex (\"a\")] void L () { } string «YYText» => \"\";"),
        ("005", "CookCC generates 'YYValue'", "[Lex (\"a\")] void L () { } object? «YYValue» => null;"),
        ("005", "CookCC generates 'YYLex'", "int «YYLex» => 0; [Rule (\"a\", \"\")] void R () { }"),
        ("005", "CookCC generates 'YYBegin'", "void «YYBegin» (string other) { }"),
        ("005", "CookCC generates 'YYSetInput'", "void «YYSetInput» (System.IO.TextReader input) { }"),
        ("005", "CookCC generates 'YYLine'", "[CookCCOption (Position = true)] partial class G { int «YYLine» => 1; }"),
        ("005", "CookCC generates 'INITIAL'", "int «INITIAL»;"),
        ("005", "CookCC generates 'STRING'", "class «STRING» { } [Lex (\"a\", State = \"STRING\")] void L () { }"),
        ("005", "CookCC generates '_yyOther'", "int «_yyOther»;"),
        ("005", "CookCC generates 'YYSymbol'", "struct «YYSymbol» { } [Rule (\"a\", \"\")] void R () { }"),
        ("005", "CookCC generates 'YYPeekLookahead'", "int «YYPeekLookahead» () => 0; [Rule (\"a\", \"\")] void R () { }"),
        ("005", "CookCC generates 'YYCallWrap'",
            "[CookCCOption (Bol = true)] partial class G { bool YYWrap () => true; int «YYCallWrap» () => 0; }"),
        ("005", "CookCC generates 'YYReset'", "[CookCCOption] partial class «YYReset» { }"),
        ("005", "CookCC generates 'A'",
            "[CookCCOption] partial class G<«A»> { [Lex (\"a\", State = \"A\")] void L () { } }"),
        ("006", "'YYWrap' replaces a member of CookCC and must be declared as 'bool YYWrap ()'", "void «YYWrap» () { }"),
        ("006", "declared as 'bool YYWrap ()'", "bool? «YYWrap» () => true;"),
        ("006", "declared as 'bool YYWrap ()'", "bool «YYWrap»<T> () => true;"),
        ("006", "declared as 'bool YYParseError (int token)'", "bool «YYParseError» (ref int token) => true;"),
        ("006", "declared as 'int YYLex ()'", "int? «YYLex» () => 0; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "string «YYValue» => \"\"; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? «YYValue» { set { } } [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? «YYValue» () => null; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? «YYValue»; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? _v; ref object? «YYValue» => ref _v; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? «YYValue» (int other) => null; [Rule (\"a\", \"\")] void R () { }"),
        ("006", "declared as 'object? YYValue { get; }'", "object? «YYValue»<T> () => null; [Rule (\"a\", \"\")] void R () { }"),
        ("007", "[Lex] has no effect here: it goes on a method of a class with [CookCCOption]",
            "class G { [«Lex (\"a\")»] void L () { } }"),
        ("007", "[Rule] has no effect", "void M () { [«Rule (\"a\", \"\")»] void Local () { } }"),
        ("007", "[Ignore] has no effect here: it goes on a class with [CookCCOption] or one of its methods",
            "[«Ignore ('a')»] class G { }"),
        ("007", "[Shortcut] has no effect", "[«Shortcut (\"a\", \"a\")»] class G { }"),
        ("007", "[TokenGroup] has no effect here: it goes on a constant of the token enum", "class G { [«TokenGroup»] int a; }"),
        ("007", "[TokenName] has no effect", "class G { [«TokenName (\"a\")»] int a; }"),

        ("010", "LexerTable must be \"compressed\" or \"ecs\", not \"full\"",
            "[CookCCOption (LexerTable = «\"full\"»)] partial class G { }"),
        ("010", "LexerTable must be \"compressed\" or \"ecs\", not \"fast\"",
            "[CookCCOption (LexerTable = «\"fast\"»)] partial class G { }"),
        ("010", "ParserTable must be \"compressed\" or \"ecs\", not \"full\"",
            "[CookCCOption (LineMode = true, ParserTable = «\"full\"»)] partial class G { }"),
        ("010", "not \"\"", "[CookCCOption (ParserTable = «null!»)] partial class G { }"),
        ("011", "No [Rule] defines the start symbol 'b'",
            "[CookCCOption (Start = «\"b\"»)] partial class G { [Rule (\"a\", \"\")] void R () { } }"),

        ("020", "'Second' is a second token enum; the first is 'Tokens'", "[CookCCToken] enum «Second» { C }"),
        ("020", "'Tokens' is a second token enum; the first is 'Other'",
            "enum Other { } [CookCCOption (TokenClass = typeof (Other))] partial class G { [CookCCToken] enum «Tokens» { A } }"),
        ("021", "TokenClass must be an enum, and 'string' is not one",
            "[CookCCOption (TokenClass = «typeof (string)»)] partial class G { }"),
        ("021", "'int[]' is not one", "[CookCCOption (TokenClass = «typeof (int[])»)] partial class G { }"),
        ("022", "Token must be a constant of the token enum, a character,", "[Lex (\"a\", Token = «\"A\"»)] void L () { }"),
        ("022", "Token must be", "[Lex (\"a\", Token = «(Tokens)7»)] void L () { }"),
        ("022", "Token must be", "[Lex (\"a\", Token = «0»)] void L () { }"),
        ("022", "Token must be", "[Lex (\"a\", Token = «typeof (int)»)] void L () { }"),
        ("022", "Token must be", "[Lex (\"a\", Token = «new[] { 1 }»)] void L () { }"),
        ("023", "'DayOfWeek' is not the token enum of this grammar, which is 'Tokens'",
            "[Lex (\"a\", Token = «System.DayOfWeek.Friday»)] void L () { }"),
        ("024", "'Tokens' is not the token enum of this grammar: name it with TokenClass",
            Enum + " [CookCCOption] partial class G { [Lex (\"a\", Token = «Tokens.A»)] void L () { } }"),
        ("025", "cannot be named 'error'", "[CookCCOption] partial class G { [CookCCToken] enum Tokens { «error» } }"),
        ("026", "The token 'B' has the same value as 'A'",
            "[CookCCOption] partial class G { [CookCCToken] enum Tokens { A = 1, «B» = 1 } }"),
        ("027", "cannot be empty", "[CookCCOption] partial class G { [CookCCToken] enum Tokens { [TokenName («\" \"»)] A } }"),
        ("027", "control characters",
            "[CookCCOption] partial class G { [CookCCToken] enum Tokens { [TokenName («\"a\\n\"»)] A } }"),
        ("027", "half of a surrogate pair",
            "[CookCCOption] partial class G { [CookCCToken] enum Tokens { [TokenName («\"a\\ud800\"»)] A } }"),
        ("028", "TokenGroup must have a value of TokenType",
            "[CookCCOption] partial class G { [CookCCToken] enum Tokens { [TokenGroup («(TokenType)9»)] A } }"),
        ("029", "from '\\u0005' to '\\u00ff'", "[Lex (\"a\", Token = «'\\u0100'»)] void L () { }"),
        ("029", "from '\\u0005' to '\\u00ff'", "[Ignore («'\\u0004'»)] void L () { }"),
        ("030", "The token enum 'Tokens' is in a generic class",
            "partial class Outer<T> { [CookCCOption] partial class G { [CookCCToken] enum «Tokens» { A } } }"),
        ("030", "The token enum 'Tokens' is in a generic class",
            "class H<T> { public enum «Tokens» { A } } [CookCCOption (TokenClass = typeof (H<>.Tokens))] partial class G { }"),
        ("030", "The token enum 'Tokens' is in a generic class",
            "class H<T> { public enum «Tokens» { A } } partial class Outer<T> { [CookCCOption (TokenClass = typeof (H<T[]>.Tokens))] partial class G { } }"),
        ("031", "The token enum 'Tokens' is file-local",
            "file enum «Tokens» { A } [CookCCOption (TokenClass = typeof (Tokens))] partial class G { }"),
        ("031", "The token enum 'Tokens' is file-local",
            "file class F { public enum «Tokens» { A } } [CookCCOption (TokenClass = typeof (F.Tokens))] partial class G { }"),
        ("032", "'L' returns int, which gives tokens as numbers, where 0 is the end of the input and 1 to 255 are characters. "
            + "So the value of 'C' must be from 256 to 2147483647, not 255; give 'B', the first token, the value 256",
            "enum E { B = 256, «C» = 255 } [CookCCOption (TokenClass = typeof (E))] partial class G { [Lex (\"a\")] int L () => 1; }"),
        ("032", "not -1;", "enum E { «B» = -1 } [CookCCOption (TokenClass = typeof (E))] partial class G { [Lex (\"a\")] int L () => 1; }"),
        ("032", "not 18446744073709551615;",
            "enum E : ulong { B = 256, «C» = ulong.MaxValue } [CookCCOption (TokenClass = typeof (E))] partial class G "
            + "{ [Lex (\"a\")] int L () => 1; }"),

        ("040", "The pattern is empty", "[Lex («\"\"»)] void L () { }"),
        ("040", "The pattern is empty", "[Lex («null!»)] void L () { }"),
        ("040", "The pattern is empty", "[Shortcut (\"a\", «\"\"»)] void L () { }"),
        ("041", "'A-B' cannot be the name of a lexer state", "[Lex (\"a\", State = «\"INITIAL A-B\"»)] void L () { }"),
        ("042", "'a b' cannot be the name of a shortcut", "[Shortcut («\"a b\"», \"a\")] void L () { }"),
        ("042", "'9' cannot", "[Shortcut (pattern: \"a\", name: «\"9\"»)] void L () { }"),
        ("043", "The shortcut 'a' is already defined",
            "[Shortcut (\"a\", \"a\")] void L () { } [Shortcut («\"a\"», \"b\")] void M () { }"),
        ("044", "The lexer state 'YYEcho'", "[Lex (\"a\", State = «\"INITIAL YYEcho\"»)] void L () { }"),
        ("044", "The lexer state 'YYText'", "[Lex (\"a\", State = «\"YYText\"»)] void L () { }"),
        ("044", "The lexer state 'YYReset'",
            "[Lex (\"a\", State = «\"YYReset\"»)] void L () { } [Lex (\"b\", State = \"YYReset\")] void M () { }"),
        ("044", "The lexer state '_yyBol'", "[Lex (\"a\", State = «\"_yyBol\"»)] void L () { }"),
        ("044", "The lexer state '_yyLater'", "[Lex (\"a\", State = «\"_yyLater\"»)] void L () { }"),
        ("044", "The lexer state 'YYSavedInput'", "[Lex (\"a\", State = «\"YYSavedInput\"»)] void L () { }"),
        ("044", "The lexer state 'EqualityContract'",
            "[CookCCOption] partial record G { [Lex (\"a\", State = «\"EqualityContract\"»)] void L () { } }"),
        ("044", "The lexer state 'PrintMembers'",
            "[CookCCOption] partial record G { [Lex (\"a\", State = «\"PrintMembers\"»)] void L () { } }"),

        ("050", "'' cannot be the name of a grammar symbol", "[Rule («\"\"», \"\")] void R () { }"),
        ("050", "'a b' cannot", "[Rule («\"a b\"», \"\")] void R () { }"),
        ("050", "'error' cannot", "[Rule («\"error\"», \"\")] void R () { }"),
        ("050", "'é' cannot", "[CookCCOption] partial class G { [CookCCToken] enum Tokens { «é» } }"),
        ("051", "'R' has 1 parameter(s), but Args has 2 value(s)",
            "[Rule (\"a\", \"A B\", Args = «new[] { 1, 2 }»)] void R (object a) { }"),
        ("051", "Args has 0 value(s)", "[Rule (\"a\", \"A B\", Args = «new int[0]»)] void R (object a) { }"),
        ("052", "There is no symbol 3: the rule has 2 symbol(s)",
            "[Rule (\"a\", \"A B\", Args = new[] { 1, «3» })] void R (object a, object b) { }"),
        ("052", "There is no symbol 0", "[Rule (\"a\", \"A B\", Args = [«0»])] void R (object a) { }"),
        ("053", "'R' has 2 parameter(s), but the rule has 1 symbol(s)",
            "[«Rule (\"a\", \"A\")»] void R (object a, object b) { }"),
        ("053", "'R' has 4 parameter(s), but the rule has 3 symbol(s)",
            "[«Rule (\"a\", \"(A (B)) A\")»] void R (object a, object b, object c, object d) { }"),
        ("053", "'R' has 3 parameter(s), but the rule has 2 symbol(s)",
            "[«Rule (\"a\", \"A (B A)?\")»] void R (object a, object b, object c) { }"),
        ("052", "There is no symbol 4: the rule has 3 symbol(s)",
            "[Rule (\"a\", \"A (B A)\", Args = new[] { 3, «4» })] void R (object a, object b) { }"),
        ("054", "only those have a precedence", "[Rule (\"a\", \"'+'\", Precedence = «'+'»)] void R () { }"),
        ("054", "Precedence must be", "[Rule (\"a\", \"A\", Precedence = «\"error\"»)] void R () { }"),
        ("055", "[Ignore] names no token", "[«Ignore»] void L () { }"),
        ("055", "[Ignore] names no token", "[«Ignore (null!)»] void L () { }"),
        ("055", "[Ignore] names no token", "[«Ignore (Capture = new object[0])»] void L () { }"),
        ("056", "[Ignore] takes", "[Ignore (Tokens.A, «\"$\"»)] void L () { }"),
        ("056", "[Ignore] takes", "[Ignore (new object[] { 'a', «1» })] void L () { }"),
        ("056", "[Ignore] takes", "[Ignore (Capture = new object[] { 'a', «null!» })] void L () { }"),
        ("057", "the character U+0001 here", "[Rule (\"a\", «\"'b' \\x1 'c'\"»)] void R () { }"),
        ("057", "the character U+0005 here", "[Rule (\"a\", «\"'b'\\u0005'c'\"»)] void R () { }"),
        ("057", "the character U+000C here", "[Rule (\"a\", «\"b\\fc\"»)] void R () { }"),
        ("058", "A choice is one symbol, so this rule has only symbol 1: write a [Rule] for each alternative",
            "[«Rule (\"a\", \"A B | A\")»] void R (object a, object b) { }"),
        ("058", "A choice is one symbol", "[Rule (\"a\", \"A B | B A\", Args = new[] { 1, «2» })] void R (object a, object b) { }"),
        ("052", "There is no symbol 0", "[Rule (\"a\", \"A | B\", Args = [«0»])] void R (object a) { }"),
        ("053", "'R' has 2 parameter(s), but the rule has 1 symbol(s)",
            "[«Rule (\"a\", \"(A B | A)\")»] void R (object a, object b) { }"),
        ("059", "Value = false ends the parse with the int that the method returns, but 'R' returns 'long'",
            "[Rule (\"a\", \"A\", Value = «false»)] long R () => 1;"),
        ("059", "but 'R' returns 'void'", "[Rule (\"a\", \"A\")] [Rule (\"a\", \"B\", Value = «false»)] void R () { }"),
        ("059", "but 'R' returns 'int?'", "[Rule (\"a\", \"A\", Value = «false»)] int? R () => 1;"),
        ("059", "but 'R' returns 'Grammar.Tokens'", "[Rule (\"a\", \"A\", Value = «false»)] Tokens R () => Tokens.A;"),
        ("057", "the character U+D800 here", "[Rule (\"a\", «\"'\\ud800'\"»)] void R () { }"),

        ("060", "'L' cannot be generic", "[Lex (\"a\")] void «L»<T> () { }"),
        ("061", "'R' cannot be static", "[Rule (\"a\", \"\")] static void «R» () { }"),
        ("062", "must be an ordinary method", "int P { [«Lex (\"a\")»] get => 1; }"),
        ("063", "'L' is called for a pattern and cannot have parameters", "[Lex (\"a\")] void L «(int a)» { }"),
        ("064", "'L' returns 'string' without a Token", "[«Lex (\"a\")»] string L () => \"\";"),
        ("064", "'L' returns 'int?' without a Token", "[«Lex (\"a\")»] int? L () => 1;"),
        ("065", "'R' cannot use ref, out or in", "[Rule (\"a\", \"A\")] void R («ref int a») { }"),
        ("065", "'R' cannot use", "[Rule (\"a\", \"A\")] void R («out int a») { a = 1; }"),
        ("065", "'R' cannot use", "int _a; [Rule (\"a\", \"A\")] «ref int» R () => ref _a;"),
        ("066", "'System.Span<int>' cannot be kept", "[Rule (\"a\", \"A\")] void R («System.Span<int>» a) { }"),
        ("066", "'int*' cannot be kept", "[Rule (\"a\", \"\")] unsafe «int*» R () => null;"),
        ("067", "The type 'Missing' is not known. If another source generator writes it",
            "[Rule (\"a\", \"A\")] void R («Missing» a) { }"),
        ("067", "The type 'Missing'", "[Rule (\"a\", \"A\", Value = false)] «Missing» R () => null!;"),
        ("067", "The type 'Missing'", "[Rule (\"a\", \"A\")] «System.Collections.Generic.List<Missing[]>» R () => null!;"),
    ];

    public static TheoryData<string, string, string> Cases
    {
        get
        {
            TheoryData<string, string, string> data = new TheoryData<string, string, string> ();
            foreach ((string id, string text, string source) in _cases)
            {
                data.Add ("COOKCC" + id, text, source);
            }
            return data;
        }
    }

    private static string File (string source)
    {
        bool whole = source.Contains ("CookCCOption") || source.Contains ("class G") || source.Contains ("class «G");
        return "using CookCC;\n" + (whole ? source : $"[CookCCOption] partial class Grammar\n{{\n    {Enum}\n    {source}\n}}");
    }

    [Theory]
    [MemberData (nameof (Cases))]
    public void Reports (string id, string text, string source)
    {
        string marked = File (source);
        int start = marked.IndexOf ('«');
        int end = marked.IndexOf ('»') - 1;

        GeneratorRun run = new GeneratorRun (("Grammar.cs", marked.Replace ("«", "").Replace ("»", "")));

        Diagnostic message = Assert.Single (run.Result.Diagnostics);
        Assert.Equal (id, message.Id);
        Assert.Contains (text, message.GetMessage ());
        Assert.Equal (DiagnosticSeverity.Error, message.Severity);
        Assert.Equal ("Grammar.cs", message.Location.GetLineSpan ().Path);
        Assert.Equal ((start, end), (message.Location.SourceSpan.Start, message.Location.SourceSpan.End));
        string before = marked[..start];
        Assert.Equal ((before.Count (c => c == '\n'), start - before.LastIndexOf ('\n') - 1),
            (message.Location.GetLineSpan ().StartLinePosition.Line, message.Location.GetLineSpan ().StartLinePosition.Character));
    }

    [Fact]
    public void EveryMessageHasATest ()
    {
        Type messages = typeof (GrammarGenerator).Assembly.GetType ("CookCC.Grammar.Messages")!;
        IEnumerable<string> ids = messages.GetFields (BindingFlags.Static | BindingFlags.Public)
            .Select (f => (string)f.GetValue (null)!).ToList ();

        Assert.NotEmpty (ids);
        // those from 070 on are only in the build step: ValueTypesTest
        Assert.Equal (ids.Where (i => string.CompareOrdinal (i, "COOKCC070") < 0).Order (), _cases.Select (c => "COOKCC" + c.Id).Distinct ().Order ());
    }

    /// <summary>What looks like one of the mistakes and is none.</summary>
    [Theory]
    [InlineData ("int YYGroupText (int other) => other;")]
    [InlineData ("int YYLess<T> () => 1; void YYSetInput (ref string other) { }")]
    [InlineData ("[Lex (\"a\", State = \"YYLine YYParse2 ToString\")] void L () { }")]
    [InlineData ("[Rule (\"a\", \"\")] void R () { } object? YYValue => null; int YYLex () => 0;")]
    [InlineData ("[Rule (\"a\", \"\")] void R () { } object YYValue => 1;")]
    [InlineData ("[Lex (\"a\")] void L () { } [Rule (\"a\", \"\")] void R () { } string YYValue => \"\";")]
    [InlineData ("void YYSetInput (System.IO.StreamReader other) { }")]
    [InlineData ("int YYLine => 1; int YYLineNumber; void YYIsBol () { }")]
    [InlineData ("bool YYParseError (int token) => true; bool YYParseError (string other) => true;")]
    [InlineData ("[Lex (\"a\", Token = null)] void L () { }")]
    [InlineData ("[Lex (\"a\", State = \"\")] void L () { } [Lex (\"a\", State = \"B, B C\")] void M () { }")]
    [InlineData ("[Lex (\"a\")] void L () { } [Lex (\"b\", Token = 'b')] int L (string a = \"\") => 1;", "COOKCC063")]
    [InlineData ("[Rule (\"a\", \"A\")] void R (object a) { } [Rule (\"a\", \"A B\")] void R (object a, object b) { }")]
    [InlineData ("[Rule (\"a\", \"A\", Args = null, Precedence = null)] void R (object a) { }")]
    [InlineData ("[Rule (\"a\", \"A | B A (B\", Args = new[] { 9 })] void R (object a) { }")]
    [InlineData ("[Rule (\"a\", \"\")] void R () { } [Ignore (Tokens.A, Capture = ['b'])] void S () { }")]
    [InlineData ("[Rule (\"a\", \"A\")] int R (int a) => a;")]
    [InlineData ("[Rule (\"a\", \"A\", Value = true)] [Rule (\"a\", \"B\", Value = false)] int R (int a) => a;")]
    [InlineData ("[Rule (\"a\", \"A\", Value = true)] long R () => 1; [Rule (\"a\", \"B\", Value = true)] void S () { }")]
    [InlineData ("[CookCCOption] [Ignore (Inner.A, Capture = new object[] { Inner.B })] partial class G { [CookCCToken] enum Inner { A, B } }")]
    public void Accepts (string source, params string[] expected)
    {
        GeneratorRun run = new GeneratorRun (("Grammar.cs", File (source)));

        Assert.Equal (expected, run.Result.Diagnostics.Select (d => d.Id));
        Assert.DoesNotContain (run.Problems, p => p.Contains ("error CS"));
    }

    /// <summary>The compiler has its own message for these, and ours would only repeat it.</summary>
    [Theory]
    [InlineData ("[Lex (1)] void L () { }")]
    [InlineData ("[Lex] void L () { }")]
    [InlineData ("[Lex (\"a\" + L2)] void L () { }")]
    [InlineData ("[Lex (\"a\", Token = Tokens.C)] string L () => \"\";")]
    [InlineData ("[Rule (\"a\")] void R (object a) { }")]
    [InlineData ("[Rule (\"a\", \"\", Args = \"1\")] void R (object a) { }")]
    [InlineData ("[Rule (\"a\", \"\", Precedence = Tokens.C)] void R () { }")]
    [InlineData ("[Rule (\"a\", \"\", Value = 1)] int R () => 1;")]
    [InlineData ("[Rule (\"a\", \"\", Value = 1)] string R () => \"\";")]
    [InlineData ("[Ignore (Tokens.C)] void R () { }")]
    [InlineData ("[Ignore (Tokens.A, Capture = new object[] { Tokens.C })] void R () { }")]
    [InlineData ("[Ignore (Tokens.A, Captured = new object[] { Tokens.B })] void R () { }")]
    [InlineData ("[Shortcut (\"a\")] void R () { }")]
    [InlineData ("[CookCCOption (TokenClass = typeof (Missing), LexerTable = 1, Start = 2)] partial class G { }")]
    [InlineData ("[CookCCOption (TokenClass =)] partial class G {")]
    public void LeavesToTheCompiler (string source)
    {
        GeneratorRun run = new GeneratorRun (("Grammar.cs", File (source)));

        Assert.Empty (run.Messages);
        Assert.Contains (run.Problems, p => p.Contains ("error CS"));
    }

    [Fact]
    public void ConstantOfAnotherFileIsReportedWhereItIsUsed ()
    {
        GeneratorRun run = new GeneratorRun (
            ("Grammar.cs", "using CookCC;\n[CookCCOption] partial class G\n{\n    [Lex (Patterns.Name)] void L () { }\n}"),
            ("Patterns.cs", "static class Patterns { public const string Name = \"\"; }"));

        Assert.StartsWith ("Grammar.cs(4,11): error COOKCC040", Assert.Single (run.Messages));
    }

    /// <summary>At the enum if its source is at hand, as in an IDE, or else at the class.</summary>
    [Theory]
    [InlineData (false, "Tokens.cs(1,25): error COOKCC026")]
    [InlineData (true, "Grammar.cs(2,2): error COOKCC026")]
    public void EnumOfAnotherProject (bool compiled, string expected)
    {
        GeneratorRun library = new GeneratorRun ("library", [], ("Tokens.cs", "public enum Tokens { A, B = A }"));
        MetadataReference reference = compiled
            ? MetadataReference.CreateFromImage (library.Emit ()) : library.Output.ToMetadataReference ();
        GeneratorRun run = new GeneratorRun ("app", [reference],
            ("Grammar.cs", "using CookCC;\n[CookCCOption (TokenClass = typeof (Tokens))] partial class G { }"));

        Assert.StartsWith (expected, Assert.Single (run.Messages));
    }
}
