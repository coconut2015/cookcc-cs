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
using System.Text;

namespace CookCC.Tests.Unit;

/// <summary>How a parser goes on after a syntax error. Most cases are the same as in the ErrorRecoveryTest of CookCC.</summary>
public class ErrorRecoveryTest
{
    private static readonly string[] _allOptions = ["", "Position = true", "ParserTable = \"ecs\"", "ParserTable = \"ecs\", Position = true"];

    /// <summary>Builds a parser whose tokens are the characters of the input.</summary>
    /// <param name="options">the options of the grammar.</param>
    /// <param name="rules">the left side, the right side and the text to print, or null for a rule that prints nothing.</param>
    private static GeneratedLexer Parser (string options, params (string Left, string Right, string? Text)[] rules)
    {
        return ParserWith ("", options, rules);
    }

    private static GeneratedLexer ParserWith (string attributes, string options, params (string Left, string Right, string? Text)[] rules)
    {
        string methods = string.Concat (rules.Select ((r, i) =>
            $"[Rule (\"{r.Left}\", \"{r.Right}\")] void R{i} () {{ {(r.Text == null ? "" : $"Add ($\"{r.Text}\");")} }}\n"));
        return new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption ({{options}})]
            {{attributes}}
            public partial class Lexer
            {
                private int _count;
                [Lex ("!", Token = "error")] void Bad () { }
                [Lex (".")] int Character () => YyText ()[0];
                [Lex ("<<EOF>>", Token = "$")] void End () { }
                {{methods}}
                void Add (string text)
                {
                    // instead of a test that never ends
                    if (++_count > 100) throw new InvalidOperationException ("for ever");
                    Console.Write (text + "|");
                }
                bool YyParseError (int token)
                {
                    Add ("error " + (token == 0 ? "$" : token == 1 ? "ERROR TOKEN" : ((char)token).ToString ()));
                    if (Drop) YyPopLookahead ();
                    return false;
                }
                public static bool Drop { get; set; }
                string Clear () { YyClearError (); return ""; }
                string Pop () { YyPopLookahead (); return ""; }
                public static void Run (Lexer parser, System.IO.TextReader input)
                {
                    parser.SetInput (input);
                    Console.Write (parser.YyParse ());
                }
            }
            """);
    }

    private static void Check (GeneratedLexer parser, string input, string expected)
    {
        Assert.Equal (input + ": " + expected, input + ": " + parser.Run (new StringReader (input)));
    }

    /// <summary>A rule with only error, which leaves the token that caused it. It is skipped the second time.</summary>
    [Fact]
    public void ErrorOnly ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("s", "'a' 'b'", "ab"), ("s", "error", "bad"));
            Check (parser, "ab", "ab|0");
            Check (parser, "b", "error b|bad|error b|bad|0");
            Check (parser, "bb", "error b|bad|error b|bad|error b|bad|error b|bad|0");
            Check (parser, "a", "error $|bad|0");
            Check (parser, "", "error $|bad|0");
        }
    }

    /// <summary>The end of the input cannot be skipped.</summary>
    [Fact]
    public void EndOfInput ()
    {
        GeneratedLexer parser = Parser ("", ("prog", "a b", "prog"), ("a", "'x'", "x"), ("a", "error", "bad"), ("b", "'y'", "y"));
        Check (parser, "xy", "x|y|prog|0");
        Check (parser, "zy", "error z|bad|error z|bad|y|prog|0");
        Check (parser, "", "error $|bad|error $|1");
        Check (parser, "xx", "error x|bad|error x|bad|error $|bad|error $|1");
    }

    /// <summary>After a rule with error, the next rule can recover at the same token.</summary>
    [Fact]
    public void NextRule ()
    {
        (string, string, string?)[] rules = [("prog", "a b", "prog"), ("a", "'1'", "1"), ("a", "error", "bad a"), ("b", "'2'", "2")];
        GeneratedLexer parser = Parser ("", [.. rules, ("b", "error 'x'", "bad b")]);
        Check (parser, "12", "1|2|prog|0");
        Check (parser, "x", "error x|bad a|error x|bad b|prog|0");
        Check (parser, "yx", "error y|bad a|error y|bad b|prog|0");
        Check (parser, "", "error $|bad a|error $|1");
        parser = Parser ("", [.. rules, ("b", "error", "bad b")]);
        Check (parser, "", "error $|bad a|error $|bad b|prog|0");
    }

    /// <summary>The list is on the right, so the number of states grows with each error, but not for ever.</summary>
    [Fact]
    public void RightList ()
    {
        GeneratedLexer parser = Parser ("", ("list", "item list", null), ("list", "item '.'", "end"), ("item", "'a'", "a"), ("item", "error", "bad"));
        Check (parser, "aa.", "a|a|end|0");
        Check (parser, "b.", "error b|bad|error b|bad|error b|bad|end|0");
        Check (parser, "", "error $|bad|error $|bad|error $|1");
    }

    /// <summary>A token that is skipped belongs to the error.</summary>
    [Fact]
    public void Position ()
    {
        GeneratedLexer parser = Parser ("Position = true", ("s", "'a' 'b'", null), ("s", "error", "{YyGetColumn (0)}-{YyGetEndColumn (0)}"));
        Check (parser, "b", "error b|1-1|error b|1-2|0");
    }

    /// <summary>A list that goes on after each error.</summary>
    [Fact]
    public void List ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("list", "", null), ("list", "list item", null), ("item", "'a' ';'", "a"), ("item", "error", "bad"));
            Check (parser, "a;a;", "a|a|0");
            // the error is at the 'a' that can start the next item, so it is kept
            Check (parser, "aa;", "error a|bad|a|0");
            Check (parser, ";a;", "error ;|bad|error ;|bad|a|0");
            Check (parser, "a;b", "error b|a|bad|error b|bad|0");
        }
    }

    /// <summary>The same token can be an error again in a rule further out. It is another place, so the token is kept.</summary>
    [Fact]
    public void OuterRule ()
    {
        GeneratedLexer parser = Parser ("", ("s", "'[' e ']'", "list"), ("s", "error 'x'", "outer"), ("e", "'n' 'm'", "nm"), ("e", "'n' error", "inner"));
        Check (parser, "[nm]", "nm|list|0");
        Check (parser, "[n]", "error ]|inner|list|0");
        Check (parser, "[nx", "error x|inner|error x|outer|0");
        // other tokens are skipped up to the 'x'
        Check (parser, "[nyzx", "error y|inner|error y|outer|0");
        Check (parser, "[ny", "error y|inner|error y|1");
    }

    /// <summary>
    /// The parser reduces the first statement before the error token, since a list could go on with it, but the program
    /// cannot. This is one error, not a second one for the error token.
    /// </summary>
    [Fact]
    public void ReduceBeforeError ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("prog", "stmt", "prog"), ("stmt", "'x' ';'", "x"), ("stmt", "'{' list '}'", "block"),
                ("stmt", "error ';'", "bad"), ("list", "stmt", null), ("list", "list stmt", null));
            Check (parser, "x;", "x|prog|0");
            Check (parser, "x;;", "error ;|x|bad|prog|0");
            Check (parser, "{x;}};", "x|block|error }|bad|prog|0");
            Check (parser, "{x;;}", "error ;|x|bad|block|prog|0");
            // two mistakes are still two errors
            Check (parser, "{;;}", "error ;|bad|error ;|bad|block|prog|0");
            Check (parser, "x;}", "x|error }|1");
        }
    }

    /// <summary>With such a reduction, the parser must still see that it is at the same token in the same place again.</summary>
    [Fact]
    public void ReduceBeforeErrorEnds ()
    {
        GeneratedLexer parser = Parser ("", ("s", "'b' x 'b' error", null), ("s", "x x", "xx"), ("s", "x", "x"), ("s", "x 'b'", "xb"),
            ("x", "'c' 'a' s s", null), ("x", "error", "bad"));
        string output = parser.Run (new StringReader ("dd"));

        Assert.EndsWith ("|0", output);
        Assert.DoesNotContain ("ERROR TOKEN", output);
    }

    /// <summary>An error token of the lexer is always reported, also if a rule has error there or right after another recovery.</summary>
    [Fact]
    public void ErrorTokenOfTheLexer ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("prog", "a 'c'", "prog"), ("prog", "'d' a error", "d"), ("a", "'1' ';'", "1"), ("a", "error ';'", "bad"));
            Check (parser, "1;c", "1|prog|0");
            Check (parser, "b;c", "error b|bad|prog|0");
            Check (parser, "1;!;c", "error ERROR TOKEN|1|bad|prog|0");
            Check (parser, "b;!;c", "error b|bad|error ERROR TOKEN|bad|prog|0");
            Check (parser, "b;!c", "error b|bad|error ERROR TOKEN|1");
        }
    }

    /// <summary>Before the recovery is over, it is skipped as any other token that does not fit.</summary>
    [Fact]
    public void ErrorTokenOfTheLexerInTheRecovery ()
    {
        GeneratedLexer parser = Parser ("", ("s", "'a' 'b'", "ab"), ("s", "error 'c' 'd'", "bad"));
        Check (parser, "xcd", "error x|bad|0");
        Check (parser, "xczd", "error x|bad|0");
        Check (parser, "xc!d", "error x|bad|0");
        Check (parser, "x!cd", "error x|bad|0");
        Check (parser, "!cd", "error ERROR TOKEN|bad|0");
        Check (parser, "xc!", "error x|1");
    }

    /// <summary>
    /// The parser has numbers for the error token and for unknown, ignored and captured tokens. Characters with these
    /// numbers are tokens that do not fit, as any other that the grammar does not have.
    /// </summary>
    [Fact]
    public void ControlCharacters ()
    {
        foreach (string ignore in new[] { "", "[Ignore (' ')]", "[Ignore (' ', Capture = new object[] { '#' })]" })
        {
            foreach (string options in _allOptions)
            {
                GeneratedLexer parser = ParserWith (ignore, options, ("s", "'a' b ';'", "ok"), ("s", "error ';'", "bad"), ("b", "", null), ("b", "'b'", null));
                Check (parser, "ab;", "ok|0");
                for (char c = '\x01'; c <= '\x05'; ++c)
                {
                    string error = "error " + (c == '\x01' ? "ERROR TOKEN" : c.ToString ()) + "|";
                    Check (parser, c + ";", error + "bad|0");
                    Check (parser, "" + c + c + ";", error + "bad|0");
                    Check (parser, "ab" + c + ";", error + "bad|0");
                    // the parser may reduce the empty b first
                    Check (parser, "a" + c + ";", error + "bad|0");
                    Check (parser, "ab;" + c, error + "1");
                    Check (parser, c.ToString (), error + "1");
                }
            }
        }
    }

    /// <summary>The generated YyParseError (int) ends the parse for an unknown token, but not for an error of the lexer.</summary>
    [Theory]
    [InlineData ("\x01;", "syntax error: unexpected error, expecting 'a'\nbad|0")]
    [InlineData ("\x02;", "syntax error: unexpected '\\x2', expecting 'a'\n1")]
    [InlineData ("\x03;", "syntax error: unexpected '\\x3', expecting 'a'\n1")]
    [InlineData ("\x04;", "syntax error: unexpected '\\x4', expecting 'a'\n1")]
    [InlineData ("\x05;", "syntax error: unexpected '\\x5', expecting 'a'\n1")]
    public void MessageForAControlCharacter (string input, string expected)
    {
        GeneratedLexer parser = new GeneratedLexer ("""
            using System;
            using CookCC;
            [CookCCOption]
            [Ignore (' ', Capture = new object[] { '#' })]
            public partial class Lexer
            {
                [Lex (".")] int Character () => YyText ()[0];
                [Lex ("<<EOF>>", Token = "$")] void End () { }
                [Rule ("s", "'a' ';'")] void S () { }
                [Rule ("s", "error ';'")] void Bad () => Console.Write ("bad|");
                public static void Run (Lexer parser, System.IO.TextReader input) { parser.SetInput (input); Console.Write (parser.YyParse ()); }
            }
            """);

        Check (parser, input, expected);
    }

    /// <summary>YyClearError () in a rule before the error token does not make that token an error.</summary>
    [Fact]
    public void ClearErrorBeforeTheErrorToken ()
    {
        GeneratedLexer parser = Parser ("", ("prog", "stmt", "prog"), ("stmt", "'x' ';'", "x{Clear ()}"), ("stmt", "'{' list '}'", "block"),
            ("stmt", "error ';'", "bad"), ("list", "stmt", null), ("list", "list stmt", null));
        Check (parser, "x;;", "error ;|x|bad|prog|0");
        Check (parser, "x;", "x|prog|0");
    }

    /// <summary>YyParseError (int) can drop the token itself.</summary>
    [Fact]
    public void DropTheTokenInYyParseError ()
    {
        GeneratedLexer parser = Parser ("", ("s", "'a' 'b'", "ab"), ("s", "error ';'", "bad"));
        parser.Set ("Drop", true);
        Check (parser, "x;", "error x|bad|0");
        Check (parser, "ax;", "error x|bad|0");
        Check (parser, "xy;", "error x|bad|0");
    }

    /// <summary>The symbols that the parser drops and the token that it skips belong to the error.</summary>
    [Fact]
    public void PositionOfDroppedSymbols ()
    {
        GeneratedLexer parser = Parser ("Position = true", ("s", "'a' 'b'", null), ("s", "error", "{YyGetColumn (0)}-{YyGetEndColumn (0)}"));
        Check (parser, "ac", "error c|1-2|error c|1-3|0");
    }

    /// <summary>YyPopLookahead () leaves the end of the input, which the lexer would return again and again.</summary>
    [Fact]
    public void DropEndOfInput ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("s", "x 'b'", "s"), ("x", "'a'", "x"), ("x", "error", "bad{Pop ()}"));
            Check (parser, "ab", "x|s|0");
            Check (parser, "cb", "error c|bad|s|0");
            Check (parser, "ccb", "error c|bad|error c|bad|s|0");
            Check (parser, "c", "error c|bad|error $|bad|error $|1");
            Check (parser, "", "error $|bad|error $|1");
            Check (parser, "a", "error $|bad|error $|1");
            // the end can still be what comes after the error
            parser = Parser (options, ("list", "", null), ("list", "list 'a' ';'", "a"), ("list", "list error", "bad {YyPeekLookahead ()}{Pop ()}"));
            Check (parser, "a;a", "a|error $|bad 0|0");
            Check (parser, "a;;a;", "error ;|a|bad 59|a|0");
            // it is still there, so dropping it again is no mistake
            parser = Parser (options, ("list", "", null), ("list", "list error", "bad{Pop ()}{Pop ()} {YyPeekLookahead ()}"));
            Check (parser, "", "0");
            parser = Parser (options, ("s", "'a'", null), ("s", "error", "bad{Pop ()}{Pop ()} {YyPeekLookahead ()}"));
            Check (parser, "", "error $|bad 0|0");
        }
    }

    /// <summary>YyParseError () can drop the token too, but not the end of the input.</summary>
    [Fact]
    public void DropEndInYyParseError ()
    {
        foreach (string options in _allOptions)
        {
            GeneratedLexer parser = Parser (options, ("s", "x 'b'", "s"), ("x", "'a'", "x"), ("x", "error", "bad"));
            parser.Set ("Drop", true);
            Check (parser, "cb", "error c|bad|s|0");
            Check (parser, "c", "error c|bad|error $|bad|error $|1");
            Check (parser, "", "error $|bad|error $|1");
        }
    }

    /// <summary>Whatever the input is, the parse ends, and only tokens of the input are errors.</summary>
    [Fact]
    public void EveryShortInput ()
    {
        (GeneratedLexer Parser, string Characters)[] parsers =
        [
            (Parser ("", ("list", "", null), ("list", "list item", null), ("item", "'a' ';'", "a"), ("item", "'(' list ')'", "()"), ("item", "error", "bad")), "a;()"),
            (Parser ("", ("s", "'b' x 'b' error", null), ("s", "x x", "xx"), ("s", "x", "x"), ("s", "x 'b'", "xb"),
                ("x", "'c' 'a' s s", null), ("x", "error", "bad")), "abcd"),
            (Parser ("", ("s", "x 'b'", "s"), ("s", "x x 'b'", "xx"), ("x", "'a'", "x"), ("x", "error", "bad{Pop ()}")), "abc"),
            (Parser ("", ("s", "'[' e ']'", "list"), ("s", "error 'x'", "outer"), ("e", "'n' e", "n"), ("e", "'n' error", "inner"), ("e", "error", "bad")), "[]nx"),
        ];
        foreach ((GeneratedLexer parser, string characters) in parsers)
        {
            List<string> inputs = [""];
            for (int i = 0; i < inputs.Count; ++i)
            {
                string output = parser.Run (new StringReader (inputs[i]));
                Assert.True (output.EndsWith ("|0") || output.EndsWith ("|1") || output is "0" or "1", inputs[i] + ": " + output);
                Assert.DoesNotContain ("ERROR TOKEN", output);
                if (inputs[i].Length < 5)
                {
                    inputs.AddRange (characters.Select (c => inputs[i] + c));
                }
            }
        }
    }
}
