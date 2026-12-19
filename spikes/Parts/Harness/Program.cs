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
using CookCC.Spikes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Plays the events that an IDE sends to a generator: one driver that lives on while files come, change and go.

CSharpParseOptions options = new CSharpParseOptions (LanguageVersion.CSharp12);
MetadataReference[] refs = ((string)AppContext.GetData ("TRUSTED_PLATFORM_ASSEMBLIES")!).Split (Path.PathSeparator)
    .Where (p => Path.GetFileName (p).StartsWith ("System.")).Select (p => (MetadataReference)MetadataReference.CreateFromFile (p)).ToArray ();

const string User = "namespace App; [CookCC.CookCCOption] partial class Calc { [CookCC.Lex (\"a\")] int A () => 1; public int Run () => YyLex (); }";
const string Built = "namespace App { partial class Calc { public partial int YyLex () => A (); } }";

Compilation comp = CSharpCompilation.Create ("app", null, refs, new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
GeneratorDriver driver = CSharpGeneratorDriver.Create (new[] { new ApiGenerator ().AsSourceGenerator () }, parseOptions: options,
    driverOptions: new GeneratorDriverOptions (default, trackIncrementalGeneratorSteps: true));
Console.WriteLine ("Roslyn " + typeof (CSharpCompilation).Assembly.GetName ().Version);

SyntaxTree user = Parse (User, "Calc.cs");
SyntaxTree built = Parse (Built, "Calc.cookcc.cs");
Step ("first build, no generated file", comp = comp.AddSyntaxTrees (user));
Step ("build step wrote its file", comp = comp.AddSyntaxTrees (built));
Step ("typing inside a method body", Replace (ref user, User.Replace ("YyLex ();", "YyLex () + 1;")));
Step ("generated file edited", Replace (ref built, Built.Replace ("A ();", "A () + 0;")));
Step ("action renamed, file is stale", Replace (ref user, User.Replace ("int A ()", "int B ()")));
Step ("namespace renamed, file is stale", Replace (ref user, User.Replace ("namespace App", "namespace Other")));
Step ("grammar back as it was", Replace (ref user, User));
Step ("half typed member", Replace (ref user, User.Replace ("public int Run", "public int ; int Run")));
Step ("attribute removed, file still there", Replace (ref user, User.Replace ("[CookCC.CookCCOption] ", "")));
Step ("grammar back as it was", Replace (ref user, User));
Step ("generated file deleted", comp = comp.RemoveSyntaxTrees (built));

// spike 2 as the IDE does it: the other project is a compilation, not a dll
foreach (bool embed in new[] { true, false })
{
    CSharpParseOptions symbols = options.WithPreprocessorSymbols (embed ? new string[0] : new[] { "COOKCC_NO_EMBED" });
    Compilation a = Generate ("LibA", "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo (\"LibB\")]" + User, refs, symbols);
    Compilation b = Generate ("LibB", User.Replace ("App", "Other"), [.. refs, a.ToMetadataReference ()], symbols);
    string[] ids = b.GetDiagnostics ().Where (d => d.Severity >= DiagnosticSeverity.Warning).Select (d => d.Id).Distinct ().ToArray ();
    Console.WriteLine ($"InternalsVisibleTo, [Embedded]: {embed,-5}  {(ids.Length == 0 ? "ok" : string.Join ("; ", ids))}");
}

Compilation Generate (string name, string text, MetadataReference[] references, CSharpParseOptions parse)
{
    Compilation c = CSharpCompilation.Create (name, [CSharpSyntaxTree.ParseText (text, parse)], references,
        new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    CSharpGeneratorDriver.Create ([new ApiGenerator ().AsSourceGenerator ()], parseOptions: parse)
        .RunGeneratorsAndUpdateCompilation (c, out Compilation output, out _);
    return output;
}

SyntaxTree Parse (string text, string path) => CSharpSyntaxTree.ParseText (text, options, path);

Compilation Replace (ref SyntaxTree tree, string text)
{
    SyntaxTree next = Parse (text, tree.FilePath);
    comp = comp.ReplaceSyntaxTree (tree, next);
    tree = next;
    return comp;
}

void Step (string name, Compilation c)
{
    driver = driver.RunGeneratorsAndUpdateCompilation (c, out Compilation output, out _);
    GeneratorRunResult run = driver.GetRunResult ().Results[0];
    string[] errors = output.GetDiagnostics ().Where (d => d.Severity >= DiagnosticSeverity.Warning)
        .Select (d => d.Id + " " + Path.GetFileName (d.Location.SourceTree?.FilePath)).Distinct ().ToArray ();
    string? api = run.GeneratedSources.Where (s => s.HintName.Contains ("api")).Select (s => s.SourceText.ToString ()).FirstOrDefault ();
    string model = run.TrackedSteps.TryGetValue ("Model", out var steps)
        ? string.Join (",", steps.SelectMany (s => s.Outputs).Select (o => o.Reason)) : "-";
    Console.WriteLine ($"{name,-38} body: {(api == null ? "no API" : api.Contains ("throw") ? "throws" : "left out"),-9} model: {model,-10} {(errors.Length == 0 ? "ok" : string.Join ("; ", errors))}");
}
