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
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CookCC.Tool;

/// <summary>
/// Finds out which types a parameter takes. The types of the model are text, so they are looked up again at a place inside
/// the grammar class, in a compilation that has our API with its type YyNode.
/// </summary>
internal sealed class TypeConversions
{
    private readonly CSharpCompilation _compilation;
    private readonly SemanticModel _semantics;
    private readonly int _position;

    /// <summary>Prepares for a grammar class.</summary>
    /// <param name="compilation">the project.</param>
    /// <param name="model">the grammar.</param>
    public TypeConversions (CSharpCompilation compilation, GrammarModel model)
    {
        SyntaxTree api = CSharpSyntaxTree.ParseText (
            ApiWriter.Write (model, []), (CSharpParseOptions)compilation.SyntaxTrees[0].Options);
        _compilation = compilation.AddSyntaxTrees (api);
        _semantics = _compilation.GetSemanticModel (api);
        _position = api.GetRoot ().DescendantNodes ().OfType<MethodDeclarationSyntax> ()
            .First (m => m.Identifier.ValueText == "Reset").Body!.CloseBraceToken.SpanStart;
    }

    /// <summary>Finds out whether a parameter takes a value as it is, or as one of its base types.</summary>
    /// <param name="value">the type of the value.</param>
    /// <param name="parameter">the type of the parameter.</param>
    /// <returns>whether it does; a parameter of type long? takes a long too, and object takes everything.</returns>
    public bool Fits (string value, string parameter)
    {
        ITypeSymbol source = Find (value);
        ITypeSymbol target = Find (parameter);
        Conversion conversion = _compilation.ClassifyConversion (source, target);
        return IsAny (target) || conversion.IsIdentity || (conversion.IsImplicit && conversion.IsReference)
            || (target is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                && _compilation.ClassifyConversion (source, nullable.TypeArguments[0]).IsIdentity);
    }

    /// <summary>Finds out whether a type is object.</summary>
    /// <param name="type">the type.</param>
    /// <returns>whether it is object or dynamic.</returns>
    public bool IsAny (string type) => IsAny (Find (type));

    private static bool IsAny (ITypeSymbol type) => type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic;

    private ITypeSymbol Find (string type)
    {
        return _semantics.GetSpeculativeTypeInfo (
            _position, SyntaxFactory.ParseTypeName (type), SpeculativeBindingOption.BindAsTypeOrNamespace).Type!;
    }
}
