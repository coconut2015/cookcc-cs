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
/// The size of the lexer's buffer. A text gets one that it just fits into, up to the usual size, and an input after it that
/// is longer gets the usual one.
/// </summary>
public class BufferTest
{
    private const string Rules = """
        [Lex ("[a-z]+")] private int Word () { Tokens.Add (YYText); return 1; }
        [Lex (@"[ \n]")] void Space () { }
        [Lex ("<<EOF>>")] private int End () => 0;
        private static readonly System.Collections.Generic.List<string> Tokens = new System.Collections.Generic.List<string> ();
        private int Size => _yyBuffer == null ? 0 : _yyBuffer.Length;
        // a text of words of different lengths
        private static string Words (int length)
        {
            char[] text = new char[length];
            for (int i = 0; i < length; ++i)
            {
                text[i] = i % 7 == 3 ? ' ' : i % 11 == 5 ? '\n' : (char)('a' + i % 26);
            }
            return new string (text);
        }
        // reads to the end, and checks that the tokens are the words of the texts
        private void Read (params string[] texts)
        {
            Tokens.Clear ();
            while (YYLex () != 0)
            {
            }
            string expected = string.Join (",", string.Join (" ", texts).Split (new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            Console.Write (string.Join (",", Tokens) == expected ? $"{Size} " : "wrong tokens ");
        }

        """;

    private static readonly string[] _options = ["", "(Position = true)", "(LineMode = true)", "(Bol = true)"];

    private static void Check (string expected, string code, string rules = "")
    {
        foreach (string option in _options)
        {
            GeneratedLexer lexer = new GeneratedLexer ($$"""
                using System;
                using CookCC;

                [CookCCOption{{option}}]
                public partial class Lexer
                {
                {{Rules}}
                private string Where => {{(option.Contains ("Position") ? "$\"@{YYLine}:{YYColumn}:{YYOffset}\"" : "\"\"")}};
                {{(option.Contains ("Bol") ? "[Lex (\"^b\")] private void LineStart () { Tokens.Add (\"^\"); }" : "")}}
                {{rules}}
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    {{code}}
                }
                }
                """);

            Assert.Equal (expected, lexer.Run (TextReader.Null).TrimEnd ());
        }
    }

    [Fact]
    public void TextsAroundTheLimits ()
    {
        Check ("1 2 3 4 4095 4096 4096 4096 4096", """
            foreach (int length in new[] { 0, 1, 2, 3, 4094, 4095, 4096, 4097, 20000 })
            {
                lexer = new Lexer ();
                lexer.YYSetInput (Words (length));
                lexer.Read (Words (length));
            }
            """);
    }

    /// <summary>One token that is the whole text needs a longer buffer only if the text is longer than the usual one.</summary>
    [Fact]
    public void OneToken ()
    {
        Check ("6 4096 6144 13824", """
            foreach (int length in new[] { 5, 4095, 4096, 10000 })
            {
                lexer = new Lexer ();
                lexer.YYSetInput (new string ('x', length));
                lexer.Read (new string ('x', length));
            }
            """);
    }

    /// <summary>A reader does not say how long it is.</summary>
    [Fact]
    public void Reader ()
    {
        Check ("4096", """
            lexer.YYSetInput (new System.IO.StringReader ("ab"));
            lexer.Read ("ab");
            """);
    }

    [Fact]
    public void SizeThatWasSet ()
    {
        Check ("8 8 3 3 8 5000", """
            lexer.YYSetBufferSize (8);
            lexer.YYSetInput (Words (100));
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.YYSetInput (Words (100));
            lexer.YYSetBufferSize (8);
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.YYSetInput ("ab");
            lexer.YYSetBufferSize (8);
            lexer.Read ("ab");

            // not more than the text needs, and the size that was set for the next one
            lexer = new Lexer ();
            lexer.YYSetBufferSize (8);
            lexer.YYSetInput ("ab");
            lexer.Read ("ab");
            lexer.YYReset ();
            lexer.YYSetInput (new System.IO.StringReader (Words (100)));
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.YYSetBufferSize (5000);
            lexer.YYSetInput (Words (20000));
            lexer.Read (Words (20000));
            """);
    }

    /// <summary>The buffer stays for another input, and gets the usual size if that is longer.</summary>
    [Fact]
    public void AnotherInput ()
    {
        Check ("3 3 4096 4096 3 4096", """
            foreach (string text in new[] { "ab", "c", Words (50), "ab" })
            {
                lexer.YYReset ();
                lexer.YYSetInput (text);
                lexer.Read (text);
            }

            lexer = new Lexer ();
            lexer.YYSetInput ("ab");
            lexer.Read ("ab");
            lexer.YYReset ();
            lexer.YYSetInput (new System.IO.StringReader (Words (20000)));
            lexer.Read (Words (20000));
            """);
    }

    /// <summary>The first text is never read, so the buffer is made for the second input.</summary>
    [Fact]
    public void AnotherInputBeforeTheFirstToken ()
    {
        Check ("21 4096 4096", """
            lexer.YYSetInput ("ab");
            lexer.YYSetInput (Words (20));
            lexer.Read (Words (20));

            lexer = new Lexer ();
            lexer.YYSetInput ("ab");
            lexer.YYSetInput (new System.IO.StringReader ("x"));
            lexer.Read ("x");

            lexer = new Lexer ();
            lexer.YYSetInput ("ab");
            lexer.YYPushInput (new System.IO.StringReader ("x"));
            lexer.Read ("x");
            """);
    }

    [Fact]
    public void DroppedBuffer ()
    {
        Check ("ab 4096", """
            lexer.YYSetInput ("ab cd");
            lexer.YYLex ();
            Console.Write (lexer.YYText + " ");
            lexer.YYResetBuffer ();
            lexer.YYSetInput (Words (50));
            lexer.Read (Words (50));
            """);
    }

    /// <summary>The second text needs a longer buffer, which must not change where its tokens are.</summary>
    [Fact]
    public void Positions ()
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System;
            using CookCC;

            [CookCCOption (Position = true)]
            public partial class Lexer
            {
            {{Rules}}
            public static void Run (Lexer lexer, System.IO.TextReader input)
            {
                lexer.YYSetInput ("abcd");
                lexer.Read ("abcd");
                lexer.YYReset ();
                lexer.YYSetInput ("a\nbc\n\nde fg\nh");
                while (lexer.YYLex () != 0)
                {
                    Console.Write ($"{lexer.YYText} {lexer.YYLine}:{lexer.YYColumn}@{lexer.YYOffset}, ");
                }
                Console.Write (lexer.Size);
            }
            }
            """);

        Assert.Equal ("5 a 1:1@0, bc 2:1@2, de 4:1@6, fg 4:4@9, h 5:1@12, 4096", lexer.Run (TextReader.Null));
    }

    /// <summary>A long text in the middle of a short one, and what is left of the short one after it.</summary>
    [Theory]
    [InlineData ("Words (20000)", "4096")]
    [InlineData ("\"x\"", "6")]
    public void PushedInput (string text, string size)
    {
        Check (size, $$"""
            lexer.YYSetInput ("ab cd");
            Tokens.Clear ();
            lexer.YYLex ();
            lexer.YYPushInput ({{text}});
            while (lexer.YYLex () != 0)
            {
            }
            Console.Write (string.Join (",", Tokens) == string.Join (",", ("ab " + {{text}} + " cd").Split (new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                ? lexer.Size : "wrong tokens");
            """, """
            protected bool YYWrap ()
            {
                if (YYInputStackSize == 0)
                {
                    return true;
                }
                YYPopInput ();
                return false;
            }
            """);
    }

    /// <summary>A token that goes on in the next input, which is longer than the first one.</summary>
    [Fact]
    public void WrappedInput ()
    {
        Check ("4096", """
            lexer.YYSetInput ("ab");
            lexer.Read ("ab" + Words (20000));
            """, """
            private bool _last;
            protected bool YYWrap ()
            {
                if (_last)
                {
                    return true;
                }
                _last = true;
                YYSetInput (Words (20000));
                return false;
            }
            """);
    }

    /// <summary>
    /// A buffer that is left from a shorter text must not read less of the next one: what is in the buffer stays when an action
    /// sets another input, and goes when it drops the buffer.
    /// </summary>
    [Fact]
    public void ReadsAhead ()
    {
        Check ("oldnew,,olderthingsnew,,", """
            foreach (string text in new[] { "#old", "!old", "#olderthings", "!olderthings" })
            {
                lexer = new Lexer ();
                lexer.YYSetInput ("ab");
                while (lexer.YYLex () != 0)
                {
                }
                lexer.YYReset ();
                lexer.YYSetInput (text);
                Tokens.Clear ();
                while (lexer.YYLex () != 0)
                {
                }
                Console.Write (string.Join (",", Tokens) + ",");
            }
            """, """
            [Lex ("#")] private void Set () { YYSetInput ("new"); }
            [Lex ("!")] private void Drop () { YYResetBuffer (); }
            """);
    }

    [Fact]
    public void PopBeforeTheFirstToken ()
    {
        Check ("2 2 4096", """
            lexer.YYSetInput ("a");
            lexer.YYPushInput ("b");
            lexer.YYPopInput ();
            lexer.Read ("a");

            lexer = new Lexer ();
            lexer.YYSetInput ("a");
            lexer.YYPushInput ("b");
            lexer.YYPopInput ();
            lexer.YYSetBufferSize (8);
            lexer.Read ("a");

            lexer = new Lexer ();
            lexer.YYSetInput (new System.IO.StringReader ("a"));
            lexer.YYPushInput ("b");
            lexer.YYPopInput ();
            lexer.Read ("a");
            """);
    }

    /// <summary>The buffer grows in the middle of a match that then goes back to a shorter token.</summary>
    [Fact]
    public void BackupWhenTheBufferGrows ()
    {
        foreach (string option in _options)
        {
            GeneratedLexer lexer = new GeneratedLexer ($$"""
                using System;
                using CookCC;

                [CookCCOption{{option}}]
                public partial class Lexer
                {
                [Lex ("a")] [Lex ("abc")] [Lex ("[a-z]")] private int Text () => 1;
                [Lex ("<<EOF>>")] private int End () => 0;
                private bool _last;
                protected bool YYWrap ()
                {
                    if (_last)
                    {
                        return true;
                    }
                    _last = true;
                    YYSetInput ("xyz");
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.YYSetInput ("zab");
                    while (lexer.YYLex () != 0)
                    {
                        Console.Write (lexer.YYText + " ");
                    }
                    Console.Write (lexer._yyBuffer!.Length);
                }
                }
                """);

            Assert.Equal ("z a b x y z 4096", lexer.Run (TextReader.Null));
        }
    }

    /// <summary>
    /// A text gives the same tokens as a reader, whose buffer always has the usual size, whatever the actions do with the
    /// inputs.
    /// </summary>
    [Fact]
    public void SameAsReader ()
    {
        Check ("same", """
            for (int seed = 0; seed < 3000; ++seed)
            {
                string text = Script (seed, false);
                string reader = Script (seed, true);
                if (text != reader)
                {
                    Console.Write ($"seed {seed}: {text} but with a reader: {reader}");
                    return;
                }
            }
            Console.Write ("same");
            """, """
            private Random _random = null!;
            private bool _isReader;
            private int _inputs;
            private string Next ()
            {
                char[] text = new char[_random.Next (_random.Next (2) == 0 ? 4 : 30)];
                for (int i = 0; i < text.Length; ++i)
                {
                    text[i] = "aaabbbccc \n#!<>"[_random.Next (15)];
                }
                ++_inputs;
                return new string (text);
            }
            private void Set ()
            {
                string text = Next ();
                if (_isReader) YYSetInput (new System.IO.StringReader (text)); else YYSetInput (text);
            }
            private void Push ()
            {
                string text = Next ();
                if (_isReader) YYPushInput (new System.IO.StringReader (text)); else YYPushInput (text);
            }
            [Lex ("[#]")] private void SetAction () { Tokens.Add ("#" + Where); if (_inputs < 20) Set (); }
            [Lex ("[!]")] private void DropAction () { Tokens.Add ("!" + Where); YYResetBuffer (); }
            [Lex ("[<]")] private void PushAction () { Tokens.Add ("<" + Where); if (_inputs < 20) Push (); }
            [Lex ("[>]")] private void PopAction () { Tokens.Add (">" + Where); if (YYInputStackSize > 0) YYPopInput (); }
            protected bool YYWrap ()
            {
                if (YYInputStackSize > 0)
                {
                    YYPopInput ();
                    return false;
                }
                if (_inputs < 20 && _random.Next (3) > 0)
                {
                    Set ();
                    return false;
                }
                return true;
            }
            private static string Script (int seed, bool isReader)
            {
                Tokens.Clear ();
                Lexer lexer = new Lexer { _random = new Random (seed), _isReader = isReader };
                if (seed % 3 > 0)
                {
                    lexer.YYSetBufferSize (seed % 3 == 1 ? 8 : 1);
                }
                for (int i = 0; i < 3; ++i)
                {
                    lexer._inputs = 0;
                    lexer.YYReset ();
                    lexer.Set ();
                    while (lexer.YYLex () != 0)
                    {
                        Tokens.Add (lexer.Where);
                    }
                    Tokens.Add ("end");
                }
                return string.Join (",", Tokens);
            }
            """);
    }
}
