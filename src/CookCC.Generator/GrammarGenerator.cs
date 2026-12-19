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

        // Only what the code is made from, without the positions: they change with every line that the user adds.
        IncrementalValuesProvider<ApiInput> inputs = grammars
            .Where (static g => g.Model != null)
            .Select (static (g, _) => new ApiInput (g.Model!, g.Implemented))
            .WithTrackingName (WriteStep);
        IncrementalValueProvider<EquatableArray<string>> names = inputs
            .Select (static (i, _) => Key (i.Model))
            .Collect ()
            .Select (static (n, _) => new EquatableArray<string> (n.OrderBy (x => x, StringComparer.Ordinal)));
        context.RegisterSourceOutput (inputs.Combine (names), static (c, input) =>
            c.AddSource (FileName (Key (input.Left.Model), input.Right),
                ApiWriter.Write (input.Left.Model, input.Left.Implemented)));

        context.RegisterSourceOutput (grammars.SelectMany (static (g, _) => g.Messages),
            static (c, message) => c.ReportDiagnostic (message.ToDiagnostic ()));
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

    // Tells any two grammar classes apart, also when the code is wrong: a class A.B and a namespace A.B can both have a C.
    private static string Key (GrammarModel model)
    {
        return string.Join ("|", model.Types.Select (t => t.Keyword + " " + t.Name).Prepend (model.Namespace));
    }

    // The full name of the class. C<T> and C<T, U> are two classes, so the type parameters are a part of it; braces can be
    // in a file name.
    private static string DisplayName (string key)
    {
        IEnumerable<string> names = key.Split ('|').Select ((p, i) => i == 0 ? p : p.Substring (NameStart (p)));
        return string.Join (".", names.Where (n => n != "")).Replace ("@", "").Replace ('<', '{').Replace ('>', '}');

        // the keyword can be two words, and the name can have spaces between its type parameters
        static int NameStart (string type) =>
            type.StartsWith ("record struct ", StringComparison.Ordinal) ? "record struct ".Length : type.IndexOf (' ') + 1;
    }

    // Roslyn ignores the case of these names, and C# does not.
    private static string FileName (string key, IEnumerable<string> keys)
    {
        string name = DisplayName (key);
        int before = keys.TakeWhile (k => k != key).Select (DisplayName)
            .Count (n => string.Equals (n, name, StringComparison.OrdinalIgnoreCase));
        return name + (before == 0 ? "" : $"-{before + 1}") + ".api.g.cs";
    }

    private sealed record ApiInput (GrammarModel Model, EquatableArray<string> Implemented);
}
