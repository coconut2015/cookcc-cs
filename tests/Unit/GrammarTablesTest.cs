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
using CookCC.Grammar;
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>What the tables of CookCC say about a grammar, so that they have what the attributes mean.</summary>
public class GrammarTablesTest : GrammarBuilderTest
{
    /// <summary>Whether "e A e" is without a conflict, which needs a precedence of A.</summary>
    [Theory]
    [InlineData ("[TokenGroup] A, [TokenGroup] N", false)]
    [InlineData ("[TokenGroup (TokenType.NonAssoc)] A, N", false)]
    [InlineData ("[TokenGroup (TokenType.Left)] A, N", false)]
    [InlineData ("[TokenGroup (TokenType.Right)] A, N", false)]
    [InlineData ("N, [TokenGroup] A", false)]
    [InlineData ("A, N", true)]
    [InlineData ("A, [TokenGroup] N", true)]
    public void EachTokenGroupStartsAPrecedence (string tokens, bool conflict)
    {
        using TempDirectory temp = new TempDirectory ();
        int number = 255;

        (XtxFile? tables, string[] messages) = Build (temp, "[CookCCOption] partial class G { [Lex (\".|\\n\")] [Lex (\"<<EOF>>\", Token = \"$\")] void L () { } [CookCCToken] enum T { "
            + tokens + " } [Rule (\"e\", \"e A e\")] void E () { } [Rule (\"e\", \"N\")] void Leaf () { } }");

        Assert.Equal (conflict ? 1 : 0, tables!.Parser!.Stats["shiftreduce"]);
        Assert.Equal (conflict ? 1 : 0, messages.Length);
        // the group that is added takes no number
        string[] order = tokens.IndexOf ('A') < tokens.LastIndexOf ('N') && !tokens.StartsWith ('N') ? ["A", "N"] : ["N", "A"];
        Assert.Equal (order.Select (t => (t, ++number)), tables.Tokens.Select (t => (t.Key, t.Value)));
    }

    /// <summary>With nonassoc, "e A e A e" is an error; without its group, CookCC would shift.</summary>
    [Fact]
    public void FirstTokenGroupIsNonAssoc ()
    {
        static XtxParser Parser (string type) => Tables ("[CookCCOption (ParserTable = \"ecs\")] partial class G { [CookCCToken] enum T { [TokenGroup ("
            + type + ")] A = 256, [TokenGroup] N } [Rule (\"e\", \"e A e\")] void E () { } [Rule (\"e\", \"N\")] void Leaf () { } }").Parser!;

        int[] actions = [.. new[] { "", "TokenType.Left", "TokenType.Right" }.Select (type =>
        {
            XtxParser parser = Parser (type);
            int production = parser.Rules.Single (r => r.Id == "r0").Value;
            int[] next = parser.Arrays["next"].Values;
            int columns = parser.Arrays["next"].Columns;
            // the state after "e A e" is the one that reduces it at the end of the input
            int state = Enumerable.Range (0, next.Length / columns)
                .Single (s => Enumerable.Range (0, columns).Any (c => next[s * columns + c] == -production)
                    && next[s * columns + parser.Arrays["ecs"].Values[0]] == -production);
            return next[state * columns + parser.Arrays["ecs"].Values[256]] switch { 0 => 0, < 0 => -1, _ => 1 };
        })];

        Assert.Equal ([0, -1, 1], actions);
    }

    [Theory]
    [InlineData (": ulong", "0xffffffffffffffff, B = 0, C = 43")]
    [InlineData (": long", "-1, B = long.MinValue, C = 256")]
    [InlineData (": byte", "1, B = 0, C = 255")]
    public void TheValuesOfTheTokensDoNotMatterForConstants (string type, string values)
    {
        XtxFile tables = Tables ("[CookCCOption] partial class G { [CookCCToken] enum T " + type + " { A = " + values
            + " } [Lex (\"a\")] T L () => T.A; [Rule (\"s\", \"A B '+' C\")] void S () { } }");

        Assert.Equal (["A=256", "B=257", "C=258"], tables.Tokens.Select (t => $"{t.Key}={t.Value}"));
        Assert.Equal ([256, 257, '+', 258], tables.Parser!.Rules.Single (r => r.Id == "r0").Symbols);
    }

    /// <summary>A lexer or a parser alone passes its tokens to or from the code of the user as numbers.</summary>
    [Theory]
    [InlineData ("[Lex (\"a\", Token = T.A)] void L () { }", "YyLex () of a lexer without a parser")]
    [InlineData ("[Rule (\"s\", \"A\")] void S () { }", "YyLex () of a parser without a lexer")]
    public void TokenValuesOfALexerOrAParserAlone (string member, string reason)
    {
        (string source, string place) = Unmark ("[CookCCOption] partial class G { [CookCCToken] enum T { «A» } " + member + " }");
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, source);

        Assert.Null (tables);
        Assert.StartsWith ($"{place}: error COOKCC032: {reason} gives tokens as numbers", Assert.Single (messages));
        Assert.False (Directory.Exists (Path.Combine (temp.Path, "out")));
        Tables (source.Replace ("{ A }", "{ A = 256 }"));
    }

    /// <summary>Each character in a pattern has to come through XML as itself.</summary>
    [Theory]
    [InlineData ("\\t", "\\\\t")]
    [InlineData ("\\\\\\t", "\\\\t")]
    [InlineData ("[\\r\\n]", "[\\\\r\\\\n]")]
    [InlineData ("\\\"\\r\\\\\\n\\\"", "\\\\r\\\\n")]
    [InlineData (" a ", "\\\\x20a\\\\x20")]
    [InlineData ("\\x1\\x1f\\x7f", "\\\\x01\\\\x1f\\\\x7f")]
    [InlineData ("\\x1" + "1", "\\\\x11")]
    [InlineData ("\\u00011", "\\\\x01[1]")]
    [InlineData ("\\u0085\\u2028\\ufffe\\uffff", "\\\\u0085\\\\u2028\\\\ufffe\\\\uffff")]
    [InlineData ("\\ud83d", "\\\\ud83d")]
    [InlineData ("\\ude00\\ud83d", "\\\\ude00\\\\ud83d")]
    [InlineData ("😀", "\\\\ud83d\\\\ude00")]
    [InlineData ("\\\\😀", "\\\\u{1F600}")]
    [InlineData ("[😀-😎é中]", "[\\\\u{1F600}-\\\\u{1F60E}\\\\u00e9\\\\u4e2d]")]
    [InlineData ("\\\"]]>&<![CDATA[&lt;\\\"", "[\\\\]][\\\\]][>][&][<][!][\\\\[]CDATA[\\\\[][&]lt;")]
    public void CharactersOfAPattern (string pattern, string same)
    {
        Assert.Equal (Arrays (pattern), Arrays (same));

        static IEnumerable<string> Arrays (string pattern) => Tables (Lexer ($"\"{pattern}\"")).Lexer!.Arrays
            .Select (a => a.Key + " " + string.Join (" ", a.Value.Values));
    }

    [Theory]
    [InlineData ("'\\n'", '\n')]
    [InlineData ("'\\t'", '\t')]
    [InlineData ("'\\\\\\n'", '\n')]
    [InlineData ("'\\\\n'", '\n')]
    [InlineData ("'\\u0002'", '\u0002')]
    [InlineData ("'\\\\\\u001f'", '\u001f')]
    [InlineData ("' '", ' ')]
    [InlineData ("'<'", '<')]
    [InlineData ("'&'", '&')]
    [InlineData ("'\\\"'", '"')]
    [InlineData ("'\\\\''", '\'')]
    [InlineData ("'\\\\\\\\'", '\\')]
    [InlineData ("'é'", 'é')]
    public void CharacterTokensOfARule (string rhs, char character)
    {
        XtxFile tables = Tables ("[CookCCOption] partial class G { [Rule (\"s\", \"" + rhs + "\\n\\t" + rhs + "\")] void S () { } }");

        Assert.Equal ([character, character], tables.Parser!.Rules.Single (r => r.Id == "r0").Symbols);
    }

    [Fact]
    public void IgnoredTokens ()
    {
        XtxParser parser = Tables ("""
            [CookCCOption, Ignore (' ', '\n', '\'', '&', T.A)] partial class G {
                [CookCCToken] enum T { A = 256, B, C }
                [Rule ("s", "C"), Ignore ('é', Capture = new object[] { T.B, T.A })] void S () { }
            }
            """).Parser!;

        Assert.True (parser.Ignore);
        Assert.True (parser.Capture);
        // all ignored tokens are in one class and all captured ones in another
        int[] classes = parser.Arrays["ecs"].Values;
        Assert.Single (new[] { classes[' '], classes['\n'], classes['\''], classes['&'], classes['é'] }.Distinct ());
        Assert.Equal (classes[256], classes[257]);
        Assert.NotEqual (classes[' '], classes[256]);
        Assert.NotEqual (classes[256], classes[258]);
    }

    [Fact]
    public void NamesOfTokens ()
    {
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, """
            [CookCCOption] partial class G {
                [CookCCToken] enum T { [TokenName ("a \"q\" \\ \\n é中😀 <&> ]]>")] A = 256 }
                [Rule ("s", "A")] void S () { }
            }
            """);

        Assert.True (tables != null, string.Join ("\n", messages));
        Assert.Contains ("readable=\"a &quot;q&quot; \\ \\n é中😀 &lt;&amp;&gt; ]]&gt;\"",
            File.ReadAllText (Path.Combine (temp.Path, "out", "grammar.xtx")));
    }

    /// <summary>What CookCC only writes for a lexer of UTF-16 text.</summary>
    [Fact]
    public void UnicodeLexer ()
    {
        XtxLexer lexer = Tables (Lexer ("\"a+/😀\"", "\"é/[b-c]+\"", "\"<(?<name>[^>]{2})>\"", "\"x+/x*y\"")).Lexer!;

        Assert.True (lexer.Unicode);
        Assert.True (lexer.Position);
        Assert.Equal (["default", "surrogate", "eof"], lexer.Cases.Where (c => c.Internal != null).Select (c => c.Internal));
        // the number of characters, each of which can be two chars
        Assert.Equal (new XtxTrail (true, 2, false), Case (0).Trail);
        Assert.Equal (new XtxTrail (false, 1, false), Case (1).Trail);
        XtxGroup group = Assert.Single (Case (2).Groups);
        Assert.Equal ("name", group.Name);
        Assert.Equal ((1, false, false), (group.Start.Offset, group.Start.FromEnd, group.Start.WholeChars));
        Assert.Equal ((1, true, false), (group.End.Offset, group.End.FromEnd, group.End.WholeChars));
        Assert.NotEmpty (Case (3).TrailSplit!.Head);
        Assert.NotEmpty (Case (3).TrailSplit!.Tail);

        XtxCase Case (int pattern) => lexer.Cases.Single (c => c.Id == "l" + pattern);
    }

    /// <summary>The length counts characters where some of them are one char and some are two.</summary>
    [Fact]
    public void UnicodeLexerCountsWholeCharacters ()
    {
        XtxLexer lexer = Tables (Lexer ("\"a+/[b😀]\"", "\"<(?<name>.)(?<rest>z+)>\"")).Lexer!;

        Assert.Equal (new XtxTrail (true, 1, true), lexer.Cases.Single (c => c.Id == "l0").Trail);
        XtxGroup group = lexer.Cases.Single (c => c.Id == "l1").Groups.Single (g => g.Name == "rest");
        Assert.True (group.Start.WholeChars);
    }

    [Theory]
    [InlineData ("compressed", "compressed")]
    [InlineData ("ecs", "ecs")]
    [InlineData ("full", "ecs")]
    public void Options (string lexerTable, string parserTable)
    {
        XtxFile tables = Tables ($"[CookCCOption (LexerTable = \"{lexerTable}\", ParserTable = \"{parserTable}\", LineMode = true, "
            + "Bol = true, Start = \"t\")] partial class G { [Lex (\"^a\", State = \"INITIAL, B\")] [Lex (\"A\", NoCase = true, State = \"C\")] "
            + "void L () { } [Rule (\"s\", \"'a'\")] void S () { } [Rule (\"t\", \"s\")] void T () { } }");

        // "full" is no faster for Unicode, so it means "ecs"
        Assert.Equal (lexerTable == "full" ? "ecs" : lexerTable, tables.Lexer!.Table);
        Assert.Equal (parserTable, tables.Parser!.Table);
        Assert.True (tables.Lexer.LineMode);
        Assert.True (tables.Lexer.Bol);
        Assert.True (tables.Lexer.BolStates);
        Assert.False (tables.Lexer.Position);
        Assert.Equal (["INITIAL", "B", "C"], tables.Lexer.States.Keys);
        Assert.False (tables.Lexer.Eob);
    }

    [Fact]
    public void WarnsAboutBackup ()
    {
        using TempDirectory temp = new TempDirectory ();

        (_, string[] messages) = Build (temp, "[CookCCOption (WarnBackup = true)] partial class G { [Lex (\"abc|a|.|\\n\")] void L () { } }");

        Assert.Contains (messages, m => m.StartsWith ("Grammar.cs(2,") && m.Contains ("warning COOKCC106: "));
    }
}
