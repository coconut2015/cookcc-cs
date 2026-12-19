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
using System.Reflection;
using CookCC.Generator;
using CookCC.Grammar;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tests.Unit;

public class GrammarGeneratorTest
{
    private const string Both = "[Lex (\"a\", State = \"INITIAL STATE\")] void L () { } [Rule (\"r\", \"\")] void R () { }";

    private static string Grammar (string members, string options = "")
    {
        return $"using CookCC;\n[CookCCOption ({options})]\npartial class Grammar\n{{\n    {members}\n}}\n";
    }

    private static GeneratorRun Run (params string[] files)
    {
        return new GeneratorRun (files.Select ((f, i) => ($"File{i}.cs", f)).ToArray ());
    }

    // ---- the generated code ----

    public static TheoryData<string, string> Variants
    {
        get
        {
            TheoryData<string, string> variants = new TheoryData<string, string> ();
            foreach (string members in new[]
                { "", "[Lex (\"a\")] void L () { }", "[Rule (\"r\", \"\")] void R () { }", Both })
            {
                for (int i = 0; i < 8; ++i)
                {
                    variants.Add (members,
                        $"LineMode = {Bit (i, 1)}, Position = {Bit (i, 2)}, Bol = {Bit (i, 4)}");
                }
            }
            return variants;

            static string Bit (int number, int bit) => (number & bit) != 0 ? "true" : "false";
        }
    }

    /// <summary>The generated file turns warnings off; here they are on, so that nothing hides in there.</summary>
    [Theory]
    [MemberData (nameof (Variants))]
    public void ApiCompilesWithoutWarnings (string members, string options)
    {
        GeneratorRun run = Run (Grammar (members, options));
        run.AssertNoProblems ();

        string api = Assert.Single (run.Files).Value;
        Assert.Contains ("#pragma warning disable\n", api);
        Compilation strict = run.Output.ReplaceSyntaxTree (
            run.Output.SyntaxTrees.Single (t => t.FilePath.EndsWith (".api.g.cs")),
            CSharpSyntaxTree.ParseText (api.Replace ("#pragma warning disable\n", ""),
                new CSharpParseOptions (documentationMode: DocumentationMode.Diagnose)));

        // fields that only the part of the build step uses
        string[] unused = ["CS0169", "CS0414", "CS0649"];
        Assert.Empty (strict.GetDiagnostics ().Where (d => d.Severity >= DiagnosticSeverity.Warning && !unused.Contains (d.Id))
            .Select (d => d.ToString ()));
    }

    [Fact]
    public void SealedClassAndRecordAndPrimaryConstructor ()
    {
        Run ($$"""
            using CookCC;
            [CookCCOption] sealed partial class A { {{Both}} }
            [CookCCOption] partial record B (int X) { {{Both}} }
            [CookCCOption] abstract partial class C<T> (T t) where T : struct { public T Value => t; {{Both}} }
            """).AssertNoProblems ();
    }

    [Theory]
    [InlineData ("class")]
    [InlineData ("file")]
    [InlineData ("required")]
    [InlineData ("scoped")]
    [InlineData ("record")]
    [InlineData ("partial")]
    [InlineData ("yield")]
    [InlineData ("é中")]
    public void NamesThatAreWords (string word)
    {
        GeneratorRun run = Run ($$"""
            namespace @{{word}}.App;
            partial interface @{{word}}<@{{word}}1> { partial struct S { partial record struct R {
                [CookCC.CookCCOption] partial class @{{word}}2<@where, T> where T : class { {{Both.Replace ("[", "[CookCC.")}} }
            } } }
            """);

        run.AssertNoProblems ();
        Assert.Equal ([$"{word}.App.{word}{{{word}1}}.S.R.{word}2{{where, T}}.api.g.cs"], run.Files.Keys);
    }

    [Fact]
    public void UserTypesDoNotChangeTheGeneratedCode ()
    {
        Run ("""
            using CookCC;
            namespace App
            {
                class Stack { } class Array { } class Console { } class ArgumentException { } class TextReader { }
                namespace System { class String { } }
                [CookCCOption (Position = true)] partial class Grammar { class Object { } class Int32 { } }
            }
            namespace App.System.IO { }
            """).AssertNoProblems ();
    }

    [Fact]
    public void UserMethodsReplaceOurs ()
    {
        GeneratorRun run = Run (Grammar (Both + " bool YyWrap () => false; private bool YyParseError (int token) => false;"));
        run.AssertNoProblems ();
        Assert.DoesNotContain ("bool YyWrap ()", Assert.Single (run.Files).Value);

        run = Run (Grammar ("[Rule (\"r\", \"\")] void R () { } public int YyLex () => 0; string? _v = \"\"; object? YyValue () => _v;"));
        run.AssertNoProblems ();
    }

    [Fact]
    public void FileOfTheBuildStepReplacesTheThrowingMethods ()
    {
        string grammar = Grammar ("[Lex (\"a\")] void L () { }");
        GeneratorRun run = Run (grammar, """
            partial class Grammar
            {
                public partial int YyLex () { return 1; }
                public partial string YyText (string name) => "";
            }
            """);

        run.AssertNoProblems ();
        string api = Assert.Single (run.Files).Value;
        // what is left is YyValue ()
        Assert.Single (api.Split ("is not generated yet").Skip (1));
        Assert.Contains ("public partial int YyLex ();", api);
        Assert.Equal (3, Assert.Single (Run (grammar).Files).Value.Split ("is not generated yet").Skip (1).Count ());
    }

    [Fact]
    public void RunsWhatDoesNotDependOnTheTables ()
    {
        GeneratorRun run = Run (Grammar (Both + """

            public void Check ()
            {
                Begin (STATE);
                YyPushLexerState ("INITIAL");
                YyPopLexerState ();
                SetInput ("text", "name");
                YyPushInput ("more");
                YyPopInput ();
                if (GetInput ().ReadToEnd () != "text" || YyText () != "" || YyEndLine () != 1 || YyInputStackSize () != 0)
                {
                    throw new System.Exception ("wrong");
                }
                Reset ();
            }
            public void NoState () => Begin ("C");
            public void NoStateNumber () => Begin (2);
            public void NoStateLeft () => YyPopLexerState ();
            public void NoInputLeft () => YyPopInput ();
            public void TooLong () => YyLess (1);
            public void NoInput () => SetInput ((System.IO.TextReader)null!);
            public void NoBuffer () => SetBufferSize (0);
            public void NotBuilt () => YyParse ();
            """, "Position = true"));
        object grammar = Activator.CreateInstance (Assembly.Load (run.Emit ()).GetType ("Grammar")!, true)!;

        Call ("Check");
        Throws<ArgumentException> ("NoState", "no lexer state C");
        Throws<ArgumentOutOfRangeException> ("NoStateNumber", "no such lexer state");
        Throws<InvalidOperationException> ("NoStateLeft", "no lexer state to go back to");
        Throws<InvalidOperationException> ("NoInputLeft", "no input to go back to");
        Throws<ArgumentOutOfRangeException> ("TooLong", "shorter");
        Throws<ArgumentNullException> ("NoInput", "input");
        Throws<ArgumentOutOfRangeException> ("NoBuffer", "size");
        Throws<InvalidOperationException> ("NotBuilt", "The grammar Grammar is not generated yet: build the project.");

        void Call (string method) =>
            grammar.GetType ().GetMethod (method)!.Invoke (grammar, BindingFlags.DoNotWrapExceptions, null, null, null);

        void Throws<T> (string method, string message)
            where T : Exception => Assert.Contains (message, Assert.Throws<T> (() => Call (method)).Message);
    }

    // ---- the header ----

    [Theory]
    [InlineData ("/* a */\n// b */\n\nusing System;", "/* a */\n// b */\n")]
    [InlineData ("/* a\r\n#if b */ // c\r\n\r\nusing System;", "/* a\n#if b */\n// c\n")]
    [InlineData ("#region License\n// a\n#endregion\n#nullable enable\n#pragma warning disable CS1591\n// b\n", "// a\n// b\n")]
    [InlineData ("// a\n#if X\n// b\n#endif\n// c\n", "// a\n")]
    [InlineData ("#if !X\n// b\n#endif\n", "")]
    [InlineData ("// a\n/// <summary>b</summary>\n", "// a\n")]
    [InlineData ("using System;\n// a\n", "")]
    [InlineData ("", "")]
    public void HeaderIsCopied (string top, string expected)
    {
        GeneratorRun run = Run (top + "\n[CookCC.CookCCOption] partial class Grammar { }");

        run.AssertNoProblems ();
        Assert.StartsWith (expected + "// <auto-generated/>\n// Generated by cookcc-cs from File0.cs. Do not edit.\n#nullable enable\n",
            Assert.Single (run.Files).Value);
    }

    // ---- several files and classes ----

    [Fact]
    public void ClassesWithTheSameName ()
    {
        GeneratorRun run = Run ("""
            using CookCC;
            namespace A { [CookCCOption] partial class G { } [CookCCOption] partial class g { } [CookCCOption] partial class G<T> { } }
            namespace B { [CookCCOption] partial class G { } partial class O { [CookCCOption] partial class G { } } }
            [CookCCOption] partial class G { }
            """);

        run.AssertNoProblems ();
        Assert.Equal (["A.G.api.g.cs", "A.G{T}.api.g.cs", "A.g-2.api.g.cs", "B.G.api.g.cs", "B.O.G.api.g.cs", "G.api.g.cs"],
            run.Files.Keys.Order (StringComparer.Ordinal));
    }

    /// <summary>A name that another machine has for another class would show up as a change in the checked-in files.</summary>
    [Fact]
    public void NamesDoNotDependOnTheOrder ()
    {
        string[] keys = ["A|class G", "A|class g", "|class _Nul", "|class NUL"];

        Assert.Equal (["A.G", "A.g-2", "_Nul-2", "_NUL"], keys.Select (k => GrammarFiles.Name (k, keys)));
        Assert.Equal (["A.G", "A.g-2", "_Nul-2", "_NUL"], keys.Select (k => GrammarFiles.Name (k, keys.Reverse ())));
    }

    /// <summary>Windows cannot create these files.</summary>
    [Theory]
    [InlineData ("|class Nul", "_Nul")]
    [InlineData ("Con|class Com1", "_Con.Com1")]
    [InlineData ("|class lpt9", "_lpt9")]
    [InlineData ("|class Aux<T>", "Aux{T}")]
    [InlineData ("A|class Nul", "A.Nul")]
    [InlineData ("|class Com", "Com")]
    [InlineData ("|class Com10", "Com10")]
    public void NamesOfDevices (string key, string name)
    {
        Assert.Equal (name, GrammarFiles.Name (key, [key]));
    }

    /// <summary>The compiler reports these; with an exception of the generator, nobody would see that.</summary>
    [Theory]
    [InlineData ("namespace A.B { [CookCC.CookCCOption] partial class C { } }",
        "namespace A { partial class B { [CookCC.CookCCOption] partial class C { } } }")]
    [InlineData ("partial class B { [CookCC.CookCCOption] partial class C { } }",
        "partial struct B { [CookCC.CookCCOption] partial class C { } }")]
    [InlineData ("[CookCC.CookCCOption] partial class C { }", "[CookCC.CookCCOption] partial record C { }")]
    public void ClassesWithTheSameFullName (string first, string second)
    {
        GeneratorRun run = Run (first, second);

        Assert.Contains (run.Problems, p => p.Contains ("error CS0101") || p.Contains ("error CS0261"));
        Assert.Equal (2, run.Files.Count);
    }

    /// <summary>The order of the files in a project is not the same on every machine.</summary>
    [Fact]
    public void OrderOfTheFilesDoesNotMatter ()
    {
        (string, string)[] files =
        [
            ("b/Main.cs", "using CookCC; [CookCCOption] partial class G { [Lex (\"1\")] void A () { } [Lex (\"2\")] void B () { } }"),
            ("a/One.cs", "using CookCC; partial class G { [Lex (\"3\")] void C () { } }"),
            ("c\\Two.cs", "using CookCC; [Shortcut (\"s\", \"4\")] partial class G { [Lex (\"4\")] void D () { } }"),
        ];
        GeneratorRun run = new GeneratorRun (files);
        GeneratorRun reversed = new GeneratorRun (files.Reverse ().ToArray ());

        run.AssertNoProblems ();
        string model = Assert.Single (run.Step (GrammarGenerator.WriteStep)).Value.ToString ()!;
        Assert.Equal (["\"1\"", "\"2\"", "\"3\"", "\"4\""], Patterns (run));
        Assert.Equal (Patterns (run), Patterns (reversed));
        Assert.Equal (model, Assert.Single (reversed.Step (GrammarGenerator.WriteStep)).Value.ToString ());

        static IEnumerable<string> Patterns (GeneratorRun run)
        {
            StringWriter dump = new StringWriter { NewLine = "\n" };
            CookCC.Tool.ModelDump.Write ("g", Assert.Single (run.Step (GrammarGenerator.ReadStep)).Value, dump);
            string text = dump.ToString ();
            return text[text.IndexOf ("Lexes:")..].Split ('\n').Where (l => l.Contains ("Pattern: "))
                .Select (l => l.Split (": ")[1]);
        }
    }

    // ---- when it runs again ----

    private static void AssertWrites (GeneratorRun run, bool again)
    {
        IncrementalStepRunReason reason = Assert.Single (run.Step (GrammarGenerator.WriteStep)).Reason;
        Assert.Equal (again, reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
        // what does not depend on the change, such as the attributes, is never made again
        Assert.Equal (again, run.Result.TrackedOutputSteps.Values.SelectMany (s => s).SelectMany (s => s.Outputs)
            .Any (o => o.Reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)));
    }

    [Theory]
    [InlineData ("return 1;", "return 1 + 1;", false)]
    [InlineData ("return 1;", "\n\n        // a comment\n        return 1", false)]
    [InlineData ("// comment", "// another\n    // comment\n", false)]
    [InlineData ("int _field;", "int _field = 2; string Other () => \"\";", false)]
    [InlineData ("\"a\"", "\"b\"", true)]
    [InlineData ("int Number ()", "Tokens Number ()", true)]
    [InlineData ("LineMode = true", "LineMode = false", true)]
    [InlineData ("A, B", "A, C", true)]
    [InlineData ("int _field;", "bool YyWrap () => true;", true)]
    public void RunsAgainOnlyForTheGrammar (string old, string changed, bool again)
    {
        string source = Grammar ("""
            [CookCCToken] enum Tokens { A, B }
            // comment
            int _field;
            [Lex ("a")] int Number () { return 1; }
            """, "LineMode = true");
        GeneratorRun run = Run (source, "class Other { }");

        Assert.Contains (old, source);
        run.Edit ("File0.cs", source.Replace (old, changed));

        AssertWrites (run, again);
    }

    [Fact]
    public void RunsAgainForAnotherFileOnlyIfTheGrammarUsesIt ()
    {
        GeneratorRun run = Run (Grammar ("[Lex (Patterns.Name)] void L () { }"),
            "static class Patterns { public const string Name = \"a\"; }");

        run.Edit ("File1.cs", "static class Patterns { public const string Name = \"a\"; const int B = 1; }");
        AssertWrites (run, false);

        run.Edit ("File2.cs", "class New { }");
        AssertWrites (run, false);

        run.Edit ("File1.cs", "static class Patterns { public const string Name = \"b\"; const int B = 1; }");
        AssertWrites (run, true);
    }

    [Fact]
    public void MessageMovesWithItsPlace ()
    {
        string source = Grammar ("[Lex (\"\")] void L () { }");
        GeneratorRun run = Run (source);
        Assert.StartsWith ("File0.cs(5,11): error COOKCC040", Assert.Single (run.Messages));

        run.Edit ("File0.cs", "\n" + source);
        Assert.StartsWith ("File0.cs(6,11): error COOKCC040", Assert.Single (run.Messages));

        run.Edit ("File0.cs", source.Replace ("\"\"", "\"a\""));
        run.AssertNoProblems ();
    }

    // ---- the attributes ----

    /// <summary>The compiler reports these; the generator must not fail, since it then adds nothing at all.</summary>
    [Theory]
    [InlineData ("CookCCOption")]
    [InlineData ("CookCCToken")]
    [InlineData ("TokenGroup")]
    [InlineData ("TokenName (\"a\")")]
    [InlineData ("Shortcut (\"a\", \"a\")")]
    [InlineData ("Lex (\"a\")")]
    [InlineData ("Rule (\"a\", \"\")")]
    [InlineData ("Ignore ('a')")]
    public void AttributeAtAnyPlace (string attribute)
    {
        GeneratorRun run = Run ($$"""
            using CookCC;
            [assembly: {{attribute}}]
            [{{attribute}}] class C<[{{attribute}}] T>
            {
                [{{attribute}}] int _field;
                [{{attribute}}] int Property { [{{attribute}}] get; }
                [{{attribute}}] event System.Action Event;
                [{{attribute}}] C ([{{attribute}}] int parameter) { }
                [return: {{attribute}}] int Method () { [{{attribute}}] void Local () { } var l = [{{attribute}}] () => { }; return 1; }
                [{{attribute}}] public static C<T> operator + (C<T> a, C<T> b) => a;
            }
            [{{attribute}}] struct S { }
            [{{attribute}}] record struct R { }
            [{{attribute}}] interface I { }
            [{{attribute}}] enum E { [{{attribute}}] A }
            [{{attribute}}] delegate void D ();
            [{{attribute}}]
            """);

        Assert.Contains (run.Problems, p => p.Contains ("CS0592"));
    }

    [Fact]
    public void OptionOnTwoPartsOfAClass ()
    {
        string grammar = "[CookCC.CookCCOption] partial class G { }";
        GeneratorRun run = Run (grammar, grammar);

        Assert.Contains ("CS0579", Assert.Single (run.Problems));
        Assert.Single (run.Files);
    }

    [Fact]
    public void AttributeIsForClassesOnly ()
    {
        GeneratorRun run = Run ("[CookCC.CookCCOption] struct Calculator { }");

        Assert.Contains ("CS0592", Assert.Single (run.Problems));
        Assert.Empty (run.Files);
    }

    [Fact]
    public void ProjectsThatShareInternalsDoNotClash ()
    {
        GeneratorRun first = new GeneratorRun ("first", [], ("First.cs", """
            [assembly: System.Runtime.CompilerServices.InternalsVisibleTo ("second")]
            [CookCC.CookCCOption] partial class First { }
            """));
        GeneratorRun second = new GeneratorRun ("second", [first.Output.ToMetadataReference ()],
            ("Second.cs", "[CookCC.CookCCOption] partial class Second { First Get (First f) => f; }"));

        first.AssertNoProblems ();
        second.AssertNoProblems ();
    }
}
