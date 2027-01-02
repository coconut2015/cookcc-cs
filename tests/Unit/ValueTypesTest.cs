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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>The types of values: what a parameter of a rule action takes, and how the value gets there.</summary>
public class ValueTypesTest : GrammarBuilderTest
{
    private const string Types = "class Base { } interface IThing { } class Derived : Base, IThing { } enum Color { Red } ";
    private const string Other = " [Rule (\"s\", \"x\")] void S () { }";

    private static string Grammar (string members)
    {
        // a class with a token enum cannot be generic
        string type = members.Contains ("TYPE") ? "G<TYPE> where TYPE : class" : "G";
        return "#nullable enable\n" + Types + "[CookCCOption] partial class " + type + "\n{ [Lex (\".|\\n\")] [Lex (\"<<EOF>>\", Token = \"$\")] void Skip () { } " + members + " }";
    }

    // The type of the values of x, and that of the parameter.
    [Theory]
    [InlineData ("string", "string")]
    [InlineData ("string", "object")]
    [InlineData ("string", "string?")]
    [InlineData ("string", "System.IComparable<string>")]
    [InlineData ("string[]", "System.Collections.Generic.IEnumerable<object>")]
    [InlineData ("Derived", "Base")]
    [InlineData ("Derived", "IThing")]
    [InlineData ("long", "long")]
    [InlineData ("long", "long?")]
    [InlineData ("long", "object")]
    [InlineData ("long?", "long?")]
    [InlineData ("Color", "Color")]
    [InlineData ("(long A, string B)", "(long, string)")]
    [InlineData ("(long A, string B)", "(long C, string D)?")]
    [InlineData ("System.Collections.Generic.List<Derived>", "System.Collections.Generic.IReadOnlyList<Base>")]
    [InlineData ("TYPE", "TYPE")]
    [InlineData ("dynamic", "object")]
    [InlineData ("string", "dynamic")]
    public void Takes (string value, string parameter)
    {
        Tables (Grammar ($"[Rule (\"x\", \"'x'\")] {value} X () => default!; [Rule (\"y\", \"x\")] void Y ({parameter} p) {{ }} [Rule (\"s\", \"y\")] void S () {{ }}"));
    }

    [Theory]
    [InlineData ("long", "string", "is 'long' from 'X'")]
    [InlineData ("long", "double", "is 'long' from 'X'")]
    [InlineData ("long", "System.IComparable", "is 'long' from 'X'")]
    [InlineData ("long?", "long", "is 'long?' from 'X'")]
    [InlineData ("Base", "Derived", "is 'Base' from 'X'")]
    [InlineData ("object", "string", "is 'object' from 'X'")]
    [InlineData ("TYPE", "string", "is 'TYPE' from 'X'")]
    [InlineData ("void", "string", "has no value from 'X'")]
    public void Refuses (string value, string parameter, string reason)
    {
        Assert.Equal ([$"error COOKCC070: The parameter 'p' of 'Y' is '{parameter}', but symbol 1 of the rule, x, {reason}"],
            Errors ($"[Rule (\"x\", \"'x'\")] {value} X () {(value == "void" ? "{ }" : "=> default!;")} [«Rule (\"y\", \"x\")»] void Y ({parameter} p) {{ }} [Rule (\"s\", \"y\")] void S () {{ }}"));
    }

    // Symbols with different values: the actions of x, the rest of a rule, and the parameter for it.
    [Theory]
    [InlineData ("string A () => \"\";", "Derived B () => new ();", "x", "object", null)]
    [InlineData ("Derived A () => new ();", "Base B () => new ();", "x", "Base", null)]
    [InlineData ("Derived A () => new ();", "void B () { }", "x", "Base?", null)]
    [InlineData ("Derived A () => new ();", "int B () => 1;", "x", "Base", "can be 'int' from 'B'. A parameter of type object? takes any value")]
    [InlineData ("long A () => 1;", "int B () => 1;", "x", "object", null)]
    [InlineData ("Derived A () => new ();", "void B () { }", "x", "Base", "can have no value from 'B'. Use 'Base?'")]
    [InlineData ("long A () => 1;", "void B () { }", "x", "long", "can have no value from 'B'. Use 'long?'")]
    [InlineData ("long A () => 1;", "string B () => \"\";", "x", "long", "can be 'string' from 'B'. A parameter of type object? takes any value")]
    [InlineData ("long A () => 1;", "long B () => 1;", "x?", "long", "can have no value. Use 'long?'")]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x)?", "long?", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x | 'b')", "long?", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x 'b')?", "ASTNode?", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "x*", "ASTNode", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "x+", "System.Collections.Generic.IEnumerable<object?>", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "x+", "object", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "x+", "System.Collections.Generic.List<long>", "is 'CookCC.ASTListNode'")]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x 'b')*", "ASTListNode", null)]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x 'b')?", "CookCC.ASTListNode?", "can be 'CookCC.ASTNode'. A parameter of type object? takes any value")]
    [InlineData ("long A () => 1;", "long B () => 1;", "(x | 'b' 'c')", "CookCC.ASTNode", "can be 'long' from 'A'. A parameter of type object? takes any value")]
    public void DifferentValues (string first, string second, string rhs, string parameter, string? reason)
    {
        string[] errors = Errors ($"[Rule (\"x\", \"'1'\")] {first} [Rule (\"x\", \"'2'\")] {second} [«Rule (\"y\", \"{rhs}\")»] void Y ({parameter} p) {{ }} [Rule (\"s\", \"y\")] void S () {{ }}");

        string symbol = rhs == "x" ? "x" : "a part with an operator";
        Assert.Equal (reason == null ? [] : [$"error COOKCC070: The parameter 'p' of 'Y' is '{parameter}', but symbol 1 of the rule, {symbol}, {reason}"], errors);
    }

    /// <summary>A value that is declared as one that can be null is a warning, as it is for the compiler.</summary>
    [Theory]
    [InlineData ("string?", "string", true)]
    [InlineData ("object?", "object", true)]
    [InlineData ("TYPE?", "TYPE", true)]
    [InlineData ("string?", "string?", false)]
    [InlineData ("string?", "object?", false)]
    [InlineData ("string", "string", false)]
    [InlineData ("long?", "long?", false)]
    [InlineData ("\n#nullable disable\nstring\n#nullable enable\n", "string", false)]
    [InlineData ("string?", "\n#nullable disable\nstring\n#nullable enable\n", false)]
    public void ValueThatCanBeNull (string value, string parameter, bool warns)
    {
        using TempDirectory temp = new TempDirectory ();
        (XtxFile? tables, string[] messages) = Build (temp, Grammar (
            $"[Rule (\"x\", \"'x'\")] {value} X () => default; [Rule (\"s\", \"x\")] void Y ({parameter} p) {{ }}"));

        Assert.NotNull (tables);
        IEnumerable<string> found = messages.Where (m => !m.Contains ("warning COOKCC1")).Select (m => m[(m.IndexOf (' ') + 1)..]);
        Assert.Equal (warns ? [$"warning COOKCC074: The parameter 'p' of 'Y' is '{parameter}', but symbol 1 of the rule, x, can be null: it is '{value}' from 'X'"] : [], found);
    }

    [Fact]
    public void Tokens ()
    {
        string lexer = "[CookCCToken] enum T { A = 256, B, C } [Lex (\"a\", Token = T.A)] string A () => \"\"; [Lex (\"b\", Token = T.A)] long B () => 1; [Lex (\"c\")] T C () => T.C; [Lex (\"d\", Token = 'd')] int D () => 1; ";

        Assert.Empty (Errors (lexer + "[Rule (\"x\", \"A C B 'd' 'e'\")] void X (object a, object? c, string? b, int d, long? e) { }" + Other));
        Assert.Equal (["error COOKCC070: The parameter 'a' of 'X' is 'string', but symbol 1 of the rule, A, can be 'long' from 'B'. A parameter of type object? takes any value"],
            Errors (lexer + "[«Rule (\"x\", \"A C\")»] void X (string a) { }" + Other));
        Assert.Equal (["error COOKCC070: The parameter 'c' of 'X' is 'string', but symbol 1 of the rule, C, has no value"],
            Errors (lexer + "[«Rule (\"x\", \"C\")»] void X (string c) { }" + Other));
        Assert.Equal (["error COOKCC070: The parameter 'e' of 'X' is 'object', but symbol 1 of the rule, '\\n', has no value"],
            Errors (lexer + "[«Rule (\"x\", \"'\\\\n'\")»] void X (object e) { }" + Other));
        Assert.Equal (["error COOKCC070: The parameter 'e' of 'X' is 'string', but symbol 1 of the rule, error, has no value"],
            Errors (lexer + "[«Rule (\"x\", \"error\")»] void X (string e) { }" + Other));
    }

    /// <summary>Decision 11: int is a type as any other.</summary>
    [Fact]
    public void RulesThatReturnInt ()
    {
        const string X = "[Rule (\"x\", \"'x'\")] int X () => 1; ";

        Assert.Empty (Errors (X + "[Rule (\"s\", \"x x x\")] void Y (int a, int? b, object c) { }"));
        Assert.Equal (["error COOKCC070: The parameter 'a' of 'Y' is 'long', but symbol 1 of the rule, x, is 'int' from 'X'"],
            Errors (X + "[«Rule (\"s\", \"x\")»] void Y (long a) { }"));
        Assert.Equal (["error COOKCC070: The parameter 'a' of 'Y' is 'int', but symbol 1 of the rule, a part with an operator, can have no value. Use 'int?'"],
            Errors (X + "[«Rule (\"s\", \"x?\")»] void Y (int a) { }"));
    }

    /// <summary>Decision 11: with Value = false, int ends the parse, so it is never a value. The message is at the parameter.</summary>
    [Fact]
    public void RulesThatEndTheParse ()
    {
        const string X = "[Rule (\"x\", \"'x'\", Value = false)] int X () => 1; ";

        Assert.Equal (["error COOKCC071: The parameter 'x' of 'Y' gets no value: all rules of x have Value = false, which ends the parse"],
            Errors (X + "[Rule (\"s\", \"x\")] void Y («int x») { }"));
        Assert.Single (Errors (X + "[Rule (\"s\", \"x\")] void Y («object? x») { }"));
        Assert.Empty (Errors (X + "[Rule (\"s\", \"x\")] void Y () { }"));
        // the other rules of x have the value
        Assert.Empty (Errors (X + "[Rule (\"x\", \"'y'\")] long Z () => 1; [Rule (\"s\", \"x\")] void Y (long a) { }"));
        Assert.Empty (Errors (X + "[Rule (\"x\", \"'y'\")] int Z () => 1; [Rule (\"s\", \"x\")] void Y (int a) { }"));
    }

    /// <summary>The compiler reports the Args, but only after the build step, which must not fail on them.</summary>
    [Theory]
    [InlineData ("")]
    [InlineData ("'a'")]
    [InlineData ("'a' 'b' | 'c'")]
    [InlineData ("'a' 'b'")]
    public void ArgsOfAWrongType (string rhs)
    {
        Assert.Empty (Errors ($"[Rule (\"s\", \"{rhs}\", Args = \"1\")] void S (object? a, object? b) {{ }}"));
    }

    /// <summary>A choice is one symbol, as in CookCC.</summary>
    [Fact]
    public void AlternativesOfDifferentLengths ()
    {
        Assert.Empty (Errors ("[Rule (\"s\", \"'a' 'b' | 'c'\", Args = new[] { 1 })] void S (object? a) { }"));
        Assert.Empty (Errors ("[Rule (\"s\", \"'a' 'b' | 'c'\")] void S (object? a) { }"));
    }

    /// <summary>CookCC's parsers use the numbers 2 to 4 for tokens that no rule has, so a rule cannot have these characters.</summary>
    [Theory]
    [InlineData ("'\\u0002'")]
    [InlineData ("'a' '\\u0003'")]
    [InlineData ("'a' | '\\u0004'")]
    [InlineData ("('a' '\\u0004')*")]
    [InlineData ("'a' ('b' | ('c' '\\u0004')?)+")]
    public void ReservedCharacters (string rhs)
    {
        string error = Assert.Single (Errors ($"[«Rule (\"s\", \"{rhs}\")»] void S () {{ }}"));
        Assert.StartsWith ("error COOKCC121: terminal '\\x0" + rhs[rhs.IndexOf ("000", StringComparison.Ordinal) + 3] + "' has a value", error);
        Assert.Empty (Errors ($"[Rule (\"s\", \"{rhs.Replace ("000", "001")}\")] void S () {{ }}"));
        Assert.Empty (Errors ($"[Rule (\"s\", \"{rhs.Replace ("0002", "0005").Replace ("0003", "0005").Replace ("0004", "0005")}\")] void S () {{ }}"));
    }

    [Fact]
    public void EndlessSymbols ()
    {
        Assert.Equal (["error COOKCC073: No input can match 'x': every one of its rules leads back to it"],
            Errors ("[Rule (\"s\", \"'s' | x\")] void S () { } [Rule («\"x\"», \"'(' x ')'\")] [Rule (\"x\", \"'[' x ']'\")] void X () { }"));
        // for the start symbol, CookCC finds it
        Assert.StartsWith ("error COOKCC121: the start symbol x ",
            Assert.Single (Errors ("[«Rule (\"x\", \"'(' x ')'\")»] void X () { }")));
        Assert.Empty (Errors ("[Rule (\"x\", \"'(' x ')'\")] [Rule (\"x\", \"'x'?\")] void X () { }" + Other));
    }

    /// <summary>Without nullable annotations, a parameter of a reference type takes a value that can be missing.</summary>
    [Fact]
    public void WithoutNullable ()
    {
        Tables ("[CookCCOption] partial class G { [Lex (\".|\\n\")] [Lex (\"<<EOF>>\", Token = \"$\")] void Skip () { } [Rule (\"s\", \"'x'?\")] void S (string x) { } }");
    }

    private static string[] Errors (string members)
    {
        string source = Grammar (members);
        string place = "";
        if (source.Contains ('«'))
        {
            (source, place) = Unmark (source);
        }
        using TempDirectory temp = new TempDirectory ();
        (XtxFile? tables, string[] messages) = Build (temp, source);
        string[] errors = messages.Where (m => !m.Contains ("warning COOKCC1")).ToArray ();
        Assert.Equal (errors.Length == 0, tables != null);
        Assert.All (errors, e => Assert.StartsWith (place + ": ", e));
        return errors.Select (e => e[(place.Length + 2)..]).ToArray ();
    }
}
