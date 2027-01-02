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

/// <summary>
/// <c>YYBegin ()</c> in <c>YYWrap ()</c> is for the first token of the next input, and a token that began before keeps its
/// state, as in LexerWrapStateTest of CookCC. The tokens show the state that they were matched in.
/// </summary>
public class WrapStateTest
{
    private static readonly int[] _sizes = [1, 2, 3, 4096];

    /// <summary>Gets each table format, with and without ^ in the patterns, and with positions.</summary>
    /// <returns>the options and the ^, which is empty for a lexer without it.</returns>
    public static TheoryData<string, string> Options ()
    {
        TheoryData<string, string> options = [];
        foreach (string table in new[] { "compressed", "ecs" })
        {
            options.Add ($"LexerTable = \"{table}\"", "");
            options.Add ($"LexerTable = \"{table}\"", "^");
            options.Add ($"LexerTable = \"{table}\", Bol = true, LineMode = true, Position = true", "^");
        }
        return options;
    }

    private static GeneratedLexer Lexer (string options, string bol, string wrap)
    {
        string Rules (string state) => (bol == "" ? "" : $"[Lex (@\"^a\", State = \"{state}\")] void {state}Bol () => Add (\"{state}^\");\n")
            + $"[Lex (@\"ab?\", State = \"{state}\")] [Lex (@\"1(23)?\", State = \"{state}\")] [Lex (@\"\\n\", State = \"{state}\")] void {state}Any () => Add (\"{state}\");\n"
            + $"[Lex (\"<<EOF>>\", State = \"{state}\")] int {state}End () {{ Add (\"{state}\"); return 0; }}\n";
        return new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption ({{options}})]
            public partial class Lexer
            {
                private int _wraps;
                {{Rules ("INITIAL")}}
                {{Rules ("S")}}
                void Add (string name) => Console.Write (name.Replace ("INITIAL", "I") + ":" + YYText.Replace ("\n", "NL") + " ");
                bool YYWrap () { ++_wraps; {{wrap}} }
                // gives one character at a time, and fails once before one of them, which is the second one by default
                private sealed class Failing (string text, int place = 1) : System.IO.TextReader
                {
                    private int _at;
                    private bool _failed;
                    public override int Read (char[] buffer, int index, int count)
                    {
                        if (_at == place && !_failed)
                        {
                            _failed = true;
                            throw new FormatException ();
                        }
                        if (_at == text.Length)
                        {
                            return 0;
                        }
                        buffer[index] = text[_at++];
                        return 1;
                    }
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    while (true)
                    {
                        try
                        {
                            lexer.YYLex ();
                            return;
                        }
                        catch (FormatException)
                        {
                            Console.Write ("THROWN ");
                        }
                    }
                }
            }
            """);
    }

    private static void Check (GeneratedLexer lexer, string input, string expected)
    {
        foreach (int size in _sizes)
        {
            Assert.Equal ($"{size}, {input}: {expected}", $"{size}, {input}: {lexer.Run (new StringReader (input), size).TrimEnd ()}");
        }
    }

    [Theory]
    [MemberData (nameof (Options))]
    public void FirstTokenOfTheNextInput (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps > 1) return true; YYSetInput (\"aa\"); YYBegin (S); return false;");
        Check (lexer, "", $"S{bol}:a S:a S:");
        Check (lexer, "\n", $"I:NL S{bol}:a S:a S:");
        // the lexer looks for more text of these before their action
        Check (lexer, "1", "I:1 S:a S:a S:");
        Check (lexer, "11", "I:1 I:1 S:a S:a S:");
        Check (lexer, "a", $"I{bol}:a S:a S:a S:");
    }

    [Theory]
    [MemberData (nameof (Options))]
    public void TokenAcrossTheEnd (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps > 1) return true; YYSetInput (\"3a\"); YYBegin (S); return false;");
        Check (lexer, "12", "I:123 S:a S:");
        lexer = Lexer (options, bol, "if (_wraps > 2) return true; YYSetInput (_wraps == 1 ? \"2\" : \"3a\"); if (_wraps == 2) YYBegin (S); return false;");
        Check (lexer, "1", "I:123 S:a S:");
    }

    /// <summary><<EOF>> has no characters, so it is matched in the new state too.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void LastInput (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "YYBegin (S); return true;");
        Check (lexer, "", "S:");
        Check (lexer, "1", "I:1 S:");
        Check (lexer, "1\n", "I:1 I:NL S:");
    }

    /// <summary>
    /// Text that YYPopInput () brings back comes before the end of its input, however much of it was in the buffer. There is
    /// no pattern that needs the lexer to go back (backup) here.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void TextOfAnEarlierInput (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption (LexerTable = "{{table}}")]
            public partial class Lexer
            {
                [Lex ("<")] void Push () => YYPushInput ("b");
                [Lex ("[a-z]")] void Letter () => Console.Write ("I:" + YYText + " ");
                [Lex ("[a-z]", State = "S")] void Other () => Console.Write ("S:" + YYText + " ");
                [Lex ("<<EOF>>")] int End () { Console.Write ("I:"); return 0; }
                [Lex ("<<EOF>>", State = "S")] int OtherEnd () { Console.Write ("S:"); return 0; }
                bool YYWrap ()
                {
                    if (YYInputStackSize > 0)
                    {
                        YYPopInput ();
                        return false;
                    }
                    YYBegin (S);
                    return true;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    lexer.YYLex ();
                }
            }
            """);
        Check (lexer, "<a", "I:b I:a S:");
        Check (lexer, "<ac", "I:b I:a I:c S:");
        Check (lexer, "<<a", "I:b I:b I:a S:");
        // the lexer finds the end, and calls YYWrap (), before the action of the <
        Check (lexer, "<", "S:b S:");
    }

    /// <summary>
    /// Text that YYPopInput () brings back is used before more is read: an input such as the console would wait for it.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void NoReadBeforeTextOfAnEarlierInput (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption (LexerTable = "{{table}}")]
            public partial class Lexer
            {
                private sealed class Reader (System.IO.TextReader input) : System.IO.TextReader
                {
                    public override int Read (char[] buffer, int index, int count)
                    {
                        Console.Write ("READ ");
                        return input.Read (buffer, index, count);
                    }
                }
                [Lex ("<")] void Push () => YYPushInput ("b");
                [Lex ("[a-z;]")] void Letter () => Console.Write (YYText + " ");
                bool YYWrap ()
                {
                    if (YYInputStackSize == 0)
                    {
                        return true;
                    }
                    YYPopInput ();
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (new Reader (input));
                    lexer.YYLex ();
                }
            }
            """);
        Assert.Equal ("READ b a READ ; READ ", lexer.Run (new StringReader ("<a;")));
    }

    /// <summary>
    /// The lexer finds the end after 12, but the token is only 1. YYWrap () was called then, so the 2 is in the new state, and
    /// a YYBegin () in the action of the 1 comes later.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void TextLeftAtTheEnd (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption (LexerTable = "{{table}}")]
            public partial class Lexer
            {
                [Lex ("1(23)?")] void One () => Console.Write ("I:" + YYText + " ");
                [Lex ("5(67)?")] void Five () { Console.Write ("I:" + YYText + " "); YYBegin (T); }
                [Lex (".")] void Any () => Console.Write ("I:" + YYText + " ");
                [Lex (".", State = "S")] void AnyS () => Console.Write ("S:" + YYText + " ");
                [Lex (".", State = "T")] void AnyT () => Console.Write ("T:" + YYText + " ");
                bool YYWrap () { YYBegin (S); return true; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    lexer.YYLex ();
                }
            }
            """);
        Check (lexer, "12", "I:1 S:2");
        Check (lexer, "124", "I:1 I:2 I:4");
        Check (lexer, "56", "I:5 T:6");
    }

    private static GeneratedLexer RestartLexer (string options, string bol, string wrap)
    {
        string Rules (string state) => (bol == "" ? "" : $"[Lex (\"^b\", State = \"{state}\")] void {state}Bol () => Add (\"{state}^\");\n")
            + $"[Lex (\"ac(de)?\", State = \"{state}\")] [Lex (\".\", State = \"{state}\")] [Lex (@\"\\n\", State = \"{state}\")] void {state}Any () => Add (\"{state}\");\n"
            + $"[Lex (\"<<EOF>>\", State = \"{state}\")] int {state}End () {{ Add (\"{state}\"); return 0; }}\n";
        return new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption ({{options}})]
            public partial class Lexer
            {
                private int _wraps;
                [Lex ("<")] void Push () { Add ("INITIAL"); YYPushInput ("a"); }
                {{Rules ("INITIAL")}}
                {{Rules ("S")}}
                void Add (string name) => Console.Write (name.Replace ("INITIAL", "I") + ":" + YYText.Replace ("\n", "NL") + " ");
                bool YYWrap ()
                {
                    if (++_wraps == 1) { {{wrap}} }
                    if (YYInputStackSize == 0) return true;
                    YYPopInput ();
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    lexer.YYLex ();
                }
            }
            """);
    }

    /// <summary>
    /// YYWrap () takes the text of a token that is only matched in part out of the buffer, so the match starts again with what
    /// comes instead. The text of YYPushInput () comes before it, and YYResetBuffer () drops it.
    /// </summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void TextOfTheTokenIsGone (string options, string bol)
    {
        GeneratedLexer lexer = RestartLexer (options, bol, "YYPushInput (\"cx\"); return false;");
        Check (lexer, "a", "I:c I:x I:a I:");
        Check (lexer, "xa", "I:x I:c I:x I:a I:");
        // ac is matched already, but the lexer looks for acde
        Check (lexer, "ac", "I:c I:x I:ac I:");
        Check (lexer, "acd", "I:c I:x I:ac I:d I:");

        lexer = RestartLexer (options, bol, "YYPushInput (\"\"); return false;");
        Check (lexer, "a", "I:a I:");

        // de would make it acde
        lexer = RestartLexer (options, bol, "YYPushInput (\"de\"); YYBegin (S); return false;");
        Check (lexer, "ac", "S:d S:e S:ac S:");

        lexer = RestartLexer (options, bol, "YYResetBuffer (); YYSetInput (\"cx\"); return false;");
        Check (lexer, "a", "I:c I:x I:");
        Check (lexer, "ac", "I:c I:x I:");

        foreach (string result in new[] { "false", "true" })
        {
            lexer = RestartLexer (options, bol, $"YYResetBuffer (); return {result};");
            Check (lexer, "a", "I:");
            Check (lexer, "ac", "I:");
        }
    }

    /// <summary>The text of the token is still, or again, at the start of the buffer, so the match goes on in its state.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void TextOfTheTokenStays (string options, string bol)
    {
        Check (RestartLexer (options, bol, "YYSetInput (\"c\"); YYBegin (S); return false;"), "a", "I:ac S:");
        Check (RestartLexer (options, bol, "YYPushInput (\"x\"); YYPopInput (); YYSetInput (\"c\"); YYBegin (S); return false;"), "a", "I:ac S:");
        Check (RestartLexer (options, bol, "YYPushInput (\"x\"); YYResetBuffer (); YYPopInput (); YYSetInput (\"c\"); YYBegin (S); return false;"), "a", "I:ac S:");
        // the a is from the input of the action
        Check (RestartLexer (options, bol, "YYPopInput (); YYBegin (S); return false;"), "<c", "I:< I:ac S:");
        Check (RestartLexer (options, bol, "YYPopInput (); YYPushInput (\"x\"); return false;"), "<c", "I:< I:x I:ac I:");
        Check (RestartLexer (options, bol, "YYResetBuffer (); YYPopInput (); return false;"), "<c", "I:< I:c I:");
    }

    /// <summary>What comes instead of the text is at the beginning of a line if the text was, or as YYSetBol () says.</summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void BolWhenTheTextIsGone (string table)
    {
        string options = $"LexerTable = \"{table}\", Bol = true";
        foreach (string change in new[] { "YYPushInput (\"bb\");", "YYResetBuffer (); YYSetInput (\"bb\");" })
        {
            string rest = change.Contains ("Push") ? "I:a I:" : "I:";
            GeneratedLexer lexer = RestartLexer (options, "^", change + " return false;");
            Check (lexer, "a", "I^:b I:b " + rest);
            Check (lexer, "xa", "I:x I:b I:b " + rest);
            foreach (string calls in new[] { "YYSetBol (true); " + change, change + " YYSetBol (true);" })
            {
                lexer = RestartLexer (options, "^", calls + " return false;");
                Check (lexer, "xa", "I:x I^:b I:b " + rest);
            }
            lexer = RestartLexer (options, "^", change + " YYSetBol (false); return false;");
            Check (lexer, "a", "I:b I:b " + rest);
        }
        // the text of the token stays, so YYSetBol () is for what comes after it
        Check (RestartLexer (options, "^", "YYPushInput (\"x\"); YYPopInput (); YYSetInput (\"b\"); YYSetBol (true); return false;"), "xa", "I:x I:a I^:b I:");
    }

    /// <summary>Several calls of YYWrap () for one token: none is lost, and there is not one too many.</summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void SeveralWrapsForOneToken (string table)
    {
        string options = $"LexerTable = \"{table}\", Bol = true";
        // the text comes back with the last input, so the second true is for the <<EOF>>
        GeneratedLexer lexer = Lexer (options, "", "Console.Write (\"W \"); if (_wraps == 1) { YYPushInput (\"\"); return false; } "
            + "if (_wraps == 2) YYPopInput (); return true;");
        Check (lexer, "a", "W W I:a W I:");

        // YYSetBol () is for the first token, also after an input without text
        lexer = Lexer (options, "^", "if (_wraps == 1) { YYPushInput (\"\"); YYSetBol (false); return false; } "
            + "if (_wraps == 2) { YYSetInput (\"a\"); return false; } return true;");
        Check (lexer, "", "I:a I:");

        // the text of the token goes away and comes back with the YYSetBol () for what comes after it
        lexer = Lexer (options, "^", "switch (_wraps) { case 1: YYSetInput (\"\"); YYSetBol (true); return false; case 2: YYPushInput (\"\"); return false; "
            + "case 3: YYPopInput (); return false; case 4: YYSetInput (\"a\"); return false; default: return true; }");
        Check (lexer, "\n1", "I:NL I:1 I^:a I:");

        // it does not come back, so the YYSetBol () does not count
        foreach (string drop in new[] { "YYReset ();", "YYResetBuffer ();" })
        {
            lexer = Lexer (options, "^", "switch (_wraps) { case 1: YYSetInput (\"\"); YYSetBol (true); return false; "
                + $"case 2: {drop} YYSetInput (\"1aa\"); return false; default: return true; }}");
            Check (lexer, "\n11", "I:NL I:1 I:1 I:a I:a I:");
        }
    }

    /// <summary>
    /// YYWrap () switches to an input without text, so its YYSetBol () is for the text of the token, which comes back after it.
    /// </summary>
    [Theory]
    [InlineData ("compressed", "true", "I^:b")]
    [InlineData ("compressed", "false", "I:b")]
    [InlineData ("ecs", "true", "I^:b")]
    [InlineData ("ecs", "false", "I:b")]
    public void SetBolForTextThatComesBack (string table, string bol, string first)
    {
        string options = $"LexerTable = \"{table}\", Bol = true";
        GeneratedLexer lexer = RestartLexer (options, "^", $"YYSetInput (\"b\"); YYPushInput (\"\"); YYSetBol ({bol}); return false;");
        Check (lexer, "xb", $"I:x {first} I:b I:");
        // the b is at the beginning of a line without YYSetBol ()
        Check (lexer, "b", $"{first} I:b I:");

        // the text comes back with the last input, and is not taken for the end
        string token = first.Replace ('b', 'a');
        lexer = Lexer (options, "^", $"if (_wraps == 1) {{ YYPushInput (\"\"); YYSetBol ({bol}); return false; }} if (_wraps == 2) YYPopInput (); return true;");
        Check (lexer, "1a", $"I:1 {token} I:");
        Check (lexer, "\na", $"I:NL {token} I:");

        // the token goes on in the input after the text that comes back
        lexer = RestartLexer (options, "^", $"YYSetInput (\"c\"); YYPushInput (\"\"); YYSetBol ({bol}); YYBegin (S); return false;");
        Check (lexer, "a", "I:ac S:");

        // only YYSetBol () is for the token, which keeps its state
        foreach (string calls in new[] { "YYBegin (S); }} else if (_wraps == 2) {{ YYPopInput ();", "return false; }} if (_wraps == 2) {{ YYPopInput (); YYBegin (S);" })
        {
            string wrap = $"if (_wraps == 1) {{{{ YYPushInput (\"\"); YYSetBol ({bol}); {calls} }}}} return _wraps > 1;";
            lexer = Lexer (options, "^", wrap.Replace ("{{", "{").Replace ("}}", "}"));
            Check (lexer, "1a", $"I:1 {token} S:");
        }

        // YYWrap () does the same at each end, and the true still ends the input
        lexer = Lexer (options, "^", "if (_wraps > 9) throw new InvalidOperationException (); "
            + $"if (YYInputStackSize == 0) {{ YYPushInput (\"\"); YYSetBol ({bol}); return false; }} YYPopInput (); return true;");
        Check (lexer, "a", $"{token} I:");
        Check (lexer, "1a", $"I:1 {token} I:");
    }

    /// <summary>YYReset () drops the text of the token too.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void ResetInYYWrap (string options, string bol)
    {
        GeneratedLexer lexer = RestartLexer (options, bol, "YYReset (); YYSetInput (\"cx\"); return false;");
        Check (lexer, "a", "I:c I:x I:");
        Check (lexer, "ac", "I:c I:x I:");

        if (options.Contains ("Bol"))
        {
            // the start of an input is the beginning of a line, whatever was set before
            foreach (string change in new[] { "YYSetInput (\"\");", "YYPushInput (\"\");" })
            {
                lexer = Lexer (options, bol, $"if (_wraps == 1) {{ {change} YYSetBol (false); return false; }} "
                    + "if (_wraps == 2) { YYReset (); YYSetInput (\"a\"); return false; } return true;");
                Check (lexer, "", "I^:a I:");
                Check (lexer, "1", "I^:a I:");
            }
        }
    }

    /// <summary>
    /// YYReset () in YYWrap () is also for the first token of the next input if reading it fails at first, and YYSetBol () after
    /// it still decides.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void ResetBeforeAFailure (string table)
    {
        foreach ((string calls, string first) in new[] { ("YYReset ();", "I^:a"), ("YYSetBol (false); YYReset ();", "I^:a"), ("YYReset (); YYSetBol (false);", "I:a") })
        {
            GeneratedLexer lexer = Lexer ($"LexerTable = \"{table}\", Bol = true", "^", $"if (_wraps > 1) return true; {calls} YYSetInput (new Failing (\"aa\", 0)); return false;");
            // YYReset () drops the a, which is not at the beginning of a line
            Check (lexer, "1a", $"I:1 THROWN {first} I:a I:");
        }
    }

    /// <summary>A line that YYWrap () drops counts for the token that starts after it.</summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void LineNumberAfterDroppedLine (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System;
            using CookCC;
            [CookCCOption (LexerTable = "{{table}}", LineMode = true)]
            public partial class Lexer
            {
                private int _wraps;
                [Lex ("<")] void Push () { Print (); YYPushInput (""); }
                [Lex (".")] void Any () => Print ();
                [Lex (@"\n")] void Line () { }
                void Print () => Console.Write (YYText + YYLineNumber + " ");
                bool YYWrap ()
                {
                    if (++_wraps > 1) return true;
                    YYPopInput ();
                    YYResetBuffer ();
                    YYSetInput ("b\nc");
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    lexer.YYLex ();
                }
            }
            """);
        Check (lexer, "<\nz", "<1 b2 c3");
    }

    /// <summary>YYPopInput () and YYSetInput () in YYWrap () with YYBegin ().</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void PopInput (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps == 1) { YYPushInput (\"\"); YYSetInput (\"1\"); return false; } "
            + "if (YYInputStackSize == 0) return true; YYPopInput (); YYSetInput (\"a\"); YYBegin (S); return false;");
        Check (lexer, "", "I:1 S:a S:");
    }

    /// <summary>The order of YYBegin () and YYSetBol () does not matter, and an exception of the next input changes nothing.</summary>
    [Theory]
    [InlineData ("compressed", true)]
    [InlineData ("compressed", false)]
    [InlineData ("ecs", true)]
    [InlineData ("ecs", false)]
    public void BeginAndSetBol (string table, bool bol)
    {
        string options = $"LexerTable = \"{table}\", Bol = true";
        string setBol = $"YYSetBol ({(bol ? "true" : "false")});";
        string first = bol ? "S^:a" : "S:a";
        foreach (string calls in new[] { "YYBegin (S); " + setBol, setBol + " YYBegin (S);" })
        {
            GeneratedLexer lexer = Lexer (options, "^", $"if (_wraps > 1) return true; YYSetInput (\"aa\"); {calls} return false;");
            Check (lexer, "", first + " S:a S:");
            Check (lexer, "\n", $"I:NL {first} S:a S:");
            Check (lexer, "1", $"I:1 {first} S:a S:");
        }
        GeneratedLexer failing = Lexer (options, "^", $"if (_wraps > 1) return true; YYSetInput (new Failing (\"aa\")); {setBol} YYBegin (S); return false;");
        Check (failing, "", $"THROWN {first} S:a S:");
    }
}
