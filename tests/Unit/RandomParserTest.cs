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

namespace CookCC.Tests.Unit;

/// <summary>
/// Parsers with random rules, compared with a slow parser that follows our documentation and has no tables: it finds the same
/// inputs correct, and the actions get the same values from symbols, options, lists, choices and groups. Grammars with a
/// conflict are left out, since the tables then choose. Set COOKCC_RANDOM to a range of seeds, such as 1-100, to try others.
/// </summary>
public class RandomParserTest
{
    // without a conflict, for each seed
    private const int Grammars = 4;
    private const string Tokens = "abcde";

    private static readonly string[] _types = ["string", "V", "int", "Node"];

    public static TheoryData<int> Seeds
    {
        get
        {
            int[] range = (Environment.GetEnvironmentVariable ("COOKCC_RANDOM") ?? "1-3").Split ('-')
                .Select (n => int.Parse (n, CultureInfo.InvariantCulture)).ToArray ();
            return new TheoryData<int> (Enumerable.Range (range[0], range[1] - range[0] + 1));
        }
    }

    [Theory]
    [MemberData (nameof (Seeds))]
    public void SameAsTheSlowParser (int seed)
    {
        Random random = new Random (seed);
        int tested = 0;
        for (int i = 0; tested < Grammars; ++i)
        {
            Grammar grammar = new Grammar (random);
            if (!grammar.IsFinite)
            {
                continue;
            }
            string[] inputs = [.. Inputs (3), .. Enumerable.Range (0, 60).Select (_ => grammar.Sentence (random)).Where (t => t.Length <= 7)];
            string[] results = inputs.Select (grammar.Parse)
                .TakeWhile (t => !t.StartsWith ("ambiguous", StringComparison.Ordinal)).ToArray ();
            if (results.Length < inputs.Length)
            {
                // it has a conflict, and this saves a run of CookCC
                continue;
            }
            GeneratedLexer lexer = new GeneratedLexer (grammar.ToString ());
            if (lexer.Messages.Any (m => m.Contains ("COOKCC110") || m.Contains ("COOKCC111")))
            {
                continue;
            }
            ++tested;
            string expected = string.Concat (results.Select (t => t + "\n"));
            string found = lexer.Run (new StringReader (string.Join ("\n", inputs)));
            if (expected != found)
            {
                string[] left = expected.Split ('\n');
                string[] right = found.Split ('\n');
                int line = Enumerable.Range (0, left.Length + 1).First (n => n >= left.Length || n >= right.Length || left[n] != right[n]);
                Assert.Fail ($"seed {seed}, grammar {i}\n{grammar}\ninput:    {(line < inputs.Length ? inputs[line] : "none")}\nexpected: {(line < left.Length ? left[line] : "no more")}\nfound:    "
                    + (line < right.Length ? right[line] : found));
            }
        }
    }

    private static IEnumerable<string> Inputs (int length)
    {
        return length == 0 ? [""] : Inputs (length - 1).SelectMany (t => t.Length == length - 1 ? [t, .. Tokens.Select (c => t + c)] : new[] { t });
    }

    // ---- the grammar ----

    // A part of a rule. Kind: a token, a symbol, an operator, parentheses, or a choice; each part of a choice is a group.
    private sealed record Part (char Kind, string Name, Part[] Parts)
    {
        public override string ToString () => Kind switch
        {
            't' => $"'{Name}'",
            's' => Name,
            '(' => $"({string.Join (" ", Parts.AsEnumerable ())})",
            '|' => $"({string.Join (" | ", Parts.Select (p => string.Join (" ", p.Parts.AsEnumerable ())))})",
            _ => Parts[0].ToString () + Kind,
        };
    }

    private sealed record Rule (int Id, string Name, Part[] Parts);

    private sealed class Grammar
    {
        private readonly List<Rule> _rules = [];
        private readonly Dictionary<string, string> _typeOf = [];
        private readonly Dictionary<string, int> _shortest = [];

        // what a symbol can be from one place of the input to another; no more than two values, as more say nothing new
        private readonly Dictionary<(string Name, int Start, int End), HashSet<string>> _found = [];
        // what was found with that for a part; with the last of the key, for a list that can be empty
        private readonly Dictionary<(Part Part, int Start, int End, bool IsRest), string[]> _known = [];
        private string _input = "";

        public Grammar (Random random)
        {
            string[] names = ["s", "x", "y", "z"];
            names = names[..random.Next (1, 5)];
            foreach (string name in names)
            {
                _typeOf[name] = _types[random.Next (_types.Length)];
            }
            foreach (string name in names)
            {
                for (int count = random.Next (1, 4); count > 0; --count)
                {
                    Part[] parts = Sequence (random, names, 2, random.Next (6) == 0 ? 0 : random.Next (1, 4));
                    if (random.Next (8) == 0)
                    {
                        parts = [Choice (random, names, 1)];
                    }
                    _rules.Add (new Rule (_rules.Count, name, parts));
                }
            }
            bool more = true;
            while (more)
            {
                more = false;
                foreach (Rule rule in _rules)
                {
                    int length = Shortest (rule.Parts);
                    if (length < _shortest.GetValueOrDefault (rule.Name, 1000))
                    {
                        _shortest[rule.Name] = length;
                        more = true;
                    }
                }
            }
        }

        public bool IsFinite => _rules.TrueForAll (r => _shortest.ContainsKey (r.Name));

        private static Part[] Sequence (Random random, string[] names, int depth, int count)
        {
            return Enumerable.Range (0, count).Select (_ => One (random, names, depth)).ToArray ();
        }

        private static Part Choice (Random random, string[] names, int depth)
        {
            return new Part ('|', "", Enumerable.Range (0, random.Next (2, 4))
                .Select (_ => new Part ('(', "", Sequence (random, names, depth, random.Next (1, 3)))).ToArray ());
        }

        private static Part One (Random random, string[] names, int depth)
        {
            int kind = random.Next (depth == 0 ? 6 : 12);
            return kind switch
            {
                < 4 => new Part ('t', Tokens[random.Next (Tokens.Length)].ToString (), []),
                < 6 => new Part ('s', names[random.Next (names.Length)], []),
                < 9 => new Part ("?*+"[random.Next (3)], "", [Inner (random, names, depth - 1)]),
                9 => new Part ('(', "", Sequence (random, names, depth - 1, random.Next (1, 3))),
                _ => Choice (random, names, depth - 1),
            };
        }

        // what comes before an operator
        private static Part Inner (Random random, string[] names, int depth)
        {
            return random.Next (3) switch
            {
                0 => One (random, names, 0),
                1 => new Part ('(', "", Sequence (random, names, depth, random.Next (1, 4))),
                _ => Choice (random, names, depth),
            };
        }

        // ---- the code ----

        // The types of the values that a part gives: one for each symbol.
        private IEnumerable<string> Types (Part part)
        {
            switch (part.Kind)
            {
                case 't':
                    return ["string"];
                case 's':
                    return [_typeOf[part.Name]];
                case '(':
                    return part.Parts.SelectMany (Types);
                case '|':
                    return ["object?"];
                case '?':
                    string[] types = Types (part.Parts[0]).ToArray ();
                    return [types.Length > 1 ? "ASTNode?" : types[0].TrimEnd ('?') + "?"];
                default:
                    return ["ASTListNode"];
            }
        }

        public override string ToString ()
        {
            StringBuilder code = new StringBuilder ();
            foreach (Rule rule in _rules)
            {
                string[] types = rule.Parts.SelectMany (Types).ToArray ();
                string text = string.Join (" ", rule.Parts.Select (p => p.ToString ()));
                string values = string.Concat (types.Select ((_, i) => $" + Show (p{i})"));
                string result = $"\"R{rule.Id}(\"{values} + \")\"";
                string type = _typeOf[rule.Name];
                result = type switch { "V" => $"new V ({result})", "int" => $"Add ({result})", "Node" => $"new Node ({result})", _ => result };
                code.Append ($"    [Rule (\"{rule.Name}\", \"{text}\")] {type} R{rule.Id} ({string.Join (", ", types.Select ((t, i) => $"{t} p{i}"))}) => {result};\n");
            }
            return $$"""
                using System; using System.Collections.Generic; using System.Linq; using CookCC;
                public readonly record struct V (string Text);
                public sealed record Node (string Text);
                [CookCCOption (ParserTable = "{{(_rules.Count % 2 == 0 ? "ecs" : "compressed")}}")]
                public partial class Lexer
                {
                    private static readonly List<string> _texts = new List<string> ();
                    private string _result = "";
                    private static int Add (string text) { _texts.Add (text); return _texts.Count - 1; }
                    private static string Show (object? value) => value switch
                    {
                        null => "null",
                        string text => text,
                        V v => "V:" + v.Text,
                        Node n => "N:" + n.Text,
                        int i => "I:" + _texts[i],
                        ASTListNode list => "{" + string.Concat (list.Select (Show)) + "}",
                        ASTNode node => "[" + string.Concat (node.Select (Show)) + "]",
                        _ => throw new Exception (value.GetType ().Name),
                    } + ";";
                    public static void Run (Lexer parser, System.IO.TextReader input)
                    {
                        foreach (string line in input.ReadToEnd ().Split ('\n'))
                        {
                            parser.YYReset ();
                            parser.YYSetInput (line);
                            int result = parser.YYParse ();
                            Console.Write ((result == 0 ? parser._result : "!") + "\n");
                        }
                    }
                    private bool YYParseError (int token) => true;
                    [Lex ("a", Token = 'a')] [Lex ("b", Token = 'b')] [Lex ("c", Token = 'c')] [Lex ("d", Token = 'd')] [Lex ("e", Token = 'e')] [Lex (".|\\n", Token = 'z')] [Lex ("<<EOF>>", Token = "$")] string Text () => YYText;
                    [Rule ("start", "s")] void Start ({{_typeOf["s"]}} s) => _result = Show (s);
                {{code}}
                }
                """.Replace ("[CookCCOption (", "[CookCCOption (Start = \"start\", ");
        }

        // ---- the slow parser ----

        /// <summary>Parses an input.</summary>
        /// <returns>what the generated parser prints for it.</returns>
        public string Parse (string input)
        {
            _input = input;
            _found.Clear ();
            _known.Clear ();
            for (int length = 0; length <= input.Length; ++length)
            {
                // a symbol can be another one of the same length
                for (bool more = true; more;)
                {
                    more = false;
                    for (int start = 0; start + length <= input.Length; ++start)
                    {
                        foreach (Rule rule in _rules)
                        {
                            (string, int, int) key = (rule.Name, start, start + length);
                            string prefix = _typeOf[rule.Name] switch { "V" => "V:", "int" => "I:", "Node" => "N:", _ => "" };
                            foreach (string values in Sequence (rule.Parts, 0, start, start + length).ToArray ())
                            {
                                if (!_found.TryGetValue (key, out HashSet<string>? results))
                                {
                                    _found.Add (key, results = []);
                                }
                                if (results.Count < 2 && results.Add ($"{prefix}R{rule.Id}({values})"))
                                {
                                    more = true;
                                    _known.Clear ();
                                }
                            }
                        }
                    }
                }
            }
            return !_found.TryGetValue (("s", 0, input.Length), out HashSet<string>? all) ? "!"
                : all.Count == 1 ? all.Single () + ";" : "ambiguous: " + string.Join (" or ", all);
        }

        // The values of some parts, each with a semicolon after it. Two different ones are enough to know that the input is
        // ambiguous, and there can be very many.
        private IEnumerable<string> Sequence (Part[] parts, int first, int start, int end)
        {
            if (first == parts.Length)
            {
                return start == end ? [""] : [];
            }
            return Enumerable.Range (start, end - start + 1).SelectMany (middle => Values (parts[first], start, middle)
                .SelectMany (v => Sequence (parts, first + 1, middle, end).Select (r => v + r))).Distinct ().Take (2).ToArray ();
        }

        private string[] Values (Part part, int start, int end) => Once (part, start, end, false, () => Find (part, start, end));

        private string[] Once (Part part, int start, int end, bool isRest, Func<IEnumerable<string>> find)
        {
            if (!_known.TryGetValue ((part, start, end, isRest), out string[]? values))
            {
                _known.Add ((part, start, end, isRest), values = find ().Distinct ().Take (2).ToArray ());
            }
            return values;
        }

        private IEnumerable<string> Find (Part part, int start, int end)
        {
            switch (part.Kind)
            {
                case 't':
                    return end == start + 1 && _input[start] == part.Name[0] ? [part.Name + ";"] : [];
                case 's':
                    return _found.TryGetValue ((part.Name, start, end), out HashSet<string>? results) ? results.Select (r => r + ";") : [];
                case '(':
                    return Sequence (part.Parts, 0, start, end);
                case '|':
                    return part.Parts.SelectMany (p => AsOne (p, start, end));
                case '?':
                    return (start == end ? ["null;"] : Array.Empty<string> ()).Concat (AsOne (part.Parts[0], start, end));
                default:
                    return List (part.Parts[0], start, end, part.Kind == '+').Select (v => "{" + v + "};");
            }
        }

        // Several values are a node, and one is itself.
        private IEnumerable<string> AsOne (Part part, int start, int end)
        {
            return Values (part, start, end).Select (v => Types (part).Count () > 1 ? $"[{v}];" : v);
        }

        private IEnumerable<string> List (Part part, int start, int end, bool needsOne)
        {
            if (start == end)
            {
                return needsOne ? Values (part, start, end) : [""];
            }
            return Enumerable.Range (start + 1, end - start).SelectMany (middle => Values (part, start, middle)
                .SelectMany (v => Once (part, middle, end, true, () => List (part, middle, end, false)).Select (r => v + r)));
        }

        // ---- sentences ----

        private int Shortest (Part[] parts) => Math.Min (1000, parts.Sum (p => p.Kind switch
        {
            't' => 1,
            's' => _shortest.GetValueOrDefault (p.Name, 1000),
            '(' => Shortest (p.Parts),
            '|' => p.Parts.Min (q => Shortest (q.Parts)),
            '+' => Shortest (p.Parts),
            _ => 0,
        }));

        /// <summary>Makes an input that is correct, or has one mistake.</summary>
        public string Sentence (Random random)
        {
            StringBuilder text = new StringBuilder ();
            int steps = 0;
            Symbol ("s", 6);
            if (text.Length > 0 && random.Next (4) == 0)
            {
                text[random.Next (text.Length)] = Tokens[random.Next (Tokens.Length)];
            }
            return text.ToString ();

            void Symbol (string name, int depth)
            {
                if (++steps > 100)
                {
                    // the input is wrong then, which is as good
                    return;
                }
                Rule[] rules = _rules.Where (r => r.Name == name).ToArray ();
                All (depth > 0 ? rules[random.Next (rules.Length)].Parts : rules.MinBy (r => Shortest (r.Parts))!.Parts, depth - 1);
            }

            void All (Part[] parts, int depth)
            {
                foreach (Part part in parts)
                {
                    switch (part.Kind)
                    {
                        case 't':
                            text.Append (part.Name);
                            break;
                        case 's':
                            Symbol (part.Name, depth);
                            break;
                        case '(':
                            All (part.Parts, depth);
                            break;
                        case '|':
                            All ((depth > 0 ? part.Parts[random.Next (part.Parts.Length)] : part.Parts.MinBy (p => Shortest (p.Parts))!).Parts, depth);
                            break;
                        default:
                            int count = (part.Kind == '+' ? 1 : 0) + (depth > 0 ? random.Next (part.Kind == '?' ? 2 : 3) : 0);
                            for (int i = 0; i < count; ++i)
                            {
                                All (part.Parts, depth);
                            }
                            break;
                    }
                }
            }
        }
    }
}
