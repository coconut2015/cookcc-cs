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
using System.Text.RegularExpressions;

namespace CookCC.Tests.Unit;

/// <summary>
/// CookCC's LexerPositionTest: the positions of all tokens of random inputs that include each other, compared with those
/// that are counted from the inputs.
/// </summary>
public class RandomPositionTest
{
    private const string Main = "main";

    private static readonly string[] _pieces =
    [
        "ab", "c", " ", "\n", "\n\n", "\t", "\r\n", "\r", "12", "3\n", "4\nd", "%%5", "%%\n\n6", "%%",
        "<a\nb\n>", "<\n", ">", "@\nx", "@xy", "@\n\n\n", "@", ";", "#"
    ];

    private static GeneratedLexer Lexer (string table, bool isLineMode) => new GeneratedLexer ($$"""
        using System;
        using System.Collections.Generic;
        using CookCC;

        [CookCCOption (Position = true, LexerTable = "{{table}}", LineMode = {{(isLineMode ? "true" : "false")}})]
        public partial class Lexer
        {
            public static Dictionary<string, string> Inputs { get; set; } = null!;
            public static bool IsText { get; set; }

            [Lex ("[a-z]+")]
            int Word () { Token ("return"); return 1; }

            [Lex ("#end;")]
            void End ()
            {
                Token ();
                if (YyInputStackSize () > 0) Pop ();
                Print ("after", "");
            }

            // stops if the input is still there, or YyWrap () would go on for ever
            void Pop ()
            {
                int size = YyInputStackSize ();
                YyPopInput ();
                if (YyInputStackSize () != size - 1) throw new InvalidOperationException ("YyPopInput () did not remove the input.");
            }

            [Lex ("#(inner|last|f[1-3]);")]
            void Include ()
            {
                Token ();
                string name = YyText ()[1..^1];
                if (IsText) YyPushInput (Inputs[name], name); else YyPushInput (new System.IO.StringReader (Inputs[name]), name);
                Print ("after", "");
            }

            // back to one or two characters
            [Lex (@"@(.|\n){3}")]
            void Less () { YyLess (YyText ()[1] == '\n' ? 2 : 1); Token (); }

            [Lex (@"[0-9]+/\n[a-z]")]
            [Lex ("\"%%\"/(\\n)*[0-9]")]
            [Lex ("[0-9]+$")]
            int Number () { Token ("return"); return 2; }

            [Lex ("\"<\"[^>]*\">\"")]
            [Lex (@"[ \n]+")]
            [Lex (@".|\n")]
            void Other () => Token ();

            [Lex ("<<EOF>>", Token = "$")]
            void Eof () => Token ("return");

            void Token (string kind = "token") => Print (kind, YyText ());

            void Print (string kind, string text)
            {
                Console.Write ($"{kind}|{Position ()}|{text.Replace ("\n", "\\n")}\n");
            }

            string Position ()
            {
                return $"{YyInputName ()} {YyLine ()} {YyColumn ()} {YyOffset ()} {YyEndLine ()} {YyEndColumn ()} {YyEndOffset ()}";
            }

            bool YyWrap ()
            {
                if (YyInputStackSize () == 0) return true;
                Pop ();
                return false;
            }

            public static void Run (Lexer lexer, System.IO.TextReader input)
            {
                if (IsText) lexer.SetInput (Inputs["main"], "main"); else lexer.SetInput (input, "main");
                bool more;
                do
                {
                    more = lexer.YyLex () != 0;
                    // the position is still there after the call
                    lexer.Print ("call", "");
                }
                while (more);
            }
        }
        """);

    [Theory]
    [InlineData ("compressed", false)]
    [InlineData ("compressed", true)]
    [InlineData ("ecs", false)]
    [InlineData ("ecs", true)]
    public void RandomInputs (string table, bool isLineMode)
    {
        GeneratedLexer lexer = Lexer (table, isLineMode);
        for (int seed = 0; seed < 1000; ++seed)
        {
            Random random = new Random (seed);
            // "#end;" only with all characters in the buffer, since it drops the rest
            int size = new[] { 0, 1, 2, 7 }[seed % 4];
            string end = size == 0 ? "#end;" : ";";
            Check (lexer, $"seed {seed}", size, new Dictionary<string, string>
            {
                ["f3"] = Text (random),
                ["f2"] = Text (random, "#f3;", "#f3;", end),
                ["f1"] = Text (random, "#f2;", "#f3;", "#f2;", end),
                [Main] = Text (random, "#f1;", "#f2;", "#f1;", "#f3;"),
            });
        }
    }

    /// <summary>What is left of an included text keeps its position, also when it includes another one.</summary>
    [Theory]
    [InlineData ("compressed", false)]
    [InlineData ("compressed", true)]
    [InlineData ("ecs", false)]
    [InlineData ("ecs", true)]
    public void PopInputBeforeTheEnd (string table, bool isLineMode)
    {
        Check (Lexer (table, isLineMode), "inputs", 0, new Dictionary<string, string>
        {
            [Main] = "a #inner;b\nc",
            ["inner"] = "\n#end;x\n#last;y\nz",
            ["last"] = "\n\nq",
        });
    }

    private static string Text (Random random, params string[] more)
    {
        string[] pieces = [.. _pieces, .. more];
        return string.Concat (Enumerable.Range (0, random.Next (12)).Select (_ => pieces[random.Next (pieces.Length)]));
    }

    private static void Check (GeneratedLexer lexer, string test, int size, Dictionary<string, string> inputs)
    {
        lexer.Set ("Inputs", inputs);
        foreach (bool isText in new[] { false, true })
        {
            lexer.Set ("IsText", isText);
            string output = lexer.Run (new StringReader (inputs[Main]), size);
            string expected = Expect (output, inputs);

            if (expected != output)
            {
                Assert.Fail ($"{test}, buffer size {size}, text {isText}: {string.Join (", ", inputs)}\nexpected:\n{expected}\nfound:\n{output}");
            }
        }
    }

    // Writes what the output has to be. Only the texts of the tokens come from the output, and whether YyLex () returned them.
    private static string Expect (string output, Dictionary<string, string> inputs)
    {
        // the characters that are left, each with its input and offset
        Stack<(string Name, int Offset)> characters = new Stack<(string Name, int Offset)> ();
        Push (Main);
        string last = "none";
        List<string> lines = [];
        foreach (Match line in Regex.Matches (output, @"^(token|return)\|[^|]*\|(.*)$", RegexOptions.Multiline))
        {
            string kind = line.Groups[1].Value;
            string text = line.Groups[2].Value;
            last = text;
            string end = Position (Main, inputs[Main].Length);
            string start = $"{Main} {end}";
            string characterText = text.Replace ("\\n", "\n");
            string change = "";
            if (characters.TryPeek (out (string Name, int Offset) first) && inputs[first.Name][first.Offset] == '#')
            {
                // what changes the input has to be one token
                string next = string.Concat (characters.Take (7).Select (c => inputs[c.Name][c.Offset]));
                change = Regex.Match (next, "^#(inner|last|end|f[1-3]);").Value;
                if (change != "" && change != text)
                {
                    return string.Concat (lines) + $"the token {change}\n";
                }
            }
            for (int i = 0; i < characterText.Length; ++i)
            {
                if (!characters.TryPop (out (string Name, int Offset) character) || inputs[character.Name][character.Offset] != characterText[i])
                {
                    return string.Concat (lines) + $"another text than {text}\n";
                }
                (string name, int offset) = character;
                if (i == 0)
                {
                    start = $"{name} {Position (name, offset)}";
                }
                // a token ends right after its last character, which can be in another input than its first
                end = Position (name, offset + 1);
            }
            lines.Add ($"{kind}|{start} {end}|{text}\n");
            if (change != "")
            {
                // the action changes the input, and the token keeps its position
                lines.Add ($"after|{start} {end}|\n");
                // what follows "#end;" is in the buffer already, and is read all the same
                if (change != "#end;")
                {
                    Push (change[1..^1]);
                }
            }
            if (kind == "return")
            {
                lines.Add ($"call|{start} {end}|\n");
            }
        }
        // the last token is the end of the input, and everything was read
        return string.Concat (lines) + (last == "" && characters.Count == 0 ? "" : "the rest of the inputs\n");

        void Push (string name)
        {
            for (int i = inputs[name].Length - 1; i >= 0; --i)
            {
                characters.Push ((name, i));
            }
        }

        string Position (string name, int offset)
        {
            string before = inputs[name][..offset];
            return $"{before.Count (c => c == '\n') + 1} {offset - before.LastIndexOf ('\n')} {offset}";
        }
    }
}
