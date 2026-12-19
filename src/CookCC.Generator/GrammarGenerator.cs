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
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CookCC.Grammar;
using Microsoft.CodeAnalysis;

namespace CookCC.Generator;

/// <summary>
/// The source generator: adds the attributes to the project, writes the API part of each grammar class and reports what
/// is wrong with the attributes.
/// </summary>
[Generator (LanguageNames.CSharp)]
public sealed class GrammarGenerator : IIncrementalGenerator
{
    /// <summary>The name of the step that reads a class, for tests.</summary>
    public const string ReadStep = "Read";

    /// <summary>The name of the step whose result the generated code is made from, for tests.</summary>
    public const string WriteStep = "Write";

    // the metadata that the targets of the package put on the file that CookCCHeaderFile names
    private const string HeaderOption = "build_metadata.AdditionalFiles.CookCCHeader";

    /// <inheritdoc/>
    public void Initialize (IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput (
            static c => c.AddSource (AttributeSource.FileName, AttributeSource.Text));

        IncrementalValuesProvider<GrammarResult> grammars = context.SyntaxProvider.ForAttributeWithMetadataName (
            AttributeSource.CookCCOption,
            static (node, _) => ClassReader.IsClass (node),
            static (c, cancel) => IsFirst (c) ? ClassReader.Read ((INamedTypeSymbol)c.TargetSymbol, cancel) : null)
            .Where (static g => g != null)
            .Select (static (g, _) => g!)
            .WithTrackingName (ReadStep);
        IncrementalValueProvider<string?> header = context.AdditionalTextsProvider
            .Combine (context.AnalyzerConfigOptionsProvider)
            .Where (static p => p.Right.GetOptions (p.Left).TryGetValue (HeaderOption, out string? value) && value == "true")
            .Select (static (p, cancel) => p.Left.GetText (cancel)?.ToString ())
            .Collect ()
            .Select (static (texts, _) => texts.FirstOrDefault () is string text ? HeaderFile.Header (text) : null);
        grammars = grammars.Combine (header)
            .Select (static (p, _) => p.Right == null || p.Left.Model == null ? p.Left
                : p.Left with { Model = p.Left.Model with { FileHeader = p.Right } });

        // Only what the code is made from, without the positions: they change with every line that the user adds.
        IncrementalValuesProvider<ApiInput> inputs = grammars
            .Where (static g => g.Model != null)
            .Select (static (g, _) => new ApiInput (g.Model!, g.Implemented))
            .WithTrackingName (WriteStep);
        IncrementalValueProvider<EquatableArray<string>> names = inputs
            .Select (static (i, _) => GrammarFiles.Key (i.Model))
            .Collect ()
            .Select (static (n, _) => new EquatableArray<string> (n.OrderBy (x => x, StringComparer.Ordinal)));
        context.RegisterSourceOutput (inputs.Combine (names), static (c, input) =>
            c.AddSource (GrammarFiles.Name (GrammarFiles.Key (input.Left.Model), input.Right) + ".api.g.cs",
                ApiWriter.Write (input.Left.Model, input.Left.Implemented)));

        context.RegisterSourceOutput (grammars.SelectMany (static (g, _) => g.Messages),
            static (c, message) => c.ReportDiagnostic (message.ToDiagnostic ()));
        context.RegisterSourceOutput (grammars.Where (static g => g.Messages.Count == 0 && g.BuiltFrom != null), static (c, grammar) =>
        {
            if (grammar.Model!.GetHash () != grammar.BuiltFrom)
            {
                c.ReportDiagnostic (new GrammarMessage (Messages.OutOfDate, grammar.Positions.First (p => p.Part == "class").Range,
                    new EquatableArray<string> ([grammar.Model.Types.Last ().Name])).ToDiagnostic ());
            }
        });
        foreach (string attribute in new[]
        {
            AttributeSource.Lex, AttributeSource.Rule, AttributeSource.Shortcut, AttributeSource.Ignore,
            AttributeSource.TokenGroup, AttributeSource.TokenName,
        })
        {
            context.RegisterSourceOutput (
                context.SyntaxProvider.ForAttributeWithMetadataName (attribute, static (_, _) => true,
                    static (c, _) => new EquatableArray<GrammarMessage> (
                        c.Attributes.Select (a => ClassReader.CheckPlace (c.TargetSymbol, a)).OfType<GrammarMessage> ())),
                static (c, messages) =>
                {
                    foreach (GrammarMessage message in messages)
                    {
                        c.ReportDiagnostic (message.ToDiagnostic ());
                    }
                });
        }
    }

    // With the attribute on two parts of a class, which is an error, the class still is only one.
    private static bool IsFirst (GeneratorAttributeSyntaxContext context)
    {
        AttributeData first = ClassReader.Attributes (context.TargetSymbol, AttributeSource.CookCCOption).First ();
        return context.TargetNode.Contains (first.ApplicationSyntaxReference?.GetSyntax ());
    }

    private sealed record ApiInput (GrammarModel Model, EquatableArray<string> Implemented);
}
