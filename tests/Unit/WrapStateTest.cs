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
/// <c>Begin ()</c> in <c>YyWrap ()</c> is for the first token of the next input, and a token that began before keeps its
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
                void Add (string name) => Console.Write (name.Replace ("INITIAL", "I") + ":" + YyText ().Replace ("\n", "NL") + " ");
                bool YyWrap () { ++_wraps; {{wrap}} }
                // gives one character at a time, and fails once before the second one
                private sealed class Failing (string text) : System.IO.TextReader
                {
                    private int _at;
                    private bool _failed;
                    public override int Read (char[] buffer, int index, int count)
                    {
                        if (_at == 1 && !_failed)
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
                    lexer.SetInput (input);
                    while (true)
                    {
                        try
                        {
                            lexer.YyLex ();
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
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps > 1) return true; SetInput (\"aa\"); Begin (S); return false;");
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
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps > 1) return true; SetInput (\"3a\"); Begin (S); return false;");
        Check (lexer, "12", "I:123 S:a S:");
        lexer = Lexer (options, bol, "if (_wraps > 2) return true; SetInput (_wraps == 1 ? \"2\" : \"3a\"); if (_wraps == 2) Begin (S); return false;");
        Check (lexer, "1", "I:123 S:a S:");
    }

    /// <summary><<EOF>> has no characters, so it is matched in the new state too.</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void LastInput (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "Begin (S); return true;");
        Check (lexer, "", "S:");
        Check (lexer, "1", "I:1 S:");
        Check (lexer, "1\n", "I:1 I:NL S:");
    }

    /// <summary>
    /// Text that YyPopInput () brings back comes before the end of its input, however much of it was in the buffer. There is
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
                [Lex ("<")] void Push () => YyPushInput ("b");
                [Lex ("[a-z]")] void Letter () => Console.Write ("I:" + YyText () + " ");
                [Lex ("[a-z]", State = "S")] void Other () => Console.Write ("S:" + YyText () + " ");
                [Lex ("<<EOF>>")] int End () { Console.Write ("I:"); return 0; }
                [Lex ("<<EOF>>", State = "S")] int OtherEnd () { Console.Write ("S:"); return 0; }
                bool YyWrap ()
                {
                    if (YyInputStackSize () > 0)
                    {
                        YyPopInput ();
                        return false;
                    }
                    Begin (S);
                    return true;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input);
                    lexer.YyLex ();
                }
            }
            """);
        Check (lexer, "<a", "I:b I:a S:");
        Check (lexer, "<ac", "I:b I:a I:c S:");
        Check (lexer, "<<a", "I:b I:b I:a S:");
        // the lexer finds the end, and calls YyWrap (), before the action of the <
        Check (lexer, "<", "S:b S:");
    }

    /// <summary>
    /// Text that YyPopInput () brings back is used before more is read: an input such as the console would wait for it.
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
                [Lex ("<")] void Push () => YyPushInput ("b");
                [Lex ("[a-z;]")] void Letter () => Console.Write (YyText () + " ");
                bool YyWrap ()
                {
                    if (YyInputStackSize () == 0)
                    {
                        return true;
                    }
                    YyPopInput ();
                    return false;
                }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (new Reader (input));
                    lexer.YyLex ();
                }
            }
            """);
        Assert.Equal ("READ b a READ ; READ ", lexer.Run (new StringReader ("<a;")));
    }

    /// <summary>
    /// The lexer finds the end after 12, but the token is only 1. YyWrap () was called then, so the 2 is in the new state, and
    /// a Begin () in the action of the 1 comes later.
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
                [Lex ("1(23)?")] void One () => Console.Write ("I:" + YyText () + " ");
                [Lex ("5(67)?")] void Five () { Console.Write ("I:" + YyText () + " "); Begin (T); }
                [Lex (".")] void Any () => Console.Write ("I:" + YyText () + " ");
                [Lex (".", State = "S")] void AnyS () => Console.Write ("S:" + YyText () + " ");
                [Lex (".", State = "T")] void AnyT () => Console.Write ("T:" + YyText () + " ");
                bool YyWrap () { Begin (S); return true; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    lexer.SetInput (input);
                    lexer.YyLex ();
                }
            }
            """);
        Check (lexer, "12", "I:1 S:2");
        Check (lexer, "124", "I:1 I:2 I:4");
        Check (lexer, "56", "I:5 T:6");
    }

    /// <summary>YyPopInput () and SetInput () in YyWrap () with Begin ().</summary>
    [Theory]
    [MemberData (nameof (Options))]
    public void PopInput (string options, string bol)
    {
        GeneratedLexer lexer = Lexer (options, bol, "if (_wraps == 1) { YyPushInput (\"\"); SetInput (\"1\"); return false; } "
            + "if (YyInputStackSize () == 0) return true; YyPopInput (); SetInput (\"a\"); Begin (S); return false;");
        Check (lexer, "", "I:1 S:a S:");
    }

    /// <summary>The order of Begin () and SetBol () does not matter, and an exception of the next input changes nothing.</summary>
    [Theory]
    [InlineData ("compressed", true)]
    [InlineData ("compressed", false)]
    [InlineData ("ecs", true)]
    [InlineData ("ecs", false)]
    public void BeginAndSetBol (string table, bool bol)
    {
        string options = $"LexerTable = \"{table}\", Bol = true";
        string setBol = $"SetBol ({(bol ? "true" : "false")});";
        string first = bol ? "S^:a" : "S:a";
        foreach (string calls in new[] { "Begin (S); " + setBol, setBol + " Begin (S);" })
        {
            GeneratedLexer lexer = Lexer (options, "^", $"if (_wraps > 1) return true; SetInput (\"aa\"); {calls} return false;");
            Check (lexer, "", first + " S:a S:");
            Check (lexer, "\n", $"I:NL {first} S:a S:");
            Check (lexer, "1", $"I:1 {first} S:a S:");
        }
        GeneratedLexer failing = Lexer (options, "^", $"if (_wraps > 1) return true; SetInput (new Failing (\"aa\")); {setBol} Begin (S); return false;");
        Check (failing, "", $"THROWN {first} S:a S:");
    }
}
