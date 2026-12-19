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
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CookCC.Tests.Unit;

/// <summary>A run of the source generator in the test process, on files in memory.</summary>
internal sealed class GeneratorRun
{
    private static readonly MetadataReference[] _references =
        TestEnvironment.RuntimeAssemblies.Select (r => (MetadataReference)MetadataReference.CreateFromFile (r)).ToArray ();

    private GeneratorDriver _driver = CSharpGeneratorDriver.Create ([new GrammarGenerator ().AsSourceGenerator ()],
        driverOptions: new GeneratorDriverOptions (default, trackIncrementalGeneratorSteps: true));

    private CSharpCompilation _input;

    /// <summary>Runs the generator.</summary>
    /// <param name="files">the paths and the texts of the files.</param>
    public GeneratorRun (params (string Path, string Text)[] files)
        : this ("test", [], files)
    {
    }

    /// <summary>Runs the generator.</summary>
    /// <param name="name">the name of the assembly.</param>
    /// <param name="references">other projects.</param>
    /// <param name="files">the paths and the texts of the files.</param>
    public GeneratorRun (string name, MetadataReference[] references, params (string Path, string Text)[] files)
    {
        _input = CSharpCompilation.Create (name, files.Select (f => Parse (f.Path, f.Text)), [.. _references, .. references],
            new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable));
        Output = Run ();
    }

    /// <summary>The project with the generated files.</summary>
    public Compilation Output { get; private set; }

    public GeneratorRunResult Result => _driver.GetRunResult ().Results.Single ();

    /// <summary>The generated files without the attributes, by name.</summary>
    public Dictionary<string, string> Files => Result.GeneratedSources.Where (s => s.HintName.EndsWith (".api.g.cs"))
        .ToDictionary (s => s.HintName, s => s.SourceText.ToString ());

    /// <summary>What the compiler says about the project, warnings too.</summary>
    public IEnumerable<string> Problems => Output.GetDiagnostics ()
        .Where (d => d.Severity >= DiagnosticSeverity.Warning).Select (d => d.ToString ());

    /// <summary>The generator's own messages, as the compiler would print them.</summary>
    public IEnumerable<string> Messages => Result.Diagnostics.Select (d => d.ToString ());

    /// <summary>Fails with all messages of the generator and the compiler, if there are any.</summary>
    public void AssertNoProblems ()
    {
        string[] all = [.. Messages, .. Problems];
        Assert.True (all.Length == 0, string.Join ("\n", all));
    }

    /// <summary>Runs the generator again with a file that the project names as the header.</summary>
    /// <param name="text">the text of the file.</param>
    public void SetHeader (string text)
    {
        HeaderText file = new HeaderText (text);
        _driver = _driver.AddAdditionalTexts ([file, new HeaderText ("// another file")])
            .WithUpdatedAnalyzerConfigOptions (new HeaderOptions (file));
        Output = Run ();
    }

    /// <summary>What a step of the generator gave, for each grammar.</summary>
    public IEnumerable<(object Value, IncrementalStepRunReason Reason)> Step (string name) =>
        Result.TrackedSteps.TryGetValue (name, out ImmutableArray<IncrementalGeneratorRunStep> steps) ? steps.SelectMany (s => s.Outputs) : [];

    /// <summary>Changes a file and runs the same generator again, as an editor does.</summary>
    /// <param name="path">the file, which can be a new one.</param>
    /// <param name="text">its new text.</param>
    public void Edit (string path, string text)
    {
        SyntaxTree? old = _input.SyntaxTrees.SingleOrDefault (t => t.FilePath == path);
        _input = old == null
            ? _input.AddSyntaxTrees (Parse (path, text))
            : _input.ReplaceSyntaxTree (old, old.WithChangedText (SourceText.From (text)));
        Output = Run ();
    }

    /// <summary>Compiles the project. Fails with all messages of the generator and the compiler, if there are any.</summary>
    /// <returns>the assembly.</returns>
    public byte[] Emit ()
    {
        using MemoryStream stream = new MemoryStream ();
        string[] all = [.. Messages, .. Output.Emit (stream).Diagnostics
            .Where (d => d.Severity >= DiagnosticSeverity.Warning).Select (d => d.ToString ())];
        Assert.True (all.Length == 0, string.Join ("\n", all));
        return stream.ToArray ();
    }

    private Compilation Run ()
    {
        _driver = _driver.RunGeneratorsAndUpdateCompilation (_input, out Compilation output, out _);
        Assert.Null (Result.Exception);
        return output;
    }

    private static SyntaxTree Parse (string path, string text) => CSharpSyntaxTree.ParseText (text, path: path);

    private sealed class HeaderText (string text) : AdditionalText
    {
        public override string Path => "Header.txt";

        public override SourceText GetText (CancellationToken cancellationToken = default) => SourceText.From (text);
    }

    private sealed class HeaderOptions (AdditionalText? file) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => new Options (false);

        public override AnalyzerConfigOptions GetOptions (SyntaxTree tree) => new Options (false);

        public override AnalyzerConfigOptions GetOptions (AdditionalText textFile) => new Options (textFile == file);

        private sealed class Options (bool isHeader) : AnalyzerConfigOptions
        {
            public override bool TryGetValue (string key, out string value)
            {
                value = "true";
                return isHeader && key == "build_metadata.AdditionalFiles.CookCCHeader";
            }
        }
    }
}
