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
        [Lex ("[a-z]+")] private int Word () { Tokens.Add (YyText ()); return 1; }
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
            while (YyLex () != 0)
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
                lexer.SetInput (Words (length));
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
                lexer.SetInput (new string ('x', length));
                lexer.Read (new string ('x', length));
            }
            """);
    }

    /// <summary>A reader does not say how long it is.</summary>
    [Fact]
    public void Reader ()
    {
        Check ("4096", """
            lexer.SetInput (new System.IO.StringReader ("ab"));
            lexer.Read ("ab");
            """);
    }

    [Fact]
    public void SizeThatWasSet ()
    {
        Check ("8 8 3 3 8 5000", """
            lexer.SetBufferSize (8);
            lexer.SetInput (Words (100));
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.SetInput (Words (100));
            lexer.SetBufferSize (8);
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.SetInput ("ab");
            lexer.SetBufferSize (8);
            lexer.Read ("ab");

            // not more than the text needs, and the size that was set for the next one
            lexer = new Lexer ();
            lexer.SetBufferSize (8);
            lexer.SetInput ("ab");
            lexer.Read ("ab");
            lexer.Reset ();
            lexer.SetInput (new System.IO.StringReader (Words (100)));
            lexer.Read (Words (100));

            lexer = new Lexer ();
            lexer.SetBufferSize (5000);
            lexer.SetInput (Words (20000));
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
                lexer.Reset ();
                lexer.SetInput (text);
                lexer.Read (text);
            }

            lexer = new Lexer ();
            lexer.SetInput ("ab");
            lexer.Read ("ab");
            lexer.Reset ();
            lexer.SetInput (new System.IO.StringReader (Words (20000)));
            lexer.Read (Words (20000));
            """);
    }

    /// <summary>The first text is never read, so the buffer is made for the second input.</summary>
    [Fact]
    public void AnotherInputBeforeTheFirstToken ()
    {
        Check ("21 4096 4096", """
            lexer.SetInput ("ab");
            lexer.SetInput (Words (20));
            lexer.Read (Words (20));

            lexer = new Lexer ();
            lexer.SetInput ("ab");
            lexer.SetInput (new System.IO.StringReader ("x"));
            lexer.Read ("x");

            lexer = new Lexer ();
            lexer.SetInput ("ab");
            lexer.YyPushInput (new System.IO.StringReader ("x"));
            lexer.Read ("x");
            """);
    }

    [Fact]
    public void DroppedBuffer ()
    {
        Check ("ab 4096", """
            lexer.SetInput ("ab cd");
            lexer.YyLex ();
            Console.Write (lexer.YyText () + " ");
            lexer.YyResetBuffer ();
            lexer.SetInput (Words (50));
            lexer.Read (Words (50));
            """);
    }

    /// <summary>The buffer grows in the middle of the second text, which must not change where its tokens are.</summary>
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
                lexer.SetInput ("abcd");
                lexer.Read ("abcd");
                lexer.Reset ();
                lexer.SetInput ("a\nbc\n\nde fg\nh");
                while (lexer.YyLex () != 0)
                {
                    Console.Write ($"{lexer.YyText ()} {lexer.YyLine ()}:{lexer.YyColumn ()}@{lexer.YyOffset ()}, ");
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
            lexer.SetInput ("ab cd");
            Tokens.Clear ();
            lexer.YyLex ();
            lexer.YyPushInput ({{text}});
            while (lexer.YyLex () != 0)
            {
            }
            Console.Write (string.Join (",", Tokens) == string.Join (",", ("ab " + {{text}} + " cd").Split (new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                ? lexer.Size : "wrong tokens");
            """, """
            protected bool YyWrap ()
            {
                if (YyInputStackSize () == 0)
                {
                    return true;
                }
                YyPopInput ();
                return false;
            }
            """);
    }

    /// <summary>A token that goes on in the next input, which is longer than the first one.</summary>
    [Fact]
    public void WrappedInput ()
    {
        Check ("4096", """
            lexer.SetInput ("ab");
            lexer.Read ("ab" + Words (20000));
            """, """
            private bool _last;
            protected bool YyWrap ()
            {
                if (_last)
                {
                    return true;
                }
                _last = true;
                SetInput (Words (20000));
                return false;
            }
            """);
    }
}
