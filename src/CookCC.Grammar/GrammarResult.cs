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
using Microsoft.CodeAnalysis;

namespace CookCC.Grammar;

/// <summary>A grammar class as it was read.</summary>
/// <param name="Model">the grammar; null if its class is declared in a way that nothing can be added to it.</param>
/// <param name="Messages">what is wrong with it.</param>
/// <param name="Positions">where the parts of the model are.</param>
/// <param name="Implemented">the methods that the file of the build step has bodies for, with their parameter types.</param>
/// <param name="BuiltFrom">the hash of the grammar that this file was made from, or null if there is none.</param>
internal sealed record GrammarResult (
    GrammarModel? Model,
    EquatableArray<GrammarMessage> Messages,
    EquatableArray<PositionOf> Positions,
    EquatableArray<string> Implemented,
    string? BuiltFrom);

/// <summary>Where a part of the model is.</summary>
/// <param name="Part">such as <c>l0</c> for the first [Lex], <c>l0.pattern</c> for its pattern, or
/// <c>class</c> for the name of the class.</param>
/// <param name="Range">the place.</param>
internal sealed record PositionOf (string Part, SourceRange Range);

/// <summary>An error or a warning for the user.</summary>
/// <param name="Id">the id of one of <see cref="Messages"/>.</param>
/// <param name="Range">where it is.</param>
/// <param name="Arguments">what goes into the text.</param>
internal sealed record GrammarMessage (string Id, SourceRange Range, EquatableArray<string> Arguments)
{
    public Diagnostic ToDiagnostic ()
    {
        object[] arguments = new object[Arguments.Count];
        for (int i = 0; i < arguments.Length; ++i)
        {
            arguments[i] = Arguments[i];
        }
        return Diagnostic.Create (Messages.Get (Id), Range.ToLocation (), arguments);
    }
}
