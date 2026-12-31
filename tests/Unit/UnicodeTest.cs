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
namespace CookCC.Tests.Unit;

/// <summary>What Unicode support covers and what it does not, as the guide for lexers says it.</summary>
public class UnicodeTest
{
    // Halves of the surrogate pair of U+1F600.
    private const string High = "\ud83d";
    private const string Low = "\ude00";

    /// <summary>Puts what a pattern matches in brackets. The lexer prints the rest as it is.</summary>
    private static string Mark (string pattern, string input, bool noCase = false)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System; using CookCC;
            [CookCCOption]
            public partial class Lexer
            {
                [Lex (@"{{pattern}}", NoCase = {{(noCase ? "true" : "false")}})] void Match () => Console.Write ("[" + YyText () + "]");
            }
            """);

        string output = lexer.Run (new StringReader (input));
        // a surrogate pair is in two parts then
        Assert.Equal (output, lexer.Run (new StringReader (input), 1));
        return output;
    }

    // ---- upper and lower case ----

    [Theory]
    // one character never matches two, or two one
    [InlineData ("ß", "ß ẞ ss SS", "[ß] [ẞ] ss SS")]
    [InlineData ("ss", "ss SS sS ſs ſſ ß ẞ", "[ss] [SS] [sS] [ſs] [ſſ] ß ẞ")]
    [InlineData ("\ufb01", "\ufb01 fi FI", "[\ufb01] fi FI")]
    [InlineData ("fi", "fi FI \ufb01", "[fi] [FI] \ufb01")]
    [InlineData ("stra(ß|ss)e", "Straße STRAẞE STRASSE Strase", "[Straße] [STRAẞE] [STRASSE] Strase")]
    // more than two forms
    [InlineData ("σ", "σ Σ ς s", "[σ] [Σ] [ς] s")]
    [InlineData ("i", "i I \u0130 \u0131 j", "[i] [I] [\u0130] [\u0131] j")]
    // other scripts, and above U+FFFF
    [InlineData (@"\w", "k K \u212a \u017f é", "[k] [K] [\u212a] [\u017f] é")]
    [InlineData ("[[:alpha:]]", "k K \u212a \u017f é", "[k] [K] [\u212a] [\u017f] é")]
    [InlineData ("éж", "éж ÉЖ eж", "[éж] [ÉЖ] eж")]
    [InlineData ("\U00010400", "\U00010400 \U00010428 \U00010401", "[\U00010400] [\U00010428] \U00010401")]
    public void NoCase (string pattern, string input, string expected)
    {
        Assert.Equal (expected, Mark (pattern, input, true));
    }

    [Theory]
    [InlineData ("ß", "ß ẞ ss", "[ß] ẞ ss")]
    [InlineData ("ss", "ss SS ſs", "[ss] SS ſs")]
    [InlineData ("i", "i I \u0130 \u0131", "[i] I \u0130 \u0131")]
    public void Case (string pattern, string input, string expected)
    {
        Assert.Equal (expected, Mark (pattern, input));
    }

    // ---- not supported ----

    /// <summary>A letter with an accent as one character and as two.</summary>
    [Theory]
    [InlineData ("\u00e9", "\u00e9 e\u0301", "[\u00e9] e\u0301")]
    [InlineData ("e\u0301", "\u00e9 e\u0301", "\u00e9 [e\u0301]")]
    [InlineData (".", "\u00e9e\u0301", "[\u00e9][e][\u0301]")]
    public void EquivalentForms (string pattern, string input, string expected)
    {
        Assert.Equal (expected, Mark (pattern, input));
    }

    [Fact]
    public void NormalizedInput ()
    {
        Assert.Equal ("[\u00e9] [\u00e9]", Mark ("\u00e9", "\u00e9 e\u0301".Normalize ()));
    }

    [Fact]
    public void NamedClassesAreAscii ()
    {
        Assert.Equal ("[aZ]é5ж", Mark ("[[:alpha:]]+", "aZé5ж"));
        Assert.Equal ("[aZ]é[5]ж\u212a", Mark (@"\w+", "aZé5ж\u212a"));
    }

    [Fact]
    public void NoProperties ()
    {
        Exception ex = Assert.ThrowsAny<Exception> (() => Mark (@"\p{L}", "a"));

        Assert.Contains (@"error COOKCC120: pattern: \p{L}, Unsupported escape sequence \p.", ex.Message);
    }

    /// <summary>What the guide offers instead of a property.</summary>
    [Fact]
    public void LettersInTheAction ()
    {
        GeneratedLexer lexer = new GeneratedLexer (@"
            using System; using System.Linq; using System.Text; using CookCC;
            [CookCCOption]
            public partial class Lexer
            {
                [Lex (@""([A-Za-z]|[\x80-\u{10ffff}])+"")]
                void Word () => Console.Write (YyText ().EnumerateRunes ().All (Rune.IsLetter) ? ""[letters]"" : ""[other]"");
            }");

        Assert.Equal ("[letters] [letters] [other] [other] [other] 5",
            lexer.Run (new StringReader ("Straße \U00010400ж a😀 a—b e\u0301 5")));
    }

    // ---- UTF-16 ----

    [Theory]
    // a pair is one character, and nothing matches a half of it
    [InlineData (".", "a😀", "[a][😀]")]
    [InlineData ("[^a]", "a😀", "a[😀]")]
    [InlineData (@"\u{1f600}", "😀😁", "[😀]😁")]
    [InlineData ("[😀-😂]{2}", "😀😂😃", "[😀😂]😃")]
    [InlineData (@"[\ud800-\udfff]", "😀", "😀")]
    [InlineData (@"[\ud800-\udbff]", "😀", "😀")]
    [InlineData (@"[\x80-\u{10ffff}]", "\u007f\u0080\uffff\U00010000\U0010ffff", "\u007f[\u0080][\uffff][\U00010000][\U0010ffff]")]
    // most patterns do not match a half without the other one
    [InlineData (@".|\n", "<High>\n<Low>", "<High>[\n]<Low>")]
    [InlineData (".", "a<High>b<Low>c", "[a]<High>[b]<Low>[c]")]
    [InlineData ("[^a]", "<High>b<Low>", "<High>[b]<Low>")]
    [InlineData (@"[\x80-\u{10ffff}]", "<High>é<Low>", "<High>[é]<Low>")]
    [InlineData (@"[\ud800-\udfff]", "<High>b<Low>😀<High>", "[<High>]b[<Low>]😀[<High>]")]
    public void SurrogatePairs (string pattern, string input, string expected)
    {
        // the test runner keeps its data in UTF-8, which has no halves
        string Halves (string text) => text.Replace ("<High>", High).Replace ("<Low>", Low);

        Assert.Equal (Halves (expected), Mark (pattern, Halves (input)));
    }

    [Fact]
    public void LengthsAndPositions ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Position = true)]
            public partial class Lexer
            {
                [Lex (".")]
                void Any () => Console.Write ($"{YyLength ()} {YyColumn ()}-{YyEndColumn ()} {YyOffset ()}-{YyEndOffset ()};");
            }
            """);

        Assert.Equal ("1 1-2 0-1;2 2-4 1-3;1 4-5 3-4;", lexer.Run (new StringReader ("a😀b")));
    }

    /// <summary>YyLess counts chars, so it can leave a half behind.</summary>
    [Fact]
    public void YyLessInAPair ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption]
            public partial class Lexer
            {
                [Lex ("..")] void Two () { Console.Write ("[" + YyText () + "]"); YyLess (1); }
                [Lex (".")] void One () => Console.Write ("(" + YyText () + ")");
            }
            """);

        Assert.Equal ("[😀a]" + Low + "(a)", lexer.Run (new StringReader ("😀a")));
    }

    /// <summary>A decoder has no halves: it replaces what is wrong in the bytes.</summary>
    [Fact]
    public void WrongBytes ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption]
            public partial class Lexer { [Lex (".")] void Any () => Console.Write ("[" + YyText () + "]"); }
            """);

        Assert.Equal ("[a][\ufffd][b]", lexer.Run (new StreamReader (new MemoryStream ([(byte)'a', 0xff, (byte)'b']))));
    }
}
