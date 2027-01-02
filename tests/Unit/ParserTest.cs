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
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tests.Unit;

/// <summary>What CookCC's own parser tests do not cover: what is different in C#, and mistakes of the caller.</summary>
public class ParserTest
{
    private const string Numbers = "[CookCCToken] enum T { NUMBER = 256 } [Lex (\"[0-9]+\", Token = T.NUMBER)] long Number () => long.Parse (YYText); ";
    private const string Rest = "[Lex (\"[-+*/(){};,]\")] int Character () => YYText[0]; [Lex (@\"[ \\n]+\")] [Lex (\".\")] [Lex (\"<<EOF>>\", Token = \"$\")] void Skip () { } ";
    private const string Result = "public static void Run (Lexer parser, System.IO.TextReader input) { parser.YYSetInput (input); Console.Write (\"=\" + parser.YYParse ()); } ";

    private static GeneratedLexer Parser (string members, string options = "")
    {
        return new GeneratedLexer ("using System; using System.Linq; using CookCC; namespace N { [CookCCOption (" + options
            + ")] public partial class Lexer { " + members + " } }");
    }

    private static string Run (GeneratedLexer parser, string input) => parser.Run (new StringReader (input));

    [Fact]
    public void ExampleInTheReadme ()
    {
        string readme = File.ReadAllText (Path.Combine (TestEnvironment.Parsers, "../../../README.md")).ReplaceLineEndings ("\n");
        string example = readme.Split ("```csharp\n")[1].Split ("```")[0];
        GeneratedLexer parser = new GeneratedLexer (example.Replace ("class Calculator", "class Lexer"));

        Assert.Equal ("42\n", Run (parser, "1 + 2 + 39"));
        Assert.Equal ("FormatException: - is not expected here.", Run (parser, "1 - 2"));
    }

    /// <summary>What is between two characters of a rule has a quote on each side, as a character has.</summary>
    [Theory]
    [InlineData ("'('\t')'", "()")]
    [InlineData ("'('\n')'", "()")]
    [InlineData ("'('\r')'", "()")]
    [InlineData ("'('')'", "()")]
    [InlineData ("'\\''\t'\\\\'\n'\\''", "'\\'")]
    [InlineData ("'('\t'\t'\n'\\\t'\t')'", "(\t\t)")]
    public void CharactersWithoutASpaceBetweenThem (string rule, string input)
    {
        GeneratedLexer parser = Parser ("[Lex (\".|\\n\")] int Any () => YYText[0]; [Lex (\"<<EOF>>\", Token = \"$\")] void End () { } " + Result
            + $"[Rule (\"s\", {SymbolDisplay.FormatLiteral (rule, true)})] void S () {{ }}");

        Assert.Equal ("=0", Run (parser, input));
    }

    // ---- conflicts and tables ----

    /// <summary>The first rule in the source is used, also if another rule of its symbol comes before it.</summary>
    [Theory]
    [InlineData ("compressed")]
    [InlineData ("ecs")]
    public void FirstRuleOfAConflict (string table)
    {
        const string S = "[Rule (\"s\", \"x\")] void S () => Console.Write (\"x\"); ";
        const string X = "[Rule (\"x\", \"NUMBER\")] void X () => Console.Write (\"X \"); ";
        const string Number = "[Rule (\"s\", \"NUMBER\")] void Direct () => Console.Write (\"number\"); ";
        string options = $"ParserTable = \"{table}\"";

        Assert.Equal ("X x=0", Run (Parser (Numbers + Rest + Result + S + X + Number, options), "1"));
        Assert.Equal ("number=0", Run (Parser (Numbers + Rest + Result + S + Number + X, options), "1"));
    }

    /// <summary>
    /// The state after a rule depends on the state before it: e, t and f can come at the start, after a parenthesis and after
    /// an operator. So the compressed table has a usual state for each of them and exceptions.
    /// </summary>
    [Fact]
    public void CompressedTableIsAsGoodAsTheOther ()
    {
        const string Rules = """
            [Rule ("s", "e")] void S (string e) => Console.Write (e);
            [Rule ("e", "e '+' t")] [Rule ("t", "t '*' f")] string Operator (string a, object? o, string b) => "[" + a + b + "]";
            [Rule ("e", "t")] [Rule ("t", "f")] string Pass (string a) => a;
            [Rule ("f", "'(' e ')'", Args = new[] { 2 })] string Parentheses (string e) => "(" + e + ")";
            [Rule ("f", "NUMBER")] string Number (long n) => n.ToString ();
            [Rule ("f", "'(' error ')'")] string Error () => "?";
            """;
        GeneratedLexer compressed = Parser (Numbers + Rest + Result + Rules, "ParserTable = \"compressed\"");
        GeneratedLexer ecs = Parser (Numbers + Rest + Result + Rules, "ParserTable = \"ecs\"");

        Assert.Equal ("[1([[23]4])]=0", Run (compressed, "1+(2*3+4)"));
        Assert.Equal ("[[1([2([34])])]5]=0", Run (compressed, "1*(2+(3*4))+5"));
        Assert.EndsWith ("[1?]=0", Run (compressed, "1+(2+)"));
        List<string> inputs = [""];
        for (int start = 0, length = 0; length < 5; ++length)
        {
            int end = inputs.Count;
            for (; start < end; ++start)
            {
                inputs.AddRange ("1+*()".Select (c => inputs[start] + c));
            }
        }
        Assert.Equal (3906, inputs.Count);
        Assert.All (inputs, i => Assert.Equal (Run (ecs, i), Run (compressed, i)));
    }

    // ---- int as a value, and to end the parse ----

    [Fact]
    public void IntOfTheStartSymbol ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + "[Rule (\"s\", \"NUMBER ';'\", Value = false)] int S (long n) => (int)n; ");

        Assert.Equal ("=42", Run (parser, "42;"));
        Assert.Equal ("=0", Run (parser, "0;"));
        Assert.Equal ("syntax error: unexpected end of input, expecting ';'\n=1", Run (parser, "42"));
    }

    /// <summary>What comes after it is not read, and it can be 0 too.</summary>
    [Fact]
    public void IntOfAnInnerRule ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "")] [Rule ("s", "s command ';'")] void S () { }
            [Rule ("command", "NUMBER")] void Print (long n) => Console.Write (n + " ");
            [Rule ("command", "'-' NUMBER", Value = false)] int Quit (object dash, long n) => (int)n;
            """.Replace ("(object dash, long n)", "(object? dash, long n)"));

        Assert.Equal ("1 2 =0", Run (parser, "1; 2; -0; 3;"));
        Assert.Equal ("1 2 =7", Run (parser, "1; 2; -7; 3 ) 4"));
        Assert.Equal ("1 2 =0", Run (parser, "1; 2;"));
    }

    /// <summary>An int goes on to the next rule, also 0 and in lists, and the start symbol does not return it.</summary>
    [Theory]
    [InlineData ("1+2*(3-1)+0;", "5 =0")]
    [InlineData ("0;7;", "0 7 =0")]
    [InlineData ("1;[1,2,0,3];-2147483647-1;", "1 6 -2147483648 =0")]
    // 'q' and '!' have Value = false, also next to a rule of the same method that has not
    [InlineData ("1;q5;2;", "1 =5")]
    [InlineData ("1;2+!3;4;", "1 =3")]
    [InlineData ("1;!0;2;", "1 =0")]
    public void IntAsAValue (string input, string expected)
    {
        foreach (string table in new[] { "compressed", "ecs" })
        {
            GeneratedLexer parser = Parser ("""
                [CookCCToken] enum T { NUMBER = 256, [TokenGroup (TokenType.Left)] ADD, [TokenGroup (TokenType.Left)] MUL, [TokenGroup] NEGATE }
                [Lex ("[0-9]+", Token = T.NUMBER)] int Number () => int.Parse (YYText);
                [Lex ("[+-]", Token = T.ADD)] string Add () => YYText;
                [Lex ("[*]", Token = T.MUL)] void Times () { }
                [Lex (".")] int Character () => YYText[0];
                [Lex ("<<EOF>>", Token = "$")] void End () { }
                [Rule ("s", "")] int None () => 9;
                [Rule ("s", "s e ';'", Args = new[] { 2 })] int Print (int n) { Console.Write (n + " "); return 9; }
                [Rule ("s", "s quit ';'")] int Never (int n) => n;
                [Rule ("quit", "'q' NUMBER", Args = new[] { 2 }, Value = false)]
                [Rule ("e", "'!' NUMBER", Args = new[] { 2 }, Value = false)]
                [Rule ("e", "'(' e ')'", Args = new[] { 2 })] int Same (int n) => n;
                [Rule ("e", "NUMBER")] int Leaf (int? n) => n!.Value;
                [Rule ("e", "ADD e", Args = new[] { 2 }, Precedence = T.NEGATE)] int Negate (int n) => -n;
                [Rule ("e", "e ADD e")] int Sum (int a, string add, int b) => add == "+" ? a + b : a - b;
                [Rule ("e", "e MUL e", Args = new[] { 1, 3 })] int Product (int a, int b) => a * b;
                [Rule ("e", "'[' e (',' e)* ']'", Args = new[] { 2, 3 })] int Total (int first, ASTListNode rest) => first + rest.OfType<int> ().Sum ();
                """ + Result, $"ParserTable = \"{table}\"");

            Assert.Equal (expected, Run (parser, input));
        }
    }

    /// <summary>The parser can keep an int also if no action of the lexer returns one as a value.</summary>
    [Fact]
    public void IntOfARuleOnly ()
    {
        GeneratedLexer parser = Parser ("""
            [Lex ("x", Token = 'x')] void X () { }
            [Lex ("<<EOF>>", Token = "$")] void End () { }
            [Rule ("s", "a a?")] void S (int first, int? second) => Console.Write (first + " " + (second == null));
            [Rule ("a", "'x'")] int A () => 7;
            """ + Result);

        Assert.Equal ("7 True=0", Run (parser, "x"));
        Assert.Equal ("7 False=0", Run (parser, "xx"));
    }

    [Fact]
    public void SymbolWithAnIntRuleAndAValue ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "e ';'")] void S (long n) => Console.Write (n);
            [Rule ("e", "NUMBER")] long Leaf (long n) => n;
            [Rule ("e", "'-'", Value = false)] int Stop () => 9;
            """);

        Assert.Equal ("5=0", Run (parser, "5;"));
        Assert.Equal ("=9", Run (parser, "-;"));
    }

    // ---- numbers of tokens ----

    /// <summary>CookCC numbers these tokens in another way than the enum, which has any order and large values.</summary>
    [Theory]
    [InlineData ("A = 1000, B = 300, @int = 2147483647, SKIP = 400, KEEP = 257", "int", "300=b 1000=a 2147483647=i | 300 1000 2147483647 | 257:k")]
    [InlineData ("A = 256, B, @int, SKIP, KEEP", "int", "256=a 257=b 258=i | 256 257 258 | 260:k")]
    [InlineData ("A, B = -5, @int = 7, SKIP = 1, KEEP", "T", "256=a 257=b 258=i | 256 257 258 | 260:k")]
    public void NumbersOfTokens (string tokens, string result, string expected)
    {
        string lex = result == "int" ? "[Lex (\"#\")] int Wrong () => 99999; [Lex (\"b\")] int B () => (int)T.B;" : "[Lex (\"b\")] T B () => T.B;";
        GeneratedLexer parser = Parser ($$"""
            [CookCCToken] enum T { {{tokens}} }
            [Lex ("a", Token = T.A)] void A () { }
            {{lex}}
            [Lex ("i")] T I () => T.@int;
            [Lex (" ", Token = T.SKIP)] void Space () { }
            [Lex ("k", Token = T.KEEP)] string Keep () => "k";
            [Lex ("[;x]", Token = ';')] void Semicolon () { }
            [Lex ("y", Token = 'y')] void Unused () { }
            [Lex (".|\n")] [Lex ("<<EOF>>", Token = "$")] void Skip () { }
            [Ignore (T.SKIP, Capture = new object[] { T.KEEP })] [Rule ("s", "s ';' item")] [Rule ("s", "item")] void S () { }
            [Rule ("item", "A")] [Rule ("item", "B")] [Rule ("item", "int")] void Item ()
            {
                foreach ((int token, object? value) in YYGetCapturedTerminals (1)) Console.Write (token + ":" + value + " ");
            }
            bool YYParseError (int token)
            {
                int[] expected = YYGetExpectedTokens ();
                Console.Write (token + " " + YYGetTokenName (token) + " " + YYGetSymbolName (token) + " " + YYIsUnhandledTerminal (token) + " / "
                    + string.Join (" ", expected) + " / " + string.Join (" ", expected.Select (YYGetSymbolName)) + "\n");
                return true;
            }
            """ + Result);
        string[] parts = expected.Split (" | ");
        Dictionary<string, string> numbers = parts[0].Split (' ').Select (p => p.Split ('=')).ToDictionary (p => p[1], p => p[0]);
        string names = string.Join (" ", parts[0].Split (' ').Select (p => p.Split ('=')[1] == "i" ? "int" : p.Split ('=')[1].ToUpperInvariant ()));

        Assert.Equal (parts[2] + " =0", Run (parser, "a; b;ki ; a"));
        Assert.Equal ($"59 ';' ';' False / {parts[1]} / {names}\n=1", Run (parser, "a;;"));
        Assert.Equal ($"{numbers["b"]} B B False / 0 59 / $ ';'\n=1", Run (parser, "a b"));
        Assert.Equal ("0 end of input $ False / " + parts[1] + " / " + names + "\n=1", Run (parser, ""));
        Assert.Equal ("121 'y' 'y' True / 0 59 / $ ';'\n=1", Run (parser, "ay"));
        if (result == "int")
        {
            Assert.Equal ("99999 token 99999 token 99999 True / 0 59 / $ ';'\n=1", Run (parser, "a#"));
        }
    }

    // ---- values ----

    /// <summary>Each kind of type in the fields that keep the values, also inside lists.</summary>
    [Fact]
    public void Values ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            class Node<V> { public V? Value; }
            [Rule ("s", "a b c d? d? e f* g+")] void S (long a, long? b, (long X, string Y) c, char? d, char? none, Node<DateTime> e, ASTListNode f, ASTListNode g)
            {
                Console.Write ($"{a} {b == null} {c.X}{c.Y} {d} {none == null} {e.Value.Year} {f} {g.Count}:");
                for (int i = 0; i < g.Count; ++i) Console.Write (" " + g.Get<long> (i));
                Console.Write ($" {g.Get<long> (1) + g.Get<long> (0)}");
            }
            [Rule ("a", "NUMBER")] long A (long n) => n + 1;
            [Rule ("b", "'-'")] long? B () => null;
            [Rule ("c", "NUMBER")] (long A, string B) C (long n) => (n, "c");
            [Rule ("d", "'*'")] char D () => 'd';
            [Rule ("e", "'/'")] Node<DateTime> E () => new Node<DateTime> { Value = new DateTime (2026, 1, 2) };
            [Rule ("f", "','")] [Rule ("f", "'(' f* ')'")] void F () => YYSetValue (YYGetValue (1) ?? "f");
            [Rule ("g", "NUMBER ';'")] long G (long? n) => n ?? -1;
            """);

        Assert.Equal ("2 True 2c d True 2026 [f, f] 3: 3 4 5 7=0", Run (parser, "1 - 2 * / , (,()) 3; 4; 5;"));
    }

    [Fact]
    public void NestedOperators ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "(NUMBER (',' NUMBER)*)? ';' ((NUMBER | '-')+ ';')*")] void S (ASTNode? first, object? semicolon, ASTListNode second) =>
                Console.Write ((first?.ToString () ?? "null") + " " + second);
            """);

        Assert.Equal ("[1, [, 2, , 3]] [[4, , 5], , [6], ]=0", Run (parser, "1, 2, 3; 4 - 5; 6;"));
        Assert.Equal ("null []=0", Run (parser, ";"));
    }

    /// <summary>Parentheses without an operator change nothing: each symbol inside has its own parameter.</summary>
    [Theory]
    [InlineData ("(NUMBER '-') NUMBER ';'")]
    [InlineData ("NUMBER ('-' NUMBER) ';'")]
    [InlineData ("NUMBER '-' (NUMBER ';')")]
    [InlineData ("NUMBER ('-') NUMBER ';'")]
    [InlineData ("((NUMBER) ('-' (NUMBER))) ';'")]
    [InlineData ("(NUMBER '-' NUMBER ';')")]
    public void PlainGroup (string rhs)
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + $$"""
            [Rule ("s", "{{rhs}}")] void S (long first, object? minus, long second, object? end) => Console.Write (first + " " + second);
            """);

        Assert.Equal ("1 2=0", Run (parser, "1-2;"));
    }

    /// <summary>The same inside a list and a choice: the node has the value of each symbol, and no node of its own for them.</summary>
    [Fact]
    public void PlainGroupInAGroup ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "(NUMBER ('-' NUMBER)) * ';' (',' | ('-' NUMBER) ',')")] void S (ASTListNode list, object? semicolon, object? last) =>
                Console.Write (list + " " + last);
            """);

        Assert.Equal ("[1, , 2, 3, , 4] [, 5, ]=0", Run (parser, "1-2 3-4; -5,"));
    }

    /// <summary>The class of the value says whether it is a list.</summary>
    [Theory]
    [InlineData ("(NUMBER ',')+", "1,2,", "ASTListNode 4")]
    [InlineData ("(NUMBER ',')*", "", "ASTListNode 0")]
    [InlineData ("(',' | NUMBER '-')+", ",1-", "ASTListNode 2")]
    [InlineData ("(NUMBER*)?", "1 2", "ASTListNode 2")]
    [InlineData ("(NUMBER ',')?", "1,", "ASTNode 2")]
    public void ClassOfANode (string rhs, string input, string expected)
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + $$"""
            [Rule ("s", "'*' {{rhs}} ';'")] void S (object? start, object? value) => Console.Write (value!.GetType ().Name + " " + ((ASTNode)value).Count);
            """);

        Assert.Equal (expected + "=0", Run (parser, "*" + input + ";"));
    }

    /// <summary>The generated code must not take a class of the user for the one of CookCC.</summary>
    [Fact]
    public void OwnClassNamedASTNode ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "e ';' (',' e)*")] void S (ASTNode first, object? semicolon, CookCC.ASTNode rest) =>
                Console.Write (first.Value + " " + rest.Get<ASTNode> (1).Value + " " + rest.Count);
            [Rule ("e", "NUMBER")] ASTNode E (long n) => new ASTNode { Value = n };
            } public class ASTNode { public long Value;
            """);

        Assert.Equal ("1 2 4=0", Run (parser, "1; ,2 ,3"));
    }

    /// <summary>A token that an action returned as a number has no value, even if another action gives it one.</summary>
    [Fact]
    public void TokenWithoutItsValue ()
    {
        GeneratedLexer parser = Parser (Numbers + """
            [Lex ("n")] int None () => (int)T.NUMBER;
            [Lex ("v")] int Set () { YYSetValue (7L); return (int)T.NUMBER; }
            [Rule ("s", "NUMBER")] void S (long n) => Console.Write (n);
            """ + Rest + Result);

        Assert.Equal ("3=0", Run (parser, "3"));
        Assert.Equal ("7=0", Run (parser, "v"));
        Assert.StartsWith ("InvalidOperationException: A token has no value", Run (parser, "n"));
    }

    /// <summary>The slot of a symbol is cleared when its rule is done, as in Java, so that its value can be collected.</summary>
    [Fact]
    public void StackDoesNotKeepValues ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "pair ';'")] void S ()
            {
                Console.Write (_yyStackSize + ":" + _yyStack.Skip (_yyStackSize).Concat (_yyLookaheads.Skip (_yyLookaheadCount)).Count (s => s.Token != 0 || s.Value.Get () != null));
            }
            [Rule ("pair", "NUMBER NUMBER NUMBER NUMBER")] string Pair () => "";
            """);

        Assert.Equal ("3:0=0", Run (parser, "1 2 3 4;"));
    }

    [Fact]
    public void DeepNesting ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + "[Rule (\"s\", \"e\")] void S (long n) => Console.Write (n); [Rule (\"e\", \"'(' e ')'\", Args = new[] { 2 })] long E (long n) => n + 1; [Rule (\"e\", \"\")] long None () => 0;");

        Assert.Equal ("100000=0", Run (parser, new string ('(', 100000) + new string (')', 100000)));
    }

    // ---- a parser without a lexer ----

    [Fact]
    public void ParserAlone ()
    {
        GeneratedLexer parser = Parser ("""
            [CookCCToken] enum T { WORD = 500, NUMBER = 300 }
            System.Collections.Generic.Queue<object> _tokens = new ();
            object? _last;
            int YYLex () { _last = _tokens.Count == 0 ? null : _tokens.Dequeue (); return _last switch { null => 0, string => (int)T.WORD, long => (int)T.NUMBER, _ => (char)_last }; }
            object? YYValue => _last;
            [Rule ("s", "WORD NUMBER NUMBER? ';'")] void S (string word, long number, long? other, object semicolon) => Console.Write ($"{word} {number} {other == null} {semicolon}");
            public static void Run (Lexer parser, System.IO.TextReader input)
            {
                foreach (string part in input.ReadToEnd ().Split (' ')) parser._tokens.Enqueue (long.TryParse (part, out long n) ? n : part.Length == 1 ? part[0] : part);
                Console.Write ("=" + parser.YYParse ());
            }
            """, "Position = true");

        Assert.Equal ("word 5 True ;=0", Run (parser, "word 5 ;"));
        Assert.Equal ("word 5 False ;=0", Run (parser, "word 5 6 ;"));
        Assert.Equal ("syntax error: unexpected ';', expecting NUMBER\n=1", Run (parser, "word ;"));
    }

    // ---- error recovery ----

    private const string Statements = """
        [Rule ("s", "")] [Rule ("s", "s stmt")] void S () { }
        [Rule ("stmt", "NUMBER (',' NUMBER)* ';'")] void Statement (long first, ASTListNode rest) => Console.Write (first + " " + rest + "\n");
        [Rule ("stmt", "error ';'")] void Error () => Console.Write ("error\n");
        """;

    [Theory]
    [InlineData ("1; 2, 3;", "1 []\n2 [, 3]\n=0")]
    [InlineData (", 1; 2;", "syntax error: unexpected ',', expecting ERROR\nerror\n2 []\n=0")]
    [InlineData (";", "syntax error: unexpected ';', expecting ERROR\nerror\n=0")]
    // no rule has this one, which ends the parse as in Java
    [InlineData ("1; ) ; 2;", "syntax error: unexpected ')', expecting ERROR\n=1")]
    [InlineData ("1; 2", "1 []\nsyntax error: unexpected end of input, expecting ',' or ';'\n=1")]
    [InlineData ("1, , 2, , 3; 4;", "syntax error: unexpected ',', expecting NUMBER\nerror\n4 []\n=0")]
    [InlineData ("1 1; , ; 2;", "syntax error: unexpected NUMBER, expecting ',' or ';'\nerror\nsyntax error: unexpected ',', expecting ERROR\nerror\n2 []\n=0")]
    public void Recovery (string input, string expected)
    {
        foreach (string table in new[] { "compressed", "ecs" })
        {
            GeneratedLexer parser = Parser (Numbers + Rest + Result + Statements, $"ParserTable = \"{table}\"");

            Assert.Equal (expected.Replace ("expecting ERROR", "expecting NUMBER or end of input"), Run (parser, input));
        }
    }

    [Fact]
    public void LookaheadInAnErrorRule ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            [Rule ("s", "")] [Rule ("s", "s NUMBER ';'")] void S () { }
            [Rule ("s", "s error")] void Error ()
            {
                Console.Write (YYPeekLookahead () + " ");
                YYPopLookahead ();
                YYPopLookahead ();
            }
            """);

        Assert.Equal ("syntax error: unexpected ';', expecting NUMBER or end of input\n59 InvalidOperationException: There is no token that was read but not used.",
            Run (parser, "1; ; 2;"));
    }

    [Fact]
    public void ErrorTokenFromTheLexer ()
    {
        GeneratedLexer parser = Parser (Numbers + "[Lex (\"!\", Token = \"error\")] void Bad () { } " + Rest + Result + Statements);

        Assert.Equal ("syntax error: unexpected error, expecting NUMBER or end of input\n1 []\nerror\n3 []\n=0", Run (parser, "1; ! ; 3;"));
        Assert.Equal ("syntax error: unexpected error, expecting ',' or ';'\nerror\n3 []\n=0", Run (parser, "1 ! ; 3;"));
    }

    // ---- positions ----

    [Fact]
    public void Positions ()
    {
        GeneratedLexer parser = Parser (Numbers + """
            [Lex ("@")] void Include () => YYPushInput ("7,\n8", "included");
            bool YYWrap () { if (YYInputStackSize == 0) return true; YYPopInput (); return false; }
            string Place (int arg) => $"{YYGetInputName (arg)}:{YYGetLine (arg)}:{YYGetColumn (arg)}@{YYGetOffset (arg)}-{YYGetEndLine (arg)}:{YYGetEndColumn (arg)}@{YYGetEndOffset (arg)} ";
            [Rule ("s", "empty NUMBER list empty ';'")] void S () => Console.Write (string.Concat (Enumerable.Range (0, 6).Select (Place)));
            [Rule ("empty", "")] void Empty () => Console.Write ("[" + Place (0) + "] ");
            [Rule ("list", "(',' NUMBER)*")] void List () => Console.Write ("(" + Place (0) + Place (1) + ") ");
            public static void Run (Lexer parser, System.IO.TextReader input) { parser.YYSetInput (input, "main"); Console.Write ("=" + parser.YYParse ()); }
            """ + Rest, "Position = true");

        Assert.Equal ("[main:1:1@0-1:1@0 ] (main:1:4@3-1:4@3 main:1:4@3-1:4@3 ) [main:1:4@3-1:4@3 ] "
            + "main:1:3@2-1:6@5 main:1:1@0-1:1@0 main:1:3@2-1:4@3 main:1:4@3-1:4@3 main:1:4@3-1:4@3 main:1:5@4-1:6@5 =0", Run (parser, "  5 ;"));
        Assert.Equal ("[main:1:1@0-1:1@0 ] (main:1:2@1-2:2@4 main:1:2@1-2:2@4 ) [included:2:2@4-2:2@4 ] "
            + "main:1:1@0-1:5@4 main:1:1@0-1:1@0 main:1:1@0-1:2@1 main:1:2@1-2:2@4 included:2:2@4-2:2@4 main:1:4@3-1:5@4 =0", Run (parser, "5,@;"));
        Assert.Equal ("[main:1:1@0-1:1@0 ] main: line 2, column 1: syntax error: unexpected ')', expecting ',' or ';'\n=1", Run (parser, "5\n)"));
    }

    /// <summary>
    /// A parse that starts after a token of YYLex (). The lexer reads past that token, so the switch to another input is known
    /// already, and a symbol without text at the start is where the first token is.
    /// </summary>
    [Fact]
    public void PositionOfAParseAfterAToken ()
    {
        GeneratedLexer parser = Parser ("""
            bool _wrapped;
            [Lex ("a+")] int A () => 'a';
            [Lex ("b")] int B () => 'b';
            bool YYWrap () { if (_wrapped) return true; _wrapped = true; YYSetInput ("b", "new"); return false; }
            string Place (int arg) => $"{YYGetInputName (arg)}:{YYGetLine (arg)}:{YYGetColumn (arg)}@{YYGetOffset (arg)} ";
            [Rule ("s", "empty 'b' 'b'?")] void S () => Console.Write (Place (1) + Place (2));
            [Rule ("empty", "")] void Empty () { }
            public static void Run (Lexer parser, System.IO.TextReader input)
            {
                parser.YYSetInput (input, "old");
                Console.Write ((char)parser.YYLex () + parser.YYEndOffset.ToString () + " ");
                Console.Write ("=" + parser.YYParse () + " ");
            }
            """, "Position = true");

        Assert.Equal ("a2 new:1:1@0 new:1:1@0 =0 ", Run (parser, "aa"));
        Assert.Equal ("a2 old:1:3@2 old:1:3@2 =0 ", Run (parser, "aab"));
    }

    // ---- several parses and mistakes ----

    [Fact]
    public void SecondParse ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + """
            [Rule ("s", "NUMBER ';'")] void S (long n) { if (n == 13) throw new FormatException ("13"); Console.Write (n); }
            public static void Run (Lexer parser, System.IO.TextReader input)
            {
                foreach (string text in input.ReadToEnd ().Split ('|'))
                {
                    parser.YYSetInput (text);
                    try { Console.Write ("=" + parser.YYParse () + " "); } catch (Exception ex) { Console.Write (ex.Message + " "); }
                    try { parser.YYParse (); } catch (Exception ex) { Console.Write (ex.Message + " "); }
                    parser.YYReset ();
                }
            }
            """);

        Assert.Equal ("1=0 ENDED syntax error: unexpected end of input, expecting ';'\n=1 ENDED 13 13 3=0 ENDED "
            .Replace ("ENDED", "The parse has ended. Call YYReset () before another one."), Run (parser, "1;|2|13;|3;"));
    }

    /// <summary>
    /// The input throws between its parts, and the next YYParse () goes on. Each symbol still has all captured tokens before it.
    /// A '^' calls YYReset () after the exception instead, and the next input has none of them.
    /// </summary>
    [Theory]
    [InlineData ("#a\nx;", "x[#a] ;[] =0")]
    [InlineData ("#a\n |x;", "THROWN x[#a] ;[] =0")]
    [InlineData ("#a\n |#b\nx;", "THROWN x[#a #b] ;[] =0")]
    [InlineData ("#a\n#b\n |#c\n ||#d\nx;", "THROWN THROWN THROWN x[#a #b #c #d] ;[] =0")]
    [InlineData ("#a\nx |;", "THROWN x[#a] ;[] =0")]
    [InlineData ("x #a\n |#b\n; #c\n |y;", "THROWN THROWN x[] ;[#a #b] y[#c] ;[] =0")]
    // the action of '!' throws
    [InlineData ("#a\n!#b\nx;", "THROWN x[#a #b] ;[] =0")]
    [InlineData ("#a\n |^x;", "THROWN x[] ;[] =0")]
    [InlineData ("#a\n |^#b\nx;", "THROWN x[#b] ;[] =0")]
    [InlineData ("x #a\n |^y #b\n;", "THROWN y[] ;[#b] =0")]
    public void CapturedTokensAfterAnException (string input, string expected)
    {
        foreach (string options in new[] { "", "Position = true, ParserTable = \"ecs\"" })
        {
            GeneratedLexer parser = Parser ("""
                private sealed class Parts (string text) : System.IO.TextReader
                {
                    private readonly System.Collections.Generic.Queue<string> _parts = new (text.Split ('|'));
                    private bool _isStarted;
                    public override int Read (char[] buffer, int index, int count)
                    {
                        if (_parts.Count == 0) return 0;
                        if (_isStarted) { _isStarted = false; throw new FormatException (); }
                        string part = _parts.Dequeue ();
                        _isStarted = _parts.Count > 0;
                        part.CopyTo (0, buffer, index, part.Length);
                        return part.Length > 0 ? part.Length : Read (buffer, index, count);
                    }
                }
                [CookCCToken] enum T { WORD = 256, COMMENT, SPACE }
                [Lex ("[a-z]", Token = T.WORD)] [Lex ("#[a-z]\\n", Token = T.COMMENT)] string Text () => YYText.Trim ();
                [Lex (" ", Token = T.SPACE)] void Space () { }
                [Lex (";")] int Semicolon () => ';';
                [Lex ("!")] void Fail () => throw new FormatException ();
                [Lex ("<<EOF>>", Token = "$")] void End () { }
                [Ignore (T.SPACE, Capture = new object[] { T.COMMENT })] [Rule ("s", "")] [Rule ("s", "s stmt")] void S () { }
                [Rule ("stmt", "WORD ';'")] void Statement (string word, object? semicolon) => Console.Write ($"{word}[{Captured (1)}] ;[{Captured (2)}] ");
                string Captured (int arg) => string.Join (" ", YYGetCapturedTerminals (arg).Select (t => t.Token == (int)T.COMMENT ? t.Value : "?"));
                public static void Run (Lexer parser, System.IO.TextReader input)
                {
                    string[] inputs = input.ReadToEnd ().Split ('^');
                    parser.YYSetInput (new Parts (inputs[0]));
                    while (true)
                    {
                        try
                        {
                            Console.Write ("=" + parser.YYParse ());
                            return;
                        }
                        catch (FormatException)
                        {
                            Console.Write ("THROWN ");
                            if (inputs.Length > 1)
                            {
                                parser.YYReset ();
                                parser.YYSetInput (new Parts (inputs[1]));
                            }
                        }
                    }
                }
                """, options);

            Assert.Equal (expected, Run (parser, input));
        }
    }

    /// <summary>The same with a YYLex () of the user, which throws once at each 0.</summary>
    [Fact]
    public void CapturedTokensAfterAnExceptionWithoutALexer ()
    {
        GeneratedLexer parser = Parser ("""
            private string _text = "";
            private int _place;
            int YYLex ()
            {
                if (_place == _text.Length) return 0;
                char c = _text[_place++];
                return c == '0' ? throw new FormatException () : c;
            }
            object? YYValue => _text[_place - 1];
            [Ignore (' ', Capture = new object[] { '#', '%' })] [Rule ("s", "'x'")] void S () =>
                Console.Write (string.Join (" ", YYGetCapturedTerminals (1).Select (t => t.Token + ":" + t.Value)));
            public static void Run (Lexer parser, System.IO.TextReader input)
            {
                parser._text = input.ReadToEnd ();
                while (true)
                {
                    try { Console.Write ("=" + parser.YYParse ()); return; } catch (FormatException) { Console.Write ("THROWN "); }
                }
            }
            """);

        Assert.Equal ("THROWN THROWN 35:# 37:% 35:#=0", Run (parser, "# 0%0#x"));
    }

    /// <summary>Everything that the parser calls would change the stacks under it.</summary>
    [Theory]
    [InlineData ("YYParse ()", "1;")]
    [InlineData ("YYReset ()", "1;")]
    [InlineData ("YYParse ()", "1 -")]
    [InlineData ("YYReset ()", "1 -")]
    [InlineData ("YYParse ()", "1*")]
    [InlineData ("YYReset ()", "1*")]
    public void CallsFromAnAction (string call, string input)
    {
        GeneratedLexer parser = Parser (Numbers + "[Lex (\"\\\\*\")] void Star () => Call (); void Call () { if (Calls) " + call + "; } public bool Calls = true; " + Rest + """
            [Rule ("s", "NUMBER ';'")] void S (long n) => Call ();
            bool YYParseError (int token) { Call (); return true; }
            [Rule ("s", "'*' '-'")] void Other () { }
            public static void Run (Lexer parser, System.IO.TextReader input)
            {
                parser.YYSetInput (input);
                try { parser.YYParse (); } catch (InvalidOperationException ex) { Console.Write (ex.Message); }
                parser.Calls = false;
                parser.YYReset ();
                parser.YYSetInput ("2;");
                Console.Write (" " + parser.YYParse ());
            }
            """);

        Assert.Equal ($"The parser is running, so an action cannot call {call}. 0", Run (parser, input));
    }

    [Theory]
    [InlineData ("YYGetValue (0)")]
    [InlineData ("YYGetValue (3)")]
    [InlineData ("YYGetCapturedTerminals (-1)")]
    [InlineData ("YYGetLine (3)")]
    public void WrongSymbol (string code)
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + $"[Rule (\"s\", \"u\")] void S () {{ }} [Rule (\"u\", \"NUMBER ';'\")] void U () => Console.Write ({code});", "Position = true");

        Assert.StartsWith ("ArgumentOutOfRangeException: The current rule has no such symbol.", Run (parser, "1;"));
    }

    /// <summary>The names of the user are the same as ones in our code, and the text of a rule has a line end.</summary>
    [Fact]
    public void NamesOfTheUser ()
    {
        GeneratedLexer parser = Parser (Numbers + Rest + Result + """
            int rule = 1, state = 2, value = 3, result = 4, token = 5;
            [Rule ("s", "NUMBER\n\t';' | NUMBER // ';'")] void S () { }
            """.Replace ("// ", "") + "[Rule (\"class\", \"';'\")] string @class (object? @object) => \"\" + (rule + state + value + result + token);");

        Assert.Equal ("=0", Run (parser, "1;"));
    }

    /// <summary>C# allows the constants of H&lt;int&gt; in an attribute, but not those of H&lt;T&gt;.</summary>
    [Theory]
    [InlineData ("H<int>.Token")]
    [InlineData ("H<string[]>.Token")]
    [InlineData ("H<H<int>.Token>.Token")]
    public void TokenEnumInAGenericClass (string token)
    {
        GeneratedLexer parser = new GeneratedLexer ("using System; using CookCC; public class H<T> { public enum Token { NUMBER = 256 } } "
            + $"[CookCCOption (TokenClass = typeof ({token}))] public partial class Lexer {{ [Lex (\"[0-9]+\", Token = {token}.NUMBER)] string Number () => YYText; "
            + Rest + Result + "[Rule (\"s\", \"NUMBER\")] void S (string n) => Console.Write (n); }");

        Assert.Equal ("12=0", Run (parser, "12"));
    }
}
