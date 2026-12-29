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

/// <summary>What CookCC's own lexer tests do not cover: what is different in C#, tokens, and mistakes of the caller.</summary>
public class LexerTest
{
    private const string Rest = "[Lex (@\".|\\n\")] void Other () => Console.Write ($\"({YyText ()})\"); ";

    private static GeneratedLexer Lexer (string members, string options = "")
    {
        return new GeneratedLexer ("using System; using CookCC; namespace N { [CookCCOption (" + options
            + ")] public partial class Lexer { " + members + " } }");
    }

    // Writes the results of YyLex () until it gives 0.
    private const string Loop = """
        public static void Run (Lexer lexer, System.IO.TextReader input)
        {
            lexer.SetInput (input);
            int token;
            do
            {
                token = lexer.YyLex ();
                Console.Write (token + ":" + (lexer.YyValue () ?? "null") + " ");
            }
            while (token != 0);
        }
        """;

    // ---- tokens ----

    /// <summary>With values from 256, YyLex () gives the values of the enum, whatever CookCC's own numbers are.</summary>
    [Theory]
    [InlineData ("")]
    [InlineData (" : ulong")]
    public void TokensAreTheValuesOfTheEnum (string type)
    {
        GeneratedLexer lexer = Lexer ($$"""
            [CookCCToken] enum T{{type}} { A = 1000, @int = 300, C = 2147483647 }
            [Lex ("a", Token = T.A)] void A () { }
            [Lex ("i", Token = T.@int)] string I () => "i";
            [Lex ("[c0]")] T C () => YyText () == "c" ? T.C : 0;
            [Lex ("n")] int N () => 77;
            [Lex (@"\+", Token = '+')] int Plus () => 5;
            [Lex ("é", Token = '\u00e9')] T? Null () => null;
            [Lex (" ")] void Space () { }
            """ + Loop);

        Assert.Equal ("1000:null 300:i 2147483647:null 77:null 43:5 1000:null 233:null 0:null ", lexer.Run (new StringReader ("a ic n+aé")));
        Assert.Equal ("43:5 0:null ", lexer.Run (new StringReader ("+0")));
    }

    /// <summary>YyLex () of a lexer alone needs such values; with a parser, the parser gets CookCC's numbers.</summary>
    [Fact]
    public void TokensWithOtherValues ()
    {
        GeneratedLexer lexer = Lexer ("""
            [CookCCToken] enum T { A, B = -5 }
            [Lex ("a", Token = T.A)] void A () { }
            [Lex ("b")] T B () => T.B;
            [Lex ("a?")] void Unused () { }
            [Lex ("c")] T Wrong () => (T)7;
            [Rule ("r", "A B")] void R () { }
            public static void Run (Lexer lexer, System.IO.TextReader input)
            {
                lexer.SetInput (input);
                Console.Write (lexer.YyLex () + " " + lexer.YyLex () + " ");
                lexer.YyLex ();
            }
            """);

        Assert.Equal ("256 257 InvalidOperationException: An action returned 7, which is not a token.", lexer.Run (new StringReader ("abc")));
    }

    // ---- the end of the input ----

    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void NulCharacters (string table)
    {
        string source = "[Lex (\"a+\")] void A () => Console.Write (YyLength ()); [Lex (@\"\\0b\")] void NulB () => Console.Write (\"B\"); "
            + "[Lex (@\"\\0\")] void Nul () => Console.Write (\"N\"); [Lex (\"<<EOF>>\", Token = \"$\")] void End () => Console.Write (\"$\");";
        GeneratedLexer lexer = Lexer (source + Rest, $"LexerTable = \"{table}\"");

        foreach (int size in new[] { 1, 2, 3, 4, 100 })
        {
            Assert.Equal ("N2NBN1NN$", lexer.Run (new StringReader ("\0aa\0\0b\0a\0\0"), size));
            Assert.Equal ("3N$", lexer.Run (new StringReader ("aaa\0"), size));
        }
    }

    [Fact]
    public void EmptyInput ()
    {
        Assert.Equal ("0:null ", Lexer (Rest + Loop).Run (new StringReader ("")));
        Assert.Equal ("$0:null ", Lexer (Rest + "[Lex (\"<<EOF>>\", Token = \"$\")] void End () => Console.Write ('$');" + Loop)
            .Run (new StringReader ("")));
    }

    /// <summary>In Java this action would be called again and again.</summary>
    [Fact]
    public void ActionAtTheEndWithoutATokenEndsTheInput ()
    {
        GeneratedLexer lexer = Lexer (Rest + "[Lex (\"<<EOF>>\")] void End () => Console.Write (\"$ \");" + Loop);

        Assert.Equal ("(a)$ 0:null ", lexer.Run (new StringReader ("a")));
    }

    [Fact]
    public void ActionAtTheEndCanGoOn ()
    {
        GeneratedLexer lexer = Lexer (Rest + """
            private int _ends;
            [Lex ("<<EOF>>")]
            void End ()
            {
                Console.Write ("$");
                switch (++_ends)
                {
                    case 1: SetInput ("b"); break;
                    case 2: YyPushInput ("c"); break;
                    case 3: YyPopInput (); break;
                    case 4: Begin (LAST); break;
                }
            }
            [Lex ("<<EOF>>", State = "LAST", Token = "$")] void Last () => Console.Write ("!");
            """);

        Assert.Equal ("(a)$(b)$(c)$$!", lexer.Run (new StringReader ("a")));
    }

    /// <summary>A token can go on in the next input, also when the first one was read with a small buffer.</summary>
    [Fact]
    public void TokenAcrossInputsInYyWrap ()
    {
        GeneratedLexer lexer = Lexer ("""
            private int _wraps;
            [Lex ("[a-z]+")] void Word () => Console.Write ($"{YyText ()} {YyInputName ()}:{YyLine ()}:{YyColumn ()}-{YyEndLine ()}:{YyEndColumn ()} ");
            [Lex ("[ \n]+")] void Space () { }
            private bool YyWrap ()
            {
                // no token while the lexer reads
                Console.Write ($"<{YyText ()}>");
                if (++_wraps > 2)
                {
                    return true;
                }
                SetInput (_wraps == 1 ? "" : "cd\nef", "in" + _wraps);
                return false;
            }
            """, "Position = true");

        foreach (int size in new[] { 1, 2, 5, 100 })
        {
            Assert.Equal ("<><>abcd :1:1-1:3 <>ef in2:2:1-2:3 <>", lexer.Run (new StringReader ("ab"), size));
        }
    }

    // ---- the text ----

    /// <summary>The text is gone with the buffer. In Java, it would be an exception or other text.</summary>
    [Fact]
    public void TextAfterTheInputChanged ()
    {
        GeneratedLexer lexer = Lexer (Rest + """
            [Lex ("<(?<name>[a-z]+)>")]
            void Include ()
            {
                string name = YyText ("name");
                YyPushInput (name);
                Console.Write ($"[{YyText ()}{YyLength ()}]");
                YyText ("name");
            }
            """);

        Assert.Equal ("[6]ArgumentException: The current token has no group name. (Parameter 'name')",
            lexer.Run (new StringReader ("<abcd>")));
    }

    [Fact]
    public void LongToken ()
    {
        string text = new string ('x', 100_000);

        Assert.Equal (text + "!", Lexer ("[Lex (\"x+\")] void X () => Echo (); [Lex (\"!\")] void End () => Echo ();").Run (new StringReader (text + "!")));
    }

    [Fact]
    public void LoneSurrogates ()
    {
        GeneratedLexer lexer = Lexer ("[Lex (\".\")] void Any () => Console.Write (YyLength ());"
            + "[Lex (@\"[\\ud800-\\udfff]\")] void Half () => Console.Write (\"h\");");

        foreach (int size in new[] { 1, 2, 3, 100 })
        {
            Assert.Equal ("2h1h2h", lexer.Run (new StringReader ("😀\ud83da\ude00😀\ud83d"), size));
        }
    }

    // ---- mistakes ----

    [Theory]
    [InlineData ("YyPopInput ()", "InvalidOperationException: There is no input to go back to.")]
    [InlineData ("YyPopLexerState ()", "InvalidOperationException: There is no lexer state to go back to.")]
    [InlineData ("YyText (\"x\")", "ArgumentException: The current token has no group x. (Parameter 'name')")]
    [InlineData ("YyLess (2)", "ArgumentOutOfRangeException: The current token is shorter. (Parameter 'length')\nActual value was 2.")]
    [InlineData ("Begin (1)", "ArgumentOutOfRangeException: There is no such lexer state. (Parameter 'state')\nActual value was 1.")]
    [InlineData ("Begin (\"X\")", "ArgumentException: There is no lexer state X. (Parameter 'state')")]
    [InlineData ("SetBufferSize (9)", "InvalidOperationException: The buffer is in use.")]
    [InlineData ("SetInput ((string)null!)", "ArgumentNullException: Value cannot be null. (Parameter 's')")]
    public void Misuse (string call, string message)
    {
        GeneratedLexer lexer = Lexer ($"[Lex (\"a\")] void A () => {call}; {Rest}");

        Assert.Equal (message, lexer.Run (new StringReader ("ab")).ReplaceLineEndings ("\n"));
    }

    /// <summary>The token of an action that throws is read, and the next call goes on after it.</summary>
    [Fact]
    public void ActionThatThrows ()
    {
        GeneratedLexer lexer = Lexer (Rest + """
            [Lex ("a\n")] void A () => throw new FormatException ();
            public static void Run (Lexer lexer, System.IO.TextReader input)
            {
                lexer.SetInput (input);
                try
                {
                    lexer.YyLex ();
                }
                catch (FormatException)
                {
                    Console.Write ("caught ");
                }
                lexer.YyLex ();
                Console.Write ($" {lexer.GetLineNumber ()} {lexer.YyLine ()}:{lexer.YyColumn ()}");
            }
            """.Replace ("\"a\\n\"", "@\"a\\n\""), "LineMode = true, Position = true");

        Assert.Equal ("(x)caught (b) 2 2:2", lexer.Run (new StringReader ("xa\nb")));
    }

    /// <summary>Names of the user that the generated code has for itself, and types that hide those of .NET.</summary>
    [Fact]
    public void NamesOfTheUser ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using CookCC;
            namespace N { class ReadOnlySpan { } class Math { } namespace System { class String { } }
            [CookCCOption]
            public partial class Lexer
            {
                [Lex ("a")] void state () => global::System.Console.Write (next ());
                [Lex ("b")] void at () => Echo ();
                [Lex ("c(?<to>.)d")] void @switch () => global::System.Console.Write (YyText ("to"));
                int next () => 7;
                int buffer () => 8;
            } }
            """);

        Assert.Equal ("7bx", lexer.Run (new StringReader ("abcxd")));
    }

    /// <summary>
    /// The position of a token does not change when its action changes the input. The next token starts in the new input.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void PositionAfterTheActionChangedTheInput (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System; using CookCC;
            [CookCCOption (Position = true, LexerTable = "{{table}}")]
            public partial class Lexer
            {
                [Lex ("<push>")] void Push () { Print (); YyPushInput ("x\ny", "in"); Print (); }
                [Lex ("<twice>")] void Twice () { Print (); YyPushInput ("x", "in"); YyPushInput ("y", "deep"); Print (); }
                [Lex ("<set>")] void Set () { Print (); SetInput ("z", "next"); Print (); }
                [Lex ("[a-z]")] void Letter () => Print ();
                [Lex (@"\n")] void Line () { }
                bool YyWrap ()
                {
                    if (YyInputStackSize () == 0)
                    {
                        return true;
                    }
                    YyPopInput ();
                    return false;
                }
                void Print () => Console.Write ($"{YyInputName ()}:{YyLine ()}:{YyColumn ()}@{YyOffset ()}-{YyEndLine ()}:{YyEndColumn ()}@{YyEndOffset ()} ");
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input, "f");
                    lexer.YyLex ();
                }
            }
            """);

        foreach (int size in new[] { 1, 2, 3, 4096 })
        {
            Assert.Equal ("f:1:1@0-1:2@1 f:2:1@2-2:7@8 f:2:1@2-2:7@8 in:1:1@0-1:2@1 in:2:1@2-2:2@3 f:2:7@8-2:8@9 ",
                lexer.Run (new StringReader ("a\n<push>b"), size));
            Assert.Equal ("f:1:1@0-1:8@7 f:1:1@0-1:8@7 deep:1:1@0-1:2@1 in:1:1@0-1:2@1 f:1:8@7-1:9@8 ",
                lexer.Run (new StringReader ("<twice>b"), size));
            Assert.Equal ("f:1:1@0-1:6@5 f:1:1@0-1:6@5 next:1:1@0-1:2@1 ", lexer.Run (new StringReader ("<set>"), size));
        }
        // the b is in the buffer already, and still from the old input
        Assert.Equal ("f:1:1@0-1:6@5 f:1:1@0-1:6@5 f:1:6@5-1:7@6 next:1:1@0-1:2@1 ", lexer.Run (new StringReader ("<set>b")));
    }

    /// <summary>
    /// YyLess () and YyResetBuffer () in an action, also after SetInput (): what is given back is still from the old input,
    /// and what is dropped is not a part of the token, but counts for the next one.
    /// </summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void PositionOfShorterTokensAndDroppedText (string table)
    {
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System; using CookCC;
            [CookCCOption (Position = true, LexerTable = "{{table}}")]
            public partial class Lexer
            {
                [Lex ("abc")] void Less () { Print (); SetInput ("z", "next"); Print (); YyLess (1); Print (); }
                [Lex (@"a\nc")] void Lines () { Print (); SetInput ("y", "one"); SetInput ("z", "two"); YyLess (2); Print (); YyLess (1); Print (); }
                [Lex ("<drop>")] void Drop () { YyResetBuffer (); Print (); YyResetBuffer (); Print (); }
                [Lex ("<both>")] void Both () { SetInput ("z", "next"); YyResetBuffer (); Print (); }
                [Lex ("<push>")] void Push () { YyResetBuffer (); YyPushInput ("x", "in"); Print (); }
                [Lex ("[a-z]")] void Letter () => Print ();
                [Lex (@"\n")] void Line () { }
                [Lex ("<<EOF>>")] int End () { Console.Write ("end "); Print (); return 0; }
                bool YyWrap ()
                {
                    if (YyInputStackSize () == 0)
                    {
                        return true;
                    }
                    YyPopInput ();
                    return false;
                }
                void Print () => Console.Write ($"{YyInputName ()}:{YyLine ()}:{YyColumn ()}@{YyOffset ()}-{YyEndLine ()}:{YyEndColumn ()}@{YyEndOffset ()} ");
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input, "f");
                    lexer.YyLex ();
                }
            }
            """);

        // nothing of the input "one" was read
        foreach (int size in new[] { 1, 2, 3, 4096 })
        {
            Assert.Equal ("f:1:1@0-1:4@3 f:1:1@0-1:4@3 f:1:1@0-1:2@1 f:1:2@1-1:3@2 f:1:3@2-1:4@3 next:1:1@0-1:2@1 end next:1:2@1-1:2@1 ",
                lexer.Run (new StringReader ("abc"), size));
            Assert.Equal ("f:1:1@0-2:2@3 f:1:1@0-2:1@2 f:1:1@0-1:2@1 f:2:1@2-2:2@3 two:1:1@0-1:2@1 end two:1:2@1-1:2@1 ",
                lexer.Run (new StringReader ("a\nc"), size));
        }
        // the rest is in the buffer
        Assert.Equal ("f:1:1@0-1:4@3 f:1:1@0-1:4@3 f:1:1@0-1:2@1 f:1:2@1-1:3@2 f:1:3@2-1:4@3 f:1:4@3-1:5@4 next:1:1@0-1:2@1 end next:1:2@1-1:2@1 ",
            lexer.Run (new StringReader ("abcd")));
        Assert.Equal ("f:1:1@0-1:7@6 f:1:1@0-1:7@6 end f:2:2@9-2:2@9 ", lexer.Run (new StringReader ("<drop>b\nc")));
        Assert.Equal ("f:1:1@0-1:7@6 f:1:1@0-1:7@6 end f:1:7@6-1:7@6 ", lexer.Run (new StringReader ("<drop>")));
        Assert.Equal ("f:1:1@0-1:7@6 next:1:1@0-1:2@1 end next:1:2@1-1:2@1 ", lexer.Run (new StringReader ("<both>b\nc")));
        Assert.Equal ("f:1:1@0-1:7@6 in:1:1@0-1:2@1 end f:2:2@9-2:2@9 ", lexer.Run (new StringReader ("<push>b\nc")));
    }

    /// <summary>Reset () drops what is left of the old input, so the position is at the start of the new one.</summary>
    [Fact]
    public void PositionAfterReset ()
    {
        GeneratedLexer lexer = new GeneratedLexer ("""
            using System; using CookCC;
            [CookCCOption (Position = true)]
            public partial class Lexer
            {
                [Lex ("[a-z]+")] int Word () => 1;
                [Lex (@"[ \n]")] void Space () { }
                void Print () => Console.Write ($"{YyInputName ()}:{YyLine ()}:{YyColumn ()}@{YyOffset ()} ");
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput ("ab cd", "first");
                    lexer.YyLex ();
                    lexer.SetInput ("\nef", "second");
                    lexer.Reset ();
                    lexer.Print ();
                    lexer.YyLex ();
                    lexer.Print ();
                    lexer.Reset ();
                    lexer.Print ();
                }
            }
            """);

        Assert.Equal ("second:1:1@0 second:2:1@1 second:1:1@0 ", lexer.Run (new StringReader ("")));
    }
}
