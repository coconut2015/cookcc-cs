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

namespace CookCC.Generator;

/// <summary>
/// The source generator: adds the attributes to the project. The API part of each grammar class comes with M2.
/// </summary>
[Generator (LanguageNames.CSharp)]
public sealed class GrammarGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize (IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput (
            static c => c.AddSource (AttributeSource.FileName, AttributeSource.Text));
    }
}
