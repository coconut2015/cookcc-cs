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
using CookCC.Grammar;
using CookCC.Tool;
using Microsoft.CodeAnalysis;

namespace CookCC.Tests.Unit;

/// <summary>The reader inside the test process, with the Roslyn 4.8 of the tests.</summary>
public class GrammarReaderTest
{
    private static string[] Grammars (TempDirectory temp, string text, params string[] lines)
    {
        string source = temp.Write ("Grammar.cs", text);
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            [.. lines, "source=" + source, .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        return GrammarReader.FindGrammars (GrammarReader.Compile (ProjectInput.Read (response)))
            .Select (g => g.ToDisplayString ()).ToArray ();
    }

    [Fact]
    public void FindsGrammars ()
    {
        using TempDirectory temp = new TempDirectory ();

        string[] grammars = Grammars (temp, """
            using CookCC;
            using Other = System.ObsoleteAttribute;
            namespace App;
            [CookCCOption] partial class First { }
            partial class First { }
            class NotAGrammar { [CookCCOption] partial class Nested { } }
            [Other] class Obsolete { }
            [CookCCOption] partial record Second;
            [CookCCOption] partial record struct NotAClass;
            """);

        Assert.Equal (["App.First", "App.NotAGrammar.Nested", "App.Second"], grammars);
    }

    [Theory]
    [InlineData ("define=TRACE;FAST", new[] { "Fast" })]
    [InlineData ("define=FAST", new[] { "Fast" })]
    [InlineData ("define=fast", new string[0])]
    [InlineData ("define=", new string[0])]
    public void UsesTheSymbols (string line, string[] expected)
    {
        using TempDirectory temp = new TempDirectory ();

        Assert.Equal (expected, Grammars (temp, "#if FAST\n[CookCC.CookCCOption] class Fast { }\n#endif", line));
    }

    [Theory]
    [InlineData ("langversion=")]
    [InlineData ("langversion=latest")]
    [InlineData ("langversion=12.0")]
    public void UsesTheLanguageVersion (string line)
    {
        using TempDirectory temp = new TempDirectory ();

        Assert.Equal (["App"], Grammars (temp, "[CookCC.CookCCOption] class App (int primaryConstructor) { }", line));
    }

    [Theory]
    [InlineData ("nullable=enable", false)]
    [InlineData ("nullable=Enable", false)]
    [InlineData ("nullable=annotations", false)]
    [InlineData ("nullable=warnings", true)]
    [InlineData ("nullable=disable", true)]
    [InlineData ("nullable=", true)]
    [InlineData ("langversion=12", true)]
    public void UsesNullable (string line, bool canBeNull)
    {
        using TempDirectory temp = new TempDirectory ();
        string response = temp.Write ("cookcc.rsp", string.Join ("\n", [line, "source=" + temp.Write ("Grammar.cs",
            "[CookCC.CookCCOption] partial class G { [CookCC.Rule (\"a\", \"'a'\")] void R (string a) { } }"),
            .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));

        INamedTypeSymbol grammar = Assert.Single (GrammarReader.FindGrammars (GrammarReader.Compile (ProjectInput.Read (response))));

        Assert.Equal (canBeNull, ClassReader.Read (grammar, default).Model!.Methods[0].Parameters[0].Type.CanBeNull);
    }

    /// <summary>The compiler gives the generator full paths, so the tool has to sort the same ones.</summary>
    [Fact]
    public void RelativePathsAreSortedAsFullPaths ()
    {
        using TempDirectory temp = new TempDirectory ();
        string folder = Path.GetDirectoryName (temp.Write ("Main.cs", "[CookCC.CookCCOption] partial class G { }"))!;
        temp.Write ("a.cs", "partial class G { [CookCC.Lex (\"a\")] void A () { } }");
        temp.Write ("b.cs", "partial class G { [CookCC.Lex (\"b\")] void B () { } }");
        string relative = Path.GetRelativePath (Directory.GetCurrentDirectory (), folder);
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            [.. new[] { "b.cs", "z/../a.cs", "Main.cs" }.Select (f => $"source={relative}/{f}"),
            .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));

        INamedTypeSymbol grammar = Assert.Single (GrammarReader.FindGrammars (
            GrammarReader.Compile (ProjectInput.Read (response))));

        Assert.Equal (["a", "b"], ClassReader.Read (grammar, default).Model!.Lexes.Select (l => l.Pattern));
    }

    [Fact]
    public void EmptyFileHasNoGrammar ()
    {
        using TempDirectory temp = new TempDirectory ();

        Assert.Empty (Grammars (temp, ""));
    }

    [Theory]
    [InlineData ("langversion=99", "does not know C# 99")]
    [InlineData ("nullable=maybe", "Nullable cannot be maybe")]
    [InlineData ("source=missing.cs", "missing.cs")]
    [InlineData ("source=", "line 1: cannot read \"source=\"")]
    [InlineData ("ref=missing.dll", "missing.dll")]
    [InlineData ("unknown=1", "line 1: cannot read \"unknown=1\"")]
    [InlineData ("no equals sign", "line 1: cannot read \"no equals sign\"")]
    [InlineData ("=value", "line 1: cannot read \"=value\"")]
    public void WrongInput (string line, string message)
    {
        using TempDirectory temp = new TempDirectory ();

        ToolException ex = Assert.Throws<ToolException> (() => Grammars (temp, "", line));

        Assert.Equal (ToolException.BadInput, ex.Id);
        Assert.Contains (message, ex.Message);
    }
}
