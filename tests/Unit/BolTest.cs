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
/// Whether <c>^</c> matches after an empty token, after <c>SetBol ()</c> and across inputs, after LexerEmptyMatchTest,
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
                    lexer.SetInput (input);
                    while (lexer.YyLex () != 0)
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
            [Lex (@"\<[0-9]>")] void Push () { Add ("PUSH"); YyPushInput (Files[YyText ()[1] - '0']); }
            [Lex (@"[a-z]*/#")] void Head () { Add ("HEAD" + YyLength ()); Begin (HASH); }
            [Lex (@"!\n")] void NotBol () { Add ("NOTBOL"); SetBol (false); }
            [Lex (@"[?]/#")] void Less () { Add ("LESS"); YyLess (0); Begin (HASH2); }
            [Lex (@"\n")] void Line () => Add ("NL");
            [Lex (@".")] void Other () => Add (YyText ());
            [Lex (@"<<EOF>>")]
            void End ()
            {
                Add (YyInputStackSize () == 0 ? "EOF" : "POP");
                if (YyInputStackSize () > 0)
                {
                    YyPopInput ();
                }
            }
            [Lex (@"^#", State = "HASH")] void Bol () { Add ("BOL"); Begin (INITIAL); }
            [Lex (@"#", State = "HASH")] void Mid () { Add ("MID"); Begin (INITIAL); }
            [Lex (@"^[?]", State = "HASH2")] void Bol2 () { Add ("BOL?"); Begin (INITIAL); }
            [Lex (@"[?]", State = "HASH2")] void Mid2 () { Add ("MID?"); Begin (INITIAL); }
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
        // YyLess (0)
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

    // ---- SetBol () ----

    /// <summary>SetBol () decides, whatever the token is and wherever it is called in the action.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void SetBolInActions (string options)
    {
        GeneratedLexer lexer = Lexer (options, """
            [Lex (@"^x")] void Bol () => Add ("BOL");
            [Lex (@"0\n")] void NotBol () { Add ("JOIN"); SetBol (false); }
            [Lex (@";")] void Next () { Add ("NEXT"); SetBol (true); }
            [Lex (@"1x")] void SetLess () { SetBol (true); YyLess (1); Add ("SETLESS"); }
            [Lex (@"2x")] void LessSet () { YyLess (1); SetBol (true); Add ("LESSSET"); }
            [Lex (@"3\n")] void All () { SetBol (false); YyLess (2); Add ("ALL"); }
            [Lex (@"4\n")] void NoLine () { YyLess (1); Add ("NONL"); }
            [Lex (@"\n5")] void LineOnly () { YyLess (1); Add ("NLONLY"); }
            [Lex (@"6\n")] int Return () { SetBol (false); Add ("RETURN"); return 1; }
            [Lex (@"7\n")] void Line () { YyResetBuffer (); Add ("RESET"); }
            [Lex (@"8")] void Again () { YyLess (0); Add ("AGAIN"); Begin (S); }
            [Lex (@"9\n")] void SetAgain () { SetBol (false); YyLess (0); Add ("SETAGAIN"); Begin (S); }
            [Lex (@"\n")] void Other () => Add ("NL");
            [Lex (@".")] void Any () => Add (YyText ());
            [Lex (@"^[89]", State = "S")] void Bol2 () { Add ("BOL2"); Begin (INITIAL); }
            [Lex (@"[89]", State = "S")] void Mid2 () { Add ("MID2"); Begin (INITIAL); }
            """);

        Check (lexer, "BOL x NL BOL", "xx\nx");
        Check (lexer, "JOIN x NL BOL", "0\nx\nx");
        Check (lexer, "NEXT BOL x", ";xx");
        Check (lexer, "SETLESS BOL", "1x");
        Check (lexer, "LESSSET BOL", "2x");
        Check (lexer, "ALL x", "3\nx");
        Check (lexer, "NONL NL BOL", "4\nx");
        Check (lexer, "RETURN x NL BOL", "6\nx\nx");
        // YyLess (0) without a trailing context
        Check (lexer, "AGAIN BOL2 AGAIN MID2 NL AGAIN BOL2", "88\n8");
        Check (lexer, "SETAGAIN MID2 NL BOL", "9\nx");
        // no pattern can match text after a line end with LineMode
        Check (lexer, options.EndsWith ("true") ? "NL 5" : "NLONLY 5", "\n5");
        Assert.Equal ("RESET", lexer.Run (new StringReader ("7\n")).TrimEnd ());
    }

    /// <summary>SetBol () before the first token, and between two calls of YyLex ().</summary>
    [Fact]
    public void SetBolOutsideOfActions ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Bol = true)]
            public partial class Lexer
            {
                [Lex (@"^x")] int Bol () { Console.Write ("BOL "); return 1; }
                [Lex (@".|\n")] int Any () { Console.Write (YyText () == "\n" ? "NL " : YyText () + " "); return 1; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input);
                    lexer.SetBol (false);
                    lexer.YyLex ();
                    lexer.YyLex ();
                    lexer.SetBol (true);
                    lexer.YyLex ();
                    lexer.YyLex ();
                    lexer.SetBol (false);
                    lexer.YyLex ();
                    lexer.YyLex ();
                    lexer.YyLex ();
                }
            }
            """);

        Check (lexer, "x x BOL NL x NL BOL", "xxx\nx\nx");
    }

    /// <summary>
    /// An input or YyWrap () that throws in the middle of a token changes nothing, so the next call can go on with it.
    /// </summary>
    [Theory]
    [InlineData ("")]
    [InlineData ("private bool YyWrap () { if (Fails-- > 0) { SetBol (false); throw new FormatException (); } return true; }")]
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
                [Lex (@".|\n")] int Any () { Console.Write (YyText () == "\n" ? "NL " : YyText () + " "); return 1; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    Fails = 3;
                    lexer.SetInput (new Reader (input, WRAP));
                    for (int token = 1; token != 0; )
                    {
                        try
                        {
                            token = lexer.YyLex ();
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
    /// YyWrap () calls SetBol () at the start of a token, and the new input throws after the first character of the token. The
    /// next call still has the value of SetBol ().
    /// </summary>
    [Theory]
    [InlineData ("compressed", "", "THROWN A B", "C THROWN B B")]
    [InlineData ("compressed", "SetBol (true);", "THROWN A B", "C THROWN A B")]
    [InlineData ("compressed", "SetBol (false);", "THROWN B B", "C THROWN B B")]
    [InlineData ("ecs", "", "THROWN A B", "C THROWN B B")]
    [InlineData ("ecs", "SetBol (true);", "THROWN A B", "C THROWN A B")]
    [InlineData ("ecs", "SetBol (false);", "THROWN B B", "C THROWN B B")]
    public void ExceptionAfterYyWrap (string table, string setBol, string atStart, string afterToken)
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
                private bool YyWrap ()
                {
                    if (_isWrapped)
                    {
                        return true;
                    }
                    _isWrapped = true;
                    SetInput (new Reader ());
                    SETBOL
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input);
                    for (int token = 1; token != 0; )
                    {
                        try
                        {
                            token = lexer.YyLex ();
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

    /// <summary>IsBol () in a lexer without ^, and Reset () after everything that it has to clear.</summary>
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
                [Lex (@"0\n")] int NotBol () { SetBol (false); return Print (); }
                [Lex (@".|\n")] int Any () => Print ();
                private int Print () { Console.Write (IsBol () ? GetLineNumber () + "B " : GetLineNumber () + "M "); return 1; }
                private bool YyWrap ()
                {
                    if (_wraps-- <= 0)
                    {
                        return true;
                    }
                    SetInput ("a");
                    SetBol (true);
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    string text = input.ReadToEnd ();
                    foreach (int count in new[] { 1, 2, 3, 100 })
                    {
                        lexer.Reset ();
                        lexer._wraps = 1;
                        lexer.SetInput (text);
                        for (int i = 0; i < count && lexer.YyLex () != 0; ++i)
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
            [Lex (@"^x")] void Bol () => Add ("BOL" + GetLineNumber ());
            [Lex (@"4\n")] void NoLine () { YyLess (1); Add ("NONL" + GetLineNumber ()); }
            [Lex (@"y*/z")] void Empty () { Add ("EMPTY" + GetLineNumber ()); Begin (S); }
            [Lex (@"7")] void Drop () { YyResetBuffer (); YyPushInput ("a\n"); Add ("DROP" + GetLineNumber ()); }
            [Lex (@"6\n")] void DropLine () { YyResetBuffer (); Add ("DROP" + GetLineNumber ()); YyPushInput ("a"); }
            [Lex (@"5\n")] void Again () { YyLess (0); Add ("AGAIN" + GetLineNumber ()); Begin (T); }
            [Lex (@"8\n")] void Push () { YyPushInput ("a"); Add ("PUSH" + GetLineNumber ()); }
            [Lex (@"9\n")] int Return () { Add ("RETURN" + GetLineNumber ()); return 1; }
            [Lex (@".|\n")] void Other () => Add ("CHAR" + GetLineNumber ());
            [Lex (@"5\n", State = "T")] void Five () { Add ("FIVE" + GetLineNumber ()); Begin (INITIAL); }
            [Lex (@"z", State = "S")] void Z () { Add ("Z" + GetLineNumber ()); Begin (INITIAL); }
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

    // ---- SetBol () in YyWrap () ----

    // "<mode n>" reads the text n first. At its end, YyWrap () calls SetBol (false) for the mode "mid" and SetBol (true)
    // for "nl". A number looks ahead for more text and can leave it.
    private const string Include = """
        public static string[] Files { get; set; } = [];
        private readonly System.Collections.Generic.Stack<string> _modes = new System.Collections.Generic.Stack<string> ();
        [Lex (@"\<[a-z]+\ [0-9]>")]
        void Push ()
        {
            string[] words = YyText ().Trim ('<', '>').Split (' ');
            _modes.Push (words[0]);
            YyPushInput (Files[int.Parse (words[1])]);
            if (words[0] != "plain")
            {
                SetBol (true);
            }
        }
        [Lex (@"^#[a-z]+")] void Bol () => Add ("BOL:" + YyText ().Substring (1));
        [Lex (@"#[a-z]+")] void Mid () => Add ("MID:" + YyText ().Substring (1));
        [Lex (@"[0-9]+(#[a-z]+;|\<[^>\n]+>#[a-z]+;|!#[a-z]+;)?")] void Num () => Add ("NUM:" + YyText ());
        [Lex (@"%#[a-z]+")] void Less () { YyLess (1); Add ("LESS"); }
        [Lex (@"@[a-z]*")] void Set () { Add ("SETBOL"); SetBol (true); }
        [Lex (@"!")] void Drop () { Add ("RESET"); YyResetBuffer (); }
        [Lex (@"[a-z]+")] void Word () => Add ("WORD:" + YyText ());
        [Lex (@"\n")] void Line () => Add ("NL");
        [Lex (@".")] void Other () { }
        private bool YyWrap ()
        {
            if (YyInputStackSize () == 0)
            {
                return true;
            }
            YyPopInput ();
            string mode = _modes.Pop ();
            if (mode is "mid" or "nl")
            {
                SetBol (mode == "nl");
            }
            return false;
        }
        """;

    /// <summary>It is for the first token after the switch, also if the lexer looked past the end of the input before.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void SetBolInYyWrap (string options)
    {
        GeneratedLexer lexer = Lexer (options, Include);

        // the lexer looks past the last '\n', or finds the end at the start of a token
        CheckModes ("BOL:one NL MODE:two NL", "<MODE 0>#two\n", "#one\n");
        CheckModes ("BOL:one MODE:two", "<MODE 0>#two", "#one");
        CheckModes ("MODE:two NL", "<MODE 0>#two\n", "");
        CheckModes ("WORD:a MODE:two NL", "a<MODE 0>#two\n", "");
        Check (lexer, "BOL:in NL MID:out NL BOL:main", "<nl 0>#main", "<mid 1>#out\n", "#in\n");
        // without SetBol () in YyWrap ()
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
        // the action of the last token calls SetBol () too, and YyWrap () comes after it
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
