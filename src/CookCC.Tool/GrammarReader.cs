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
using CookCC.Grammar;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CookCC.Tool;

/// <summary>Compiles the sources of a project in memory and reads the grammar classes.</summary>
internal static class GrammarReader
{
    /// <summary>Prints the versions in use and the model of each grammar class.</summary>
    /// <param name="input">the project.</param>
    /// <param name="output">where to print.</param>
    public static void Dump (ProjectInput input, TextWriter output)
    {
        CSharpCompilation compilation = Compile (input);
        output.WriteLine ($"runtime {Environment.Version}");
        output.WriteLine ($"roslyn {typeof (Compilation).Assembly.GetName ().Version}");
        output.WriteLine ($"language {compilation.LanguageVersion.ToDisplayString ()}");
        output.WriteLine ($"syntax errors {compilation.SyntaxTrees.Sum (t => t.GetDiagnostics ().Count ())}");
        foreach (INamedTypeSymbol grammar in FindGrammars (compilation))
        {
            ModelDump.Write ("grammar " + grammar.ToDisplayString (), ClassReader.Read (grammar, default), output);
        }
    }

    /// <summary>Reads the file with the header of the generated files.</summary>
    /// <param name="input">the project.</param>
    /// <returns>the header, or null if the project names no file.</returns>
    /// <exception cref="ToolException">if the file cannot be read, or has something else than comments.</exception>
    public static string? ReadHeader (ProjectInput input)
    {
        if (input.HeaderFile == null)
        {
            return null;
        }
        string header;
        try
        {
            header = HeaderFile.Header (File.ReadAllText (input.HeaderFile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.BadInput, $"cannot read the header: {ex.Message}");
        }
        CompilationUnitSyntax root = SyntaxFactory.ParseCompilationUnit (header);
        bool comments = root.EndOfFileToken.FullSpan.Length == root.FullSpan.Length && !root.ContainsDiagnostics && !root.ContainsDirectives;
        return comments ? header : throw new ToolException (ToolException.BadInput, $"{input.HeaderFile} must have only comments");
    }

    /// <summary>Makes a compilation of a project.</summary>
    /// <param name="input">the project.</param>
    /// <returns>the compilation, with the attributes added.</returns>
    /// <exception cref="ToolException">if a file cannot be read or a property has an unknown value.</exception>
    public static CSharpCompilation Compile (ProjectInput input)
    {
        if (!LanguageVersionFacts.TryParse (input.LanguageVersion, out LanguageVersion version))
        {
            throw new ToolException (ToolException.BadInput,
                $"the Roslyn of the .NET SDK does not know C# {input.LanguageVersion}");
        }
        if (!Enum.TryParse (input.Nullable, true, out NullableContextOptions nullable))
        {
            throw new ToolException (ToolException.BadInput, $"Nullable cannot be {input.Nullable}");
        }
        CSharpParseOptions options = new CSharpParseOptions (version, preprocessorSymbols: input.Symbols);
        try
        {
            List<SyntaxTree> trees = [CSharpSyntaxTree.ParseText (AttributeSource.Text, options, AttributeSource.FileName)];
            foreach (string source in input.Sources)
            {
                using FileStream stream = File.OpenRead (source);
                trees.Add (CSharpSyntaxTree.ParseText (SourceText.From (stream, Encoding.UTF8), options, source));
            }
            return CSharpCompilation.Create ("grammar", trees,
                input.References.Select (r => MetadataReference.CreateFromFile (r)),
                new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.BadInput, ex.Message);
        }
    }

    /// <summary>Finds the classes with [CookCCOption].</summary>
    /// <param name="compilation">the project.</param>
    /// <returns>the classes, in the order of the sources.</returns>
    public static IEnumerable<INamedTypeSymbol> FindGrammars (CSharpCompilation compilation)
    {
        return compilation.SyntaxTrees
            .SelectMany (tree => tree.GetRoot ().DescendantNodes ().Where (ClassReader.IsClass)
                .Select (c => compilation.GetSemanticModel (tree).GetDeclaredSymbol (c)))
            .OfType<INamedTypeSymbol> ()
            .Distinct<INamedTypeSymbol> (SymbolEqualityComparer.Default)
            .Where (c => ClassReader.Attributes (c, AttributeSource.CookCCOption).Any ());
    }
}
