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
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tests.Unit;

/// <summary>
/// Lexers with random patterns, compared with a slow matcher that follows CookCC's documentation and has no tables: the
/// longest match wins, then the first rule, and "r/s" gives the longest r whose rest is an s. One class has many lexer
/// states with patterns of their own, so that one run of CookCC tests many lexers. Set COOKCC_RANDOM to a range
/// of seeds, such as 1-100, to try others.
/// </summary>
public class RandomPatternTest
{
    private const int States = 25;
    private const int Inputs = 40;

    // The characters of the patterns and the inputs: some with other cases, a surrogate pair and one with the same first half.
    private static readonly string[] _characters = ["a", "b", "c", "A", "B", "C", "k", "K", "\u212a", "é", "É", " ", "\n", "😀", "😁"];

    public static TheoryData<int, string> Seeds
    {
        get
        {
            TheoryData<int, string> seeds = [];
            int[] range = (Environment.GetEnvironmentVariable ("COOKCC_RANDOM") ?? "1-3").Split ('-')
                .Select (n => int.Parse (n, CultureInfo.InvariantCulture)).ToArray ();
            foreach (int seed in Enumerable.Range (range[0], range[1] - range[0] + 1))
            {
                seeds.Add (seed, "compressed");
                seeds.Add (seed, "ecs");
            }
            return seeds;
        }
    }

    [Theory]
    [MemberData (nameof (Seeds))]
    public void SameAsTheSlowMatcher (int seed, string table)
    {
        Random random = new Random (seed);
        Rule[][] states = Enumerable.Range (0, States).Select (_ => Rules (random, seed % 3 > 0)).ToArray ();
        StringBuilder code = new StringBuilder ();
        for (int state = 0; state < States; ++state)
        {
            for (int i = 0; i < states[state].Length; ++i)
            {
                string pattern = SymbolDisplay.FormatLiteral (states[state][i].ToString (), true);
                string noCase = states[state][i].NoCase ? ", NoCase = true" : "";
                code.Append ($"[Lex ({pattern}, State = \"S{state}\"{noCase})] void R{state}_{i} () => Console.Write (\"[{i}:\" + YYText + \"]\");\n");
            }
        }
        string options = seed % 2 == 0 ? ", Position = true" : "";
        GeneratedLexer lexer = new GeneratedLexer ($$"""
            using System; using CookCC;
            [CookCCOption (LexerTable = "{{table}}"{{options}})]
            public partial class Lexer
            {
                public static string State { get; set; } = "";
                public static string? Text { get; set; }
                public static void Run (Lexer lexer, System.IO.TextReader input)
                {
                    if (Text == null) lexer.YYSetInput (input); else lexer.YYSetInput (Text);
                    lexer.YYBegin (State);
                    lexer.YYLex ();
                }
                {{code}}
            }
            """);

        for (int state = 0; state < States; ++state)
        {
            lexer.Set ("State", "S" + state);
            for (int i = 0; i < Inputs; ++i)
            {
                string input = Input (random);
                string expected = Read (states[state], input);
                lexer.Set ("Text", input);
                Check (0);
                lexer.Set ("Text", null!);
                foreach (int size in new[] { 0, 1, 2, 5 })
                {
                    Check (size);
                }

                void Check (int size)
                {
                    string found = lexer.Run (new StringReader (input), size);
                    if (expected == found)
                    {
                        return;
                    }
                    string rules = string.Join ("\n", states[state].Select (r => (r.NoCase ? "NoCase " : "") + r));
                    Assert.Fail ($"""
                        seed {seed}, {table}, state {state}, buffer size {size}
                        rules:
                        {rules}
                        input:    {Show (input)}
                        expected: {Show (expected)}
                        found:    {Show (found)}
                        """);
                }
            }
        }
    }

    private static string Show (string text) => SymbolDisplay.FormatLiteral (text, true);

    private static T Pick<T> (Random random, params T[] choices) => choices[random.Next (choices.Length)];

    private static string Input (Random random)
    {
        string[] some = Enumerable.Range (0, 3).Select (_ => Pick (random, _characters)).ToArray ();
        StringBuilder text = new StringBuilder ();
        for (int length = random.Next (20); length > 0; --length)
        {
            // also a half of a surrogate pair
            text.Append (random.Next (40) == 0 ? Pick (random, "\ud83d", "\ude00") : random.Next (3) == 0 ? Pick (random, _characters) : Pick (random, some));
        }
        return text.ToString ();
    }

    // ---- the slow matcher ----

    // What a lexer with these rules prints.
    private static string Read (Rule[] rules, string text)
    {
        StringBuilder output = new StringBuilder ();
        int position = 0;
        while (position < text.Length)
        {
            int longest = 0;
            int length = 0;
            int best = -1;
            for (int i = 0; i < rules.Length; ++i)
            {
                (int all, int token) = rules[i].Match (text, position);
                if (all > longest)
                {
                    (longest, length, best) = (all, token, i);
                }
            }
            if (best < 0)
            {
                output.Append (text[position++]);
                continue;
            }
            output.Append ('[').Append (best).Append (':').Append (text, position, length).Append (']');
            position += length;
        }
        return output.ToString ();
    }

    private sealed record Rule (bool IsAtLineStart, Node Pattern, Node? Trail, bool IsAtLineEnd, bool NoCase)
    {
        // Gets the length of the longest match with and without the trailing context, or 0.
        public (int All, int Token) Match (string text, int start)
        {
            if (IsAtLineStart && start > 0 && text[start - 1] != '\n')
            {
                return (0, 0);
            }
            Node? trail = IsAtLineEnd ? Node.LineFeed : Trail;
            int all = 0;
            int token = 0;
            foreach (int end in Pattern.Ends (text, start, NoCase))
            {
                int last = trail == null ? end : trail.Ends (text, end, NoCase).DefaultIfEmpty (-1).Max ();
                if (last > all || (last == all && end > token))
                {
                    (all, token) = (last, end);
                }
            }
            return all == 0 ? (0, 0) : (all - start, token - start);
        }

        public override string ToString ()
        {
            return (IsAtLineStart ? "^" : "") + Pattern + (Trail == null ? "" : "/" + Trail) + (IsAtLineEnd ? "$" : "");
        }
    }

    /// <summary>A part of a pattern.</summary>
    /// <param name="Text">how it is written.</param>
    /// <param name="Level">0 for a choice, 1 for a sequence and 2 for what an operator can follow.</param>
    /// <param name="Ends">gets where its matches from a position can end, each once; the last argument is NoCase.</param>
    private sealed record Node (string Text, int Level, Func<string, int, bool, IEnumerable<int>> Ends)
    {
        public static readonly Node LineFeed = Character ("\\n", c => c == "\n");

        // One character, as the predicate for the text of it and whether the case matters says.
        public static Node Character (string text, Func<string, bool, bool> matches) => new Node (text, 2, (input, position, noCase) =>
        {
            if (position == input.Length)
            {
                return [];
            }
            bool isPair = position + 1 < input.Length && char.IsSurrogatePair (input[position], input[position + 1]);
            string character = input.Substring (position, isPair ? 2 : 1);
            // nothing here matches half of a pair
            return (isPair || !char.IsSurrogate (character[0])) && matches (character, noCase) ? [position + character.Length] : [];
        });

        public static Node Character (string text, Func<string, bool> matches) => Character (text, (c, _) => matches (c));

        public string At (int level) => Level >= level ? Text : $"({Text})";

        public override string ToString () => Text;
    }

    // ---- random rules ----

    // A lexer without any "^" does not keep track of the starts of lines.
    private static Rule[] Rules (Random random, bool hasLineStarts)
    {
        return Enumerable.Range (0, 1 + random.Next (5)).Select (_ =>
        {
            bool isTrail = random.Next (4) == 0;
            return new Rule (hasLineStarts && random.Next (6) == 0, NotEmpty (random), isTrail ? NotEmpty (random) : null,
                !isTrail && random.Next (8) == 0, random.Next (5) == 0);
        }).ToArray ();
    }

    // A token cannot be empty, or the lexer would not go on.
    private static Node NotEmpty (Random random)
    {
        Node node = Any (random, 3);
        return node.Ends ("", 0, false).Any () ? Sequence (node, One (random)) : node;
    }

    private static Node Any (Random random, int depth)
    {
        if (depth == 0 || random.Next (4) == 0)
        {
            return One (random);
        }
        switch (random.Next (8))
        {
            case 0 or 1 or 2:
                return Sequence (Any (random, depth - 1), Any (random, depth - 1));
            case 3 or 4:
                return Choice (Any (random, depth - 1), Any (random, depth - 1));
            case 5:
                Node same = Any (random, depth - 1);
                return new Node ($"(?i:{same})", 2, (input, position, _) => same.Ends (input, position, true));
            default:
                (string text, int least, int most) = Pick (random, ("*", 0, 99), ("+", 1, 99), ("?", 0, 1), ("{2}", 2, 2), ("{1,3}", 1, 3), ("{2,}", 2, 99));
                return Repeat (Any (random, depth - 1), text, least, most);
        }
    }

    private static Node Sequence (Node first, Node second)
    {
        return new Node (first.At (1) + second.At (1), 1, (input, position, noCase) =>
            first.Ends (input, position, noCase).SelectMany (p => second.Ends (input, p, noCase)).Distinct ().ToArray ());
    }

    private static Node Choice (Node first, Node second)
    {
        return new Node (first + "|" + second, 0, (input, position, noCase) =>
            first.Ends (input, position, noCase).Union (second.Ends (input, position, noCase)).ToArray ());
    }

    private static Node Repeat (Node node, string text, int least, int most)
    {
        return new Node (node.At (2) + text, 2, (input, position, noCase) =>
        {
            HashSet<int> ends = [];
            HashSet<int> now = [position];
            for (int i = 0; i <= most && now.Count > 0; ++i)
            {
                // nothing new comes after a round without new ends
                if (i >= least && now.Count (ends.Add) == 0)
                {
                    break;
                }
                now = now.SelectMany (p => node.Ends (input, p, noCase)).ToHashSet ();
            }
            return ends.ToArray ();
        });
    }

    private static Node One (Random random)
    {
        string character = Pick (random, _characters);
        switch (random.Next (8))
        {
            case 0:
                return Node.Character (".", c => c != "\n");
            case 1:
                return Node.Character ("(?s:.)", _ => true);
            case 2 or 3:
                string[] some = Enumerable.Range (0, 1 + random.Next (3)).Select (_ => Pick (random, _characters)).ToArray ();
                bool isNegated = random.Next (2) == 0;
                return Node.Character ($"[{(isNegated ? "^" : "")}{string.Concat (some.Select (Escape))}]",
                    (c, noCase) => some.Any (s => Same (s, c, noCase)) != isNegated);
            case 4:
                return Node.Character ("[a-c]", (c, noCase) => c is "a" or "b" or "c" || (noCase && c is "A" or "B" or "C"));
            case 5:
                return Node.Character (character == "\n" ? "\\n" : $"\"{character}\"", (c, noCase) => Same (character, c, noCase));
            default:
                return Node.Character (Escape (character), (c, noCase) => Same (character, c, noCase));
        }
    }

    private static string Escape (string character) => character switch
    {
        "\n" => "\\n",
        " " => "\\x20",
        "😁" => "\\u{1f601}",
        _ => character
    };

    private static bool Same (string first, string second, bool noCase)
    {
        return first == second || (noCase && Lower (first) == Lower (second));
    }

    private static string Lower (string character) => character switch
    {
        "A" => "a",
        "B" => "b",
        "C" => "c",
        "K" or "\u212a" => "k",
        "É" => "é",
        _ => character
    };
}
