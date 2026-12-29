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

/// <summary>Where the messages of CookCC are in the C# code.</summary>
public class GrammarMessagesTest : GrammarBuilderTest
{
    private const string Raw = "\"\"\"";

    /// <summary>A bad pattern at the start, in the middle and at the end, in each kind of string.</summary>
    [Theory]
    [InlineData ("\"«{»no}abc\"")]
    [InlineData ("\"abc«{»no}abc\"")]
    [InlineData ("\"abc(«»\"")]
    [InlineData ("\"\\\\.\\\\\\\"\\t«{»no}\"")]
    [InlineData ("\"\\x41\\x041\\x0041\\x00411«{»no}\"")]
    [InlineData ("\"\\x9\\x9 «{»no}\"")]
    [InlineData ("\"\\u00e9\\U00004e2d\\U0001F600«{»no}\"")]
    [InlineData ("\"é中😀«{»no}\"")]
    [InlineData ("\"\\0\\a\\b\\f\\n\\r\\v\\\\\\'«{»no}\"")]
    [InlineData ("\"\\e«{»no}\"")]
    [InlineData ("\"a«\\x7b»no}\"")]
    [InlineData ("\"\\\\\\n\\\\\\\\\\n«{»no}\"")]
    [InlineData ("\"\\ud800x«{»no}\"")]
    [InlineData ("@\"«{»no}\"")]
    [InlineData ("@\"[\"\"]\\\\«{»no}\"")]
    [InlineData ("@\"a\n  b«{»no}\"")]
    [InlineData ("@\"a\r\n  b«{»no}\"")]
    [InlineData ("@\"abc(«»\"")]
    [InlineData (Raw + "\\d\"a\"«{»no}" + Raw)]
    [InlineData (Raw + "abc(«»" + Raw)]
    [InlineData ("\"" + Raw + "\\\"\\\"\\\"b«{»no}\"" + Raw)]
    [InlineData (Raw + "\n    a\n\n      b«{»no}\n    " + Raw)]
    [InlineData (Raw + "\r\n\t\ta\r\n\t\tb«{»no}\r\n\t\t" + Raw)]
    [InlineData (Raw + "\n    a\n    b(«»\n    " + Raw)]
    [InlineData ("\"abc\" + @\"d«{»no}\"")]
    [InlineData ("\"abc\" + \"«{»no}\" + \"def\"")]
    [InlineData ("(\"a\\t\" + (\"abc«{»no}\")) + \"b\"")]
    [InlineData ("Open + \"«{»no}\"")]
    [InlineData ("\"a\" + «Wrong» + \"b\"")]
    [InlineData ("«Wrong»")]
    [InlineData ("pattern: nameof (Open) + «Wrong»")]
    [InlineData ("«$\"a{Wrong}\"»")]
    public void ErrorInAPattern (string pattern)
    {
        (string source, string place) = Unmark ("[CookCCOption] partial class G { const string Open = \"\\x1\"; const string Wrong = \"{no}\";\n"
            + $"[Lex ({pattern})] void L () {{ }} }}");
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, source);

        Assert.Null (tables);
        Assert.StartsWith ($"{place}: error COOKCC120: ", Assert.Single (messages));
    }

    /// <summary>The error in a shortcut is where a pattern uses it, and the shortcut can be defined anywhere.</summary>
    [Fact]
    public void ErrorInAShortcut ()
    {
        (string source, string place) = Unmark (
            "[CookCCOption, Shortcut (\"bad\", \"x{missing}\")] partial class G { [Lex (\"\\ta«{»bad}\")] void L () { } }");
        using TempDirectory temp = new TempDirectory ();

        (_, string[] messages) = Build (temp, source);

        Assert.Equal ([$"{place}: error COOKCC120: unknown name: missing."], messages);
    }

    [Theory]
    [InlineData ("[Rule (\"a\", \"A\")] void R () { } [«Rule (\"a\", \"missing A\")»] void S () { }",
        "COOKCC121: Missing production for non-terminal missing.")]
    [InlineData ("[«Rule (\"a\", \"A #\")»] void R () { }", "COOKCC121: Unexpected character: #.")]
    [InlineData ("[«Rule (\"a\", \"A\\n'ab'\")»] void R () { }", "COOKCC121: Unexpected character: '.")]
    public void ErrorInARule (string rules, string message)
    {
        (string source, string place) = Unmark (
            "[CookCCOption] partial class G {\n[CookCCToken] enum T { A = 256 }\n" + rules + " }");
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, source);

        Assert.Null (tables);
        Assert.Equal ([$"{place}: error {message}"], messages);
    }

    /// <summary>All of them, on one line each, with every place that a conflict names.</summary>
    [Fact]
    public void Warnings ()
    {
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, """
            [CookCCOption]
            partial class Ünïx中
            {
                [CookCCToken] enum T { A, [TokenGroup] MINUS, B }
                [Lex ("[a-z]+", Token = T.A)] void Word () { }
                [Lex ("abc", Token = T.MINUS)] void Never () { }
                [Rule ("e", "e '+' e")] void Add () { }
                [Rule ("e",
                    "A")] void Leaf () { }
            }
            """);

        Assert.NotNull (tables);
        Assert.Equal (
        [
            "Grammar.cs(3,15,3,20): warning COOKCC101: The following states do not have patterns that cover all character sets: [INITIAL]",
            "Grammar.cs(3,15,3,20): warning COOKCC107: The following states have no <<EOF>> rule: [INITIAL]",
            "Grammar.cs(7,6,7,34): warning COOKCC104: Following patterns can never be matched: <INITIAL>abc",
            "Grammar.cs(3,15,3,20): warning COOKCC112: Following terminals are specified but not used: MINUS B",
            "Grammar.cs(8,6,8,27): warning COOKCC110: shift/reduce conflict on '+', resolved as a shift; "
                + "shift:  e : e . '+' e  (Grammar.cs(8,6)); reduce: e : e '+' e .  (Grammar.cs(8,6)); "
                + "example with two meanings: e '+' e . '+' e; shift:  e '+' [e: e . '+' e]; reduce: [e: e '+' e .] '+' e; "
                + "hint: declare the precedence and associativity of '+'",
        ], messages);
    }

    /// <summary>The error is the only message; CookCC has a warning for the same thing.</summary>
    [Fact]
    public void EndlessSymbolHasOneMessage ()
    {
        using TempDirectory temp = new TempDirectory ();

        (XtxFile? tables, string[] messages) = Build (temp, """
            [CookCCOption] partial class G {
            [Rule ("s", "'s' | x")] void S () { }
            [Rule ("x", "'(' x ')'")] void X () { } }
            """);

        Assert.Null (tables);
        Assert.StartsWith ("Grammar.cs(4,", Assert.Single (messages));
        Assert.Contains ("error COOKCC073: ", messages[0]);
    }

    [Fact]
    public void ReduceReduceConflictNamesBothRules ()
    {
        using TempDirectory temp = new TempDirectory ();

        (_, string[] messages) = Build (temp, """
            [CookCCOption] partial class G {
                [CookCCToken] enum T { A = 256 }
                [Rule ("s", "x | y")] void S () { }
                [Rule ("x", "A")] void X () { }
                [Rule ("y", "A")] void Y () { }
            }
            """);

        string message = Assert.Single (messages);
        Assert.StartsWith ("Grammar.cs(6,6,6,21): warning COOKCC111: ", message);
        Assert.Contains ("x : A .  (Grammar.cs(5,6))", message);
        Assert.Contains ("y : A .  (Grammar.cs(6,6))", message);
    }
}
