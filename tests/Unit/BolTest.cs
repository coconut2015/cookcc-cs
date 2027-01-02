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
/// Whether <c>^</c> matches after an empty token, after <c>YYSetBol ()</c> and across inputs, after LexerEmptyMatchTest,
/// LexerWrapBOLTest and LexerStateTest of CookCC. Small buffers move the text before a token out of the buffer.
/// </summary>
public class BolTest
{
    private static readonly int[] _sizes = [1, 2, 3, 5, 7, 4096];

    private static GeneratedLexer Lexer (string options, string members)
    {
        return new GeneratedLexer ("using System; using CookCC; [CookCCOption (" + options + ")] public partial class Lexer { " + members + """

                private static void Add (string name) => Console.Write (name + " ");
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    while (lexer.YYLex () != 0)
                    {
                    }
                }
            }
            """);
    }

    private static void Check (GeneratedLexer lexer, string expected, string input, params string[] files)
    {
        lexer.Set ("Files", files);
        foreach (int size in _sizes)
        {
            Assert.Equal ($"{size}: {expected}", $"{size}: {lexer.Run (new StringReader (input), size).TrimEnd ()}");
        }
    }

    /// <summary>Gets each table format with each value of LineMode.</summary>
    /// <returns>the options.</returns>
    public static TheoryData<string> Options ()
    {
        TheoryData<string> options = [];
        foreach (string table in new[] { "compressed", "ecs" })
        {
            options.Add ($"Bol = true, LexerTable = \"{table}\", LineMode = false");
            options.Add ($"Bol = true, LexerTable = \"{table}\", LineMode = true");
        }
        return options;
    }

    // ---- empty tokens ----

    /// <summary>The token after an empty one is at the same place.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void EmptyTokens (string options)
    {
        // # is matched in two steps: the letters before it, which can be none, and then the # itself
        GeneratedLexer lexer = Lexer (options, """
            public static string[] Files { get; set; } = [];
            [Lex (@"\<[0-9]>")] void Push () { Add ("PUSH"); YYPushInput (Files[YYText[1] - '0']); }
            [Lex (@"[a-z]*/#")] void Head () { Add ("HEAD" + YYLength); YYBegin (HASH); }
            [Lex (@"!\n")] void NotBol () { Add ("NOTBOL"); YYSetBol (false); }
            [Lex (@"[?]/#")] void Less () { Add ("LESS"); YYLess (0); YYBegin (HASH2); }
            [Lex (@"\n")] void Line () => Add ("NL");
            [Lex (@".")] void Other () => Add (YYText);
            [Lex (@"<<EOF>>")]
            void End ()
            {
                Add (YYInputStackSize == 0 ? "EOF" : "POP");
                if (YYInputStackSize > 0)
                {
                    YYPopInput ();
                }
            }
            [Lex (@"^#", State = "HASH")] void Bol () { Add ("BOL"); YYBegin (INITIAL); }
            [Lex (@"#", State = "HASH")] void Mid () { Add ("MID"); YYBegin (INITIAL); }
            [Lex (@"^[?]", State = "HASH2")] void Bol2 () { Add ("BOL?"); YYBegin (INITIAL); }
            [Lex (@"[?]", State = "HASH2")] void Mid2 () { Add ("MID?"); YYBegin (INITIAL); }
            """);

        // no text before the trailing context
        Check (lexer, "HEAD0 BOL x EOF", "#x");
        Check (lexer, "x NL HEAD0 BOL x y z EOF", "x\n#xyz");
        Check (lexer, "NL NL HEAD0 BOL NL HEAD0 BOL EOF", "\n\n#\n#");
        Check (lexer, "1 HEAD0 MID EOF", "1#");
        Check (lexer, "NL 1 HEAD0 MID HEAD0 MID EOF", "\n1##");
        Check (lexer, "HEAD2 MID EOF", "ab#");
        Check (lexer, "NL HEAD2 MID EOF", "\nab#");
        // the action of the token before it decides
        Check (lexer, "NOTBOL HEAD0 MID EOF", "!\n#");
        Check (lexer, "NOTBOL HEAD0 MID NL HEAD0 BOL EOF", "!\n#\n#");
        // YYLess (0)
        Check (lexer, "LESS BOL? HEAD0 MID EOF", "?#");
        Check (lexer, "NL LESS BOL? HEAD0 MID EOF", "\n?#");
        Check (lexer, "1 LESS MID? HEAD0 MID EOF", "1?#");
        Check (lexer, "NOTBOL LESS MID? HEAD0 MID EOF", "!\n?#");
        // <<EOF>>: the last token of the input decides, or the one before it if it is empty
        Check (lexer, "PUSH 1 NL POP HEAD0 BOL NL EOF", "<0>#\n", "1\n");
        Check (lexer, "PUSH 1 NL 1 POP HEAD0 MID EOF", "<0>#", "1\n1");
        Check (lexer, "PUSH POP HEAD0 MID EOF", "<0>#", "");
        Check (lexer, "PUSH NOTBOL POP HEAD0 MID EOF", "<0>#", "!\n");
        Check (lexer, "PUSH PUSH 1 NL POP POP HEAD0 BOL EOF", "<0>#", "<1>", "1\n");
    }

    // ---- YYSetBol () ----

    /// <summary>YYSetBol () decides, whatever the token is and wherever it is called in the action.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void SetBolInActions (string options)
    {
        GeneratedLexer lexer = Lexer (options, """
            [Lex (@"^x")] void Bol () => Add ("BOL");
            [Lex (@"0\n")] void NotBol () { Add ("JOIN"); YYSetBol (false); }
            [Lex (@";")] void Next () { Add ("NEXT"); YYSetBol (true); }
            [Lex (@"1x")] void SetLess () { YYSetBol (true); YYLess (1); Add ("SETLESS"); }
            [Lex (@"2x")] void LessSet () { YYLess (1); YYSetBol (true); Add ("LESSSET"); }
            [Lex (@"3\n")] void All () { YYSetBol (false); YYLess (2); Add ("ALL"); }
            [Lex (@"4\n")] void NoLine () { YYLess (1); Add ("NONL"); }
            [Lex (@"\n5")] void LineOnly () { YYLess (1); Add ("NLONLY"); }
            [Lex (@"6\n")] int Return () { YYSetBol (false); Add ("RETURN"); return 1; }
            [Lex (@"7\n")] void Line () { YYResetBuffer (); Add ("RESET"); }
            [Lex (@"8")] void Again () { YYLess (0); Add ("AGAIN"); YYBegin (S); }
            [Lex (@"9\n")] void SetAgain () { YYSetBol (false); YYLess (0); Add ("SETAGAIN"); YYBegin (S); }
            [Lex (@"\n")] void Other () => Add ("NL");
            [Lex (@".")] void Any () => Add (YYText);
            [Lex (@"^[89]", State = "S")] void Bol2 () { Add ("BOL2"); YYBegin (INITIAL); }
            [Lex (@"[89]", State = "S")] void Mid2 () { Add ("MID2"); YYBegin (INITIAL); }
            """);

        Check (lexer, "BOL x NL BOL", "xx\nx");
        Check (lexer, "JOIN x NL BOL", "0\nx\nx");
        Check (lexer, "NEXT BOL x", ";xx");
        Check (lexer, "SETLESS BOL", "1x");
        Check (lexer, "LESSSET BOL", "2x");
        Check (lexer, "ALL x", "3\nx");
        Check (lexer, "NONL NL BOL", "4\nx");
        Check (lexer, "RETURN x NL BOL", "6\nx\nx");
        // YYLess (0) without a trailing context
        Check (lexer, "AGAIN BOL2 AGAIN MID2 NL AGAIN BOL2", "88\n8");
        Check (lexer, "SETAGAIN MID2 NL BOL", "9\nx");
        // no pattern can match text after a line end with LineMode
        Check (lexer, options.EndsWith ("true") ? "NL 5" : "NLONLY 5", "\n5");
        Assert.Equal ("RESET", lexer.Run (new StringReader ("7\n")).TrimEnd ());
    }

    /// <summary>YYSetBol () before the first token, and between two calls of YYLex ().</summary>
    [Fact]
    public void SetBolOutsideOfActions ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Bol = true)]
            public partial class Lexer
            {
                [Lex (@"^x")] int Bol () { Console.Write ("BOL "); return 1; }
                [Lex (@".|\n")] int Any () { Console.Write (YYText == "\n" ? "NL " : YYText + " "); return 1; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    lexer.YYSetBol (false);
                    lexer.YYLex ();
                    lexer.YYLex ();
                    lexer.YYSetBol (true);
                    lexer.YYLex ();
                    lexer.YYLex ();
                    lexer.YYSetBol (false);
                    lexer.YYLex ();
                    lexer.YYLex ();
                    lexer.YYLex ();
                }
            }
            """);

        Check (lexer, "x x BOL NL x NL BOL", "xxx\nx\nx");
    }

    /// <summary>
    /// An input or YYWrap () that throws in the middle of a token changes nothing, so the next call can go on with it.
    /// </summary>
    [Theory]
    [InlineData ("")]
    [InlineData ("private bool YYWrap () { if (Fails-- > 0) { YYSetBol (false); throw new FormatException (); } return true; }")]
    public void Exceptions (string wrap)
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Bol = true)]
            public partial class Lexer
            {
                public static int Fails;
                private sealed class Reader (System.IO.TextReader input, bool fails) : System.IO.TextReader
                {
                    private bool _fails;
                    public override int Read (char[] buffer, int index, int count)
                    {
                        // every other call
                        _fails = fails && !_fails;
                        return _fails ? throw new FormatException () : input.Read (buffer, index, 1);
                    }
                }
                [Lex (@"^x")] int Bol () { Console.Write ("BOL "); return 1; }
                [Lex (@".|\n")] int Any () { Console.Write (YYText == "\n" ? "NL " : YYText + " "); return 1; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    Fails = 3;
                    lexer.YYSetInput (new Reader (input, WRAP));
                    for (int token = 1; token != 0; )
                    {
                        try
                        {
                            token = lexer.YYLex ();
                        }
                        catch (FormatException)
                        {
                        }
                    }
                }
            """.Replace ("WRAP", wrap == "" ? "true" : "false") + wrap + " }");

        Assert.Equal ("BOL x NL BOL", lexer.Run (new StringReader ("xx\nx")).TrimEnd ());
    }

    /// <summary>
    /// YYWrap () calls YYSetBol () at the start of a token, and the new input throws after the first character of the token. The
    /// next call still has the value of YYSetBol ().
    /// </summary>
    [Theory]
    [InlineData ("compressed", "", "THROWN A B", "C THROWN B B")]
    [InlineData ("compressed", "YYSetBol (true);", "THROWN A B", "C THROWN A B")]
    [InlineData ("compressed", "YYSetBol (false);", "THROWN B B", "C THROWN B B")]
    [InlineData ("ecs", "", "THROWN A B", "C THROWN B B")]
    [InlineData ("ecs", "YYSetBol (true);", "THROWN A B", "C THROWN A B")]
    [InlineData ("ecs", "YYSetBol (false);", "THROWN B B", "C THROWN B B")]
    public void ExceptionAfterYYWrap (string table, string setBol, string atStart, string afterToken)
    {
        // b? makes the lexer read on after the a
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Bol = true, LexerTable = "TABLE")]
            public partial class Lexer
            {
                private sealed class Reader : System.IO.TextReader
                {
                    private int _reads;
                    public override int Read (char[] buffer, int index, int count)
                    {
                        switch (++_reads)
                        {
                            case 1:
                            case 3:
                                buffer[index] = 'a';
                                return 1;
                            case 2:
                                throw new FormatException ();
                            default:
                                return 0;
                        }
                    }
                }
                private bool _isWrapped;
                [Lex (@"^ab?")] int Bol () { Console.Write ("A "); return 1; }
                [Lex (@"ab?")] int Any () { Console.Write ("B "); return 1; }
                [Lex (@"c")] int First () { Console.Write ("C "); return 1; }
                private bool YYWrap ()
                {
                    if (_isWrapped)
                    {
                        return true;
                    }
                    _isWrapped = true;
                    YYSetInput (new Reader ());
                    SETBOL
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput (input);
                    for (int token = 1; token != 0; )
                    {
                        try
                        {
                            token = lexer.YYLex ();
                        }
                        catch (FormatException)
                        {
                            Console.Write ("THROWN ");
                        }
                    }
                }
            }
            """.Replace ("TABLE", table).Replace ("SETBOL", setBol));

        Assert.Equal (atStart, lexer.Run (new StringReader ("")).TrimEnd ());
        Assert.Equal (afterToken, lexer.Run (new StringReader ("c")).TrimEnd ());
    }

    /// <summary>YYIsBol in a lexer without ^, and YYReset () after everything that it has to clear.</summary>
    [Fact]
    public void IsBolAndReset ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Bol = true, LineMode = true)]
            public partial class Lexer
            {
                private int _wraps;
                [Lex (@"1(23)?")] int One () => Print ();
                [Lex (@"0\n")] int NotBol () { YYSetBol (false); return Print (); }
                [Lex (@".|\n")] int Any () => Print ();
                private int Print () { Console.Write (YYIsBol ? YYLineNumber + "B " : YYLineNumber + "M "); return 1; }
                private bool YYWrap ()
                {
                    if (_wraps-- <= 0)
                    {
                        return true;
                    }
                    YYSetInput ("a");
                    YYSetBol (true);
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    string text = input.ReadToEnd ();
                    foreach (int count in new[] { 1, 2, 3, 100 })
                    {
                        lexer.YYReset ();
                        lexer._wraps = 1;
                        lexer.YYSetInput (text);
                        for (int i = 0; i < count && lexer.YYLex () != 0; ++i)
                        {
                        }
                        Console.Write ("| ");
                    }
                }
            }
            """);

        // 1 looks for 23 and finds the end of the input before the 2 that is left
        Assert.Equal ("1B | 1B 1M | 1B 1M 1B | 1B 1M 1B | ", lexer.Run (new StringReader ("12")));
        Assert.Equal ("1B | 1B 2B | 1B 2B | 1B 2B | ", lexer.Run (new StringReader ("0\n")));
    }

    // ---- line numbers ----

    /// <summary>Each line counts once, after the token with its end.</summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void LineNumbers (string table)
    {
        GeneratedLexer lexer = Lexer ($"LineMode = true, LexerTable = \"{table}\"", """
            [Lex (@"^x")] void Bol () => Add ("BOL" + YYLineNumber);
            [Lex (@"4\n")] void NoLine () { YYLess (1); Add ("NONL" + YYLineNumber); }
            [Lex (@"y*/z")] void Empty () { Add ("EMPTY" + YYLineNumber); YYBegin (S); }
            [Lex (@"7")] void Drop () { YYResetBuffer (); YYPushInput ("a\n"); Add ("DROP" + YYLineNumber); }
            [Lex (@"6\n")] void DropLine () { YYResetBuffer (); Add ("DROP" + YYLineNumber); YYPushInput ("a"); }
            [Lex (@"5\n")] void Again () { YYLess (0); Add ("AGAIN" + YYLineNumber); YYBegin (T); }
            [Lex (@"8\n")] void Push () { YYPushInput ("a"); Add ("PUSH" + YYLineNumber); }
            [Lex (@"9\n")] int Return () { Add ("RETURN" + YYLineNumber); return 1; }
            [Lex (@".|\n")] void Other () => Add ("CHAR" + YYLineNumber);
            [Lex (@"5\n", State = "T")] void Five () { Add ("FIVE" + YYLineNumber); YYBegin (INITIAL); }
            [Lex (@"z", State = "S")] void Z () { Add ("Z" + YYLineNumber); YYBegin (INITIAL); }
            """);

        Check (lexer, "CHAR1 CHAR1 BOL2 CHAR2 CHAR2 BOL3", "a\nxa\nx");
        Check (lexer, "NONL1 CHAR1 BOL2", "4\nx");
        Check (lexer, "CHAR1 EMPTY2 Z2 CHAR2 CHAR3", "\nz\na");
        Check (lexer, "PUSH1 CHAR2", "8\n");
        Check (lexer, "RETURN1 CHAR2 CHAR2 CHAR3", "9\na\na");
        Check (lexer, "AGAIN1 FIVE1 CHAR2", "5\na");
        // the lines that were in the buffer
        Assert.Equal ("DROP1 CHAR4", lexer.Run (new StringReader ("6\n\n\n")).TrimEnd ());
        Assert.Equal ("CHAR1 DROP2 CHAR4 CHAR4", lexer.Run (new StringReader ("\n7b\nc\nd")).TrimEnd ());
    }

    // ---- YYSetBol () in YYWrap () ----

    // "<mode n>" reads the text n first. At its end, YYWrap () calls YYSetBol (false) for the mode "mid" and YYSetBol (true)
    // for "nl". A number looks ahead for more text and can leave it.
    private const string Include = """
        public static string[] Files { get; set; } = [];
        private readonly System.Collections.Generic.Stack<string> _modes = new System.Collections.Generic.Stack<string> ();
        [Lex (@"\<[a-z]+\ [0-9]>")]
        void Push ()
        {
            string[] words = YYText.Trim ('<', '>').Split (' ');
            _modes.Push (words[0]);
            YYPushInput (Files[int.Parse (words[1])]);
            if (words[0] != "plain")
            {
                YYSetBol (true);
            }
        }
        [Lex (@"^#[a-z]+")] void Bol () => Add ("BOL:" + YYText.Substring (1));
        [Lex (@"#[a-z]+")] void Mid () => Add ("MID:" + YYText.Substring (1));
        [Lex (@"[0-9]+(#[a-z]+;|\<[^>\n]+>#[a-z]+;|!#[a-z]+;)?")] void Num () => Add ("NUM:" + YYText);
        [Lex (@"%#[a-z]+")] void Less () { YYLess (1); Add ("LESS"); }
        [Lex (@"@[a-z]*")] void Set () { Add ("SETBOL"); YYSetBol (true); }
        [Lex (@"!")] void Drop () { Add ("RESET"); YYResetBuffer (); }
        [Lex (@"[a-z]+")] void Word () => Add ("WORD:" + YYText);
        [Lex (@"\n")] void Line () => Add ("NL");
        [Lex (@".")] void Other () { }
        private bool YYWrap ()
        {
            if (YYInputStackSize == 0)
            {
                return true;
            }
            YYPopInput ();
            string mode = _modes.Pop ();
            if (mode is "mid" or "nl")
            {
                YYSetBol (mode == "nl");
            }
            return false;
        }
        """;

    /// <summary>It is for the first token after the switch, also if the lexer looked past the end of the input before.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void SetBolInYYWrap (string options)
    {
        GeneratedLexer lexer = Lexer (options, Include);

        // the lexer looks past the last '\n', or finds the end at the start of a token
        CheckModes ("BOL:one NL MODE:two NL", "<MODE 0>#two\n", "#one\n");
        CheckModes ("BOL:one MODE:two", "<MODE 0>#two", "#one");
        CheckModes ("MODE:two NL", "<MODE 0>#two\n", "");
        CheckModes ("WORD:a MODE:two NL", "a<MODE 0>#two\n", "");
        Check (lexer, "BOL:in NL MID:out NL BOL:main", "<nl 0>#main", "<mid 1>#out\n", "#in\n");
        // without YYSetBol () in YYWrap ()
        Check (lexer, "MID:one NL BOL:two NL", "<plain 0>#two\n", "#one\n");
        Check (lexer, "BOL:one NL BOL:two NL", "<keep 0>#two\n", "#one\n");
        // a token that goes on after the input
        CheckModes ("WORD:abcd MODE:x", "<MODE 0>cd#x", "ab");
        // text that is left of the input, before the first token of the next one
        CheckModes ("NUM:1 MID:in MODE:two", "<MODE 0>#two", "1#in");
        CheckModes ("NUM:1 MID:in NL MODE:two", "<MODE 0>#two", "1#in\n");
        CheckModes ("LESS MID:in MODE:two", "<MODE 0>#two", "%#in");
        CheckModes ("NUM:1#in; MODE:two", "<MODE 0>n;#two", "1#i");
        // that text can read another input, which can end at the same place
        CheckModes ("NUM:1 BOL:one NL MID:in MODE:two", "<MODE 0>#two", "1<mid 1>#in", "#one\n");
        CheckModes ("NUM:1 BOL:one NL BOL:in MODE:two", "<MODE 0>#two", "1<nl 1>#in", "#one\n");
        CheckModes ("NUM:1 BOL:one NL MODE:two", "<MODE 0>#two", "1<mid 1>", "#one\n");
        CheckModes ("NUM:1 BOL:one NL MODE:two", "<MODE 0>#two", "1<nl 1>", "#one\n");
        // the action of the last token calls YYSetBol () too, and YYWrap () comes after it
        CheckModes ("SETBOL MODE:two", "<MODE 0>#two", "@");
        CheckModes ("NUM:1 SETBOL MODE:two", "<MODE 0>#two", "1@");
        // but the action decides if the token goes on after the input
        CheckModes ("SETBOL BOL:two", "<MODE 0>b#two", "@a");
        // dropped text; all of it is only in a large buffer
        lexer.Set ("Files", new[] { "1!#in" });
        Assert.Equal ("NUM:1 RESET ", lexer.Run (new StringReader ("<nl 0>#two")));
        Assert.Equal ("NUM:1 RESET ", lexer.Run (new StringReader ("<mid 0>#two")));

        void CheckModes (string expected, string input, params string[] files)
        {
            Check (lexer, expected.Replace ("MODE", "BOL"), input.Replace ("MODE", "nl"), files);
            Check (lexer, expected.Replace ("MODE", "MID"), input.Replace ("MODE", "mid"), files);
        }
    }
}
