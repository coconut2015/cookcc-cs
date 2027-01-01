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

/// <summary>Files that CookCC would not write, or only a later version of it.</summary>
public class XtxReaderTest
{
    private const string Lexer = """
        <lexer table="ecs" unicode="true" eob="false" backup="false" bol="false" bolstates="false" linemode="false" yywrap="false" position="false">
        <stats states="1"/><state name="INITIAL" begin="0"/>
        <case value="1" id="l0" newline="false"><trail from="end" length="1" wholechars="true"/></case>
        <case value="2" internal="eof" newline="false"/>
        <array name="accept" size="2" min="0" max="1">0 1</array>
        <array name="ecs" size="2" min="0" max="1">0 1</array>
        <array name="next" size="4" min="0" max="1" rows="2" columns="2">0 1
        0 0</array></lexer>
        """;

    private const string Parser = """
        <parser table="ecs" recovery="true" parseerror="true" ignore="false" capture="false">
        <stats states="1"/><symbol value="256" name="A"/>
        <rule value="2" id="r0" lhs="s" symbol="258" length="1" symbols="256"/>
        <array name="ecs" size="1" min="0" max="0">0</array><array name="reverse" size="1" min="0" max="0">0</array>
        <array name="rules" size="1" min="0" max="0">0</array><array name="lhs" size="1" min="0" max="0">0</array>
        <array name="next" size="1" min="-2" max="-2" rows="1" columns="1">-2</array></parser>
        """;

    private const string Good = "<xtx version=\"1\" generator=\"1.0\"><messages/><token name=\"A\" value=\"256\"/>" + Lexer + Parser + "</xtx>";

    private static XtxFile Read (string text)
    {
        using TempDirectory temp = new TempDirectory ();
        return XtxReader.Read (temp.Write ("grammar.xtx", text));
    }

    [Fact]
    public void GoodFile ()
    {
        XtxFile tables = Read (Good);

        Assert.Equal (256, tables.Tokens["A"]);
        Assert.Equal ([0, 1, 0, 0], tables.Lexer!.Arrays["next"].Values);
        Assert.Equal (new XtxTrail (true, 1, true), tables.Lexer.Cases[0].Trail);
        Assert.Equal ([256], tables.Parser!.Rules[0].Symbols);
        Assert.Equal (-2, Assert.Single (tables.Parser.Arrays["next"].Values));
    }

    [Theory]
    [InlineData ("", "cannot read the tables")]
    [InlineData ("CookCC version 1.0", "cannot read the tables")]
    [InlineData ("<xtx version=\"1\"><messages/><lexer table=\"ecs\"", "cannot read the tables")]
    [InlineData ("<!DOCTYPE xtx SYSTEM \"http://localhost/xtx.dtd\"><xtx version=\"1\"><messages/></xtx>", "cannot read the tables")]
    [InlineData ("<html/>", "expected <xtx>")]
    [InlineData ("<xtx/>", "no attribute \"version\"")]
    [InlineData ("<xtx version=\"one\"/>", "\"one\" is not a number")]
    [InlineData ("<xtx version=\"2\"><new/></xtx>", "has version 2 of CookCC's tables, and this cookcc-cs reads version 1: use a newer cookcc-cs")]
    [InlineData ("<xtx version=\"0\"/>", "use a newer CookCC")]
    [InlineData ("<xtx version=\"1\"/>", "no <messages>")]
    [InlineData ("<xtx version=\"1\"><messages/><messages/></xtx>", "<messages>: not expected here")]
    [InlineData ("<xtx version=\"1\"><messages><note/></messages></xtx>", "<note>: not expected here")]
    [InlineData ("<xtx version=\"1\"><messages><error type=\"a\"/></messages></xtx>", "no attribute \"section\"")]
    public void NotATableFile (string text, string message)
    {
        ToolException ex = Assert.Throws<ToolException> (() => Read (text));

        Assert.Equal (ToolException.CookCCFailed, ex.Id);
        Assert.Contains (message, ex.Message);
    }

    [Theory]
    [InlineData ("</xtx>", "", "cannot read the tables")]
    [InlineData ("<token name=\"A\" value=\"256\"/>", "<token name=\"A\" value=\"256\"/><token name=\"A\" value=\"257\"/>", "\"A\" is there twice")]
    [InlineData ("value=\"256\"/><lexer", "value=\"99999999999\"/><lexer", "\"99999999999\" is not a number")]
    [InlineData ("size=\"4\"", "size=\"5\"", "size is 5, but there are 4 numbers")]
    [InlineData ("columns=\"2\"", "columns=\"3\"", "2 rows of 3 are not 4 numbers")]
    [InlineData (" rows=\"2\"", "", "0 rows of 2 are not 4 numbers")]
    [InlineData ("max=\"1\">0 1</array>\n<array name=\"next\"", "max=\"1\">0 2</array>\n<array name=\"next\"", "2 is not between 0 and 1")]
    [InlineData ("0 0</array></lexer>", "0 x</array></lexer>", "\"x\" is not a number")]
    [InlineData ("name=\"next\" size=\"4\"", "name=\"ecs\" size=\"4\"", "\"ecs\" is there twice")]
    [InlineData ("name=\"next\" size=\"4\"", "name=\"other\" size=\"4\"", "no array \"next\"")]
    [InlineData ("name=\"reverse\"", "name=\"other\"", "no array \"reverse\"")]
    [InlineData ("lexer table=\"ecs\"", "lexer table=\"small\"", "unknown table \"small\"")]
    [InlineData ("lexer table=\"ecs\"", "lexer table=\"full\"", "unknown table \"full\"")]
    [InlineData ("lexer table=\"ecs\"", "lexer table=\"compressed\"", "no array \"base\"")]
    [InlineData ("lexer table=\"ecs\"", "lexer table=\"small\"", "which is not a mistake in the grammar: ")]
    [InlineData ("parser table=\"ecs\"", "parser table=\"full\"", "unknown table \"full\"")]
    [InlineData ("eob=\"false\"", "eob=\"true\"", "no array \"nul\"")]
    [InlineData ("unicode=\"true\"", "unicode=\"yes\"", "unicode is \"yes\", not \"true\" or \"false\"")]
    [InlineData ("from=\"end\"", "from=\"middle\"", "from is \"middle\"")]
    [InlineData ("length=\"1\" symbols=\"256\"", "length=\"2\" symbols=\"256\"", "length is 2, but there are 1 symbols")]
    [InlineData ("<stats states=\"1\"/><state ", "<state ", "no <stats>")]
    [InlineData ("<stats states=\"1\"/><symbol", "<symbol", "no <stats>")]
    [InlineData ("<trail from", "<extra/><trail from", "<extra>: not expected here")]
    [InlineData ("<trail from=\"end\" length=\"1\" wholechars=\"true\"/>", "<trailsplit><head>0</head></trailsplit>", "no <tail>")]
    [InlineData ("<trail from=\"end\" length=\"1\" wholechars=\"true\"/>",
        "<group name=\"g\"><start offset=\"0\" from=\"start\" wholechars=\"true\"><scan chars=\"1\" skip=\"0\" wholechars=\"true\"/></start><end/></group>",
        "chars needs pairs")]
    public void WrongTables (string part, string wrong, string message)
    {
        string good = Good.ReplaceLineEndings ("\n");
        Assert.Contains (part, good);
        int at = good.IndexOf (part, StringComparison.Ordinal);

        ToolException ex = Assert.Throws<ToolException> (() => Read (good[..at] + wrong + good[(at + part.Length)..]));

        Assert.Equal (ToolException.CookCCFailed, ex.Id);
        Assert.Contains (message, ex.Message);
    }

    [Fact]
    public void MissingFile ()
    {
        Assert.Contains ("cannot read the tables", Assert.Throws<ToolException> (() => XtxReader.Read ("no such.xtx")).Message);
    }

    /// <summary>The tables for the state after a rule changed without a new version, so they have to look like the new ones.</summary>
    [Theory]
    [InlineData ("0 2", true)]
    [InlineData ("0 3", false)]
    [InlineData ("", false)]
    [InlineData ("0", false)]
    [InlineData ("0 0 0", false)]
    [InlineData (null, false)]
    [InlineData ("", false, "")]
    public void ParserTablesOfAnOlderCookCC (string? states, bool good, string count = " nonterminals=\"2\"")
    {
        int size = states?.Split (' ', StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
        string array = states == null ? "" : $"<array name=\"gotodefault\" size=\"{size}\" min=\"0\" max=\"3\">{states}</array>";
        string text = Good.Replace ("parser table=\"ecs\"", "parser table=\"compressed\"")
            .Replace ("<stats states=\"1\"/><symbol", $"<stats states=\"3\"{count}/><symbol")
            .Replace ("</parser>", "<array name=\"base\" size=\"1\" min=\"0\" max=\"0\">0</array>"
                + "<array name=\"check\" size=\"1\" min=\"0\" max=\"0\">0</array>" + array + "</parser>");
        if (good)
        {
            Assert.Equal ("compressed", Read (text).Parser!.Table);
            return;
        }

        ToolException ex = Assert.Throws<ToolException> (() => Read (text));

        Assert.Equal (ToolException.CookCCFailed, ex.Id);
        Assert.EndsWith ("has the parser tables of an older CookCC: use a newer CookCC", ex.Message);
    }

    // ---- files that do not fit the grammar, and messages ----

    private static (GrammarResult Grammar, MessageMapper Mapper) Grammar (TempDirectory temp)
    {
        string source = temp.Write ("Grammar.cs", "using CookCC;\n[CookCCOption]\npartial class G\n{\n[CookCCToken] enum T { A }\n"
            + "[Lex (\"a\\tb\")] void L () { }\n[Rule (\"s\", \"A\")] void S () { }\n}");
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            ["source=" + source, .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        Microsoft.CodeAnalysis.CSharp.CSharpCompilation compilation = GrammarReader.Compile (ProjectInput.Read (response));
        GrammarResult grammar = ClassReader.Read (GrammarReader.FindGrammars (compilation).Single (), default);
        return (grammar, new MessageMapper (compilation, grammar, XccWriter.Write (grammar.Model!).Lines));
    }

    [Theory]
    [InlineData ("A", "A", null)]
    [InlineData ("<token name=\"A\" value=\"256\"/>", "", "no token A")]
    [InlineData ("name=\"INITIAL\"", "name=\"OTHER\"", "no lexer state INITIAL")]
    [InlineData ("id=\"l0\"", "id=\"l1\"", "nothing for the id l0")]
    [InlineData ("id=\"l0\"", "", "nothing for the id l0")]
    [InlineData ("id=\"r0\"", "internal=\"*\"", "nothing for the id r0")]
    [InlineData ("<case value=\"2\" internal=\"eof\"", "<case value=\"2\" id=\"l7\"", "an unknown id l7")]
    [InlineData ("<case value=\"2\" internal=\"eof\"", "<case value=\"2\"", "an unknown id (none)")]
    [InlineData (Parser, "", "there is a lexer or a parser in only one of them")]
    public void TablesOfAnotherGrammar (string part, string other, string? message)
    {
        using TempDirectory temp = new TempDirectory ();
        Assert.Contains (part, Good);

        Assert.Equal (message, GrammarBuilder.FindMismatch (Grammar (temp).Grammar.Model!, Read (Good.Replace (part, other))));
    }

    [Theory]
    [InlineData ("<warning section=\"lexer\" type=\"later\">New.</warning>", "(3,15,3,16): warning COOKCC119: New.")]
    [InlineData ("<error section=\"lexer\" type=\"later\">Error: New.</error>", "(3,15,3,16): error COOKCC129: New.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" id=\"l9\" offset=\"0\">Bad.</error>", "(3,15,3,16): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" id=\"l0\">Bad.</error>", "(6,2,6,14): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" id=\"l0\" offset=\"2\">Bad.</error>", "(6,9,6,11): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" id=\"l0\" offset=\"99\">Bad.</error>", "(6,12,6,12): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" id=\"l0\" offset=\"-1\">Bad.</error>", "(6,7,6,13): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"lexer\" type=\"pattern\" line=\"9\" offset=\"0\">Error on line 9: Bad.</error>", "(6,8,6,9): error COOKCC120: Bad.")]
    [InlineData ("<error section=\"parser\" type=\"grammar\" line=\"4\">Error on line 4: Bad token.</error>", "(5,24,5,25): error COOKCC122: Bad token.")]
    [InlineData ("<error section=\"parser\" type=\"grammar\" line=\"999\">Error on line 999: Bad (line 999).</error>", "(3,15,3,16): error COOKCC122: Bad (line 999).")]
    [InlineData ("<error section=\"input\" type=\"input\" line=\"1\">grammar.xcc:1: Bad.</error>", "(3,15,3,16): error COOKCC123: grammar.xcc:1: Bad.")]
    [InlineData ("<error section=\"internal\" type=\"internal\">java.lang.Error: x\n\tat y</error>",
        "(3,15,3,16): error COOKCC124: internal error of CookCC: java.lang.Error: x; at y")]
    [InlineData ("<warning section=\"parser\" type=\"shift-reduce\" id=\"r0\">a: \n\n\tx (line 9)\n\ty (line 16)</warning>",
        "(7,2,7,17): warning COOKCC110: a: x (Grammar.cs(6,2)); y (Grammar.cs(7,2))")]
    public void PlacesOfMessages (string element, string expected)
    {
        using TempDirectory temp = new TempDirectory ();
        XtxMessage message = Assert.Single (Read ("<xtx version=\"1\"><messages>" + element + "</messages></xtx>").Messages);

        Assert.Equal (Path.Combine (temp.Path, "Grammar.cs") + expected, Grammar (temp).Mapper.Map (message).ToString ());
    }
}
