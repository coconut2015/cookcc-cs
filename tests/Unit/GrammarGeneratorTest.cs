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
using System.Collections.Immutable;
using CookCC.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tests.Unit;

public class GrammarGeneratorTest
{
    private static Compilation Generate (string source, string name = "test", params MetadataReference[] references)
    {
        CSharpCompilation compilation = CSharpCompilation.Create (name, [CSharpSyntaxTree.ParseText (source)],
            [.. TestEnvironment.RuntimeAssemblies.Select (r => MetadataReference.CreateFromFile (r)), .. references],
            new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create (new GrammarGenerator ()).RunGeneratorsAndUpdateCompilation (
            compilation, out Compilation result, out ImmutableArray<Diagnostic> diagnostics);
        Assert.Empty (diagnostics);
        return result;
    }

    private static IEnumerable<string> Problems (Compilation compilation)
    {
        return compilation.GetDiagnostics ().Where (d => d.Severity >= DiagnosticSeverity.Warning).Select (d => d.ToString ());
    }

    [Fact]
    public void EmptyClassCompiles ()
    {
        Compilation result = Generate ("[CookCC.CookCCOption] partial class Calculator { }");

        Assert.Empty (Problems (result));
        Assert.Equal (2, result.SyntaxTrees.Count ());
    }

    [Fact]
    public void AttributeIsForClassesOnly ()
    {
        Compilation result = Generate ("[CookCC.CookCCOption] struct Calculator { }");

        Assert.Contains ("CS0592", Assert.Single (Problems (result)));
    }

    [Fact]
    public void ProjectsThatShareInternalsDoNotClash ()
    {
        Compilation first = Generate ("""
            [assembly: System.Runtime.CompilerServices.InternalsVisibleTo ("second")]
            [CookCC.CookCCOption] partial class First { }
            """, "first");

        Compilation second = Generate ("[CookCC.CookCCOption] partial class Second { First Get (First f) => f; }",
            "second", first.ToMetadataReference ());

        Assert.Empty (Problems (first));
        Assert.Empty (Problems (second));
    }
}
