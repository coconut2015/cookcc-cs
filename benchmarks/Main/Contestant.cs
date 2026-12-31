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
using Benchmarks.Contestants;

namespace Benchmarks;

/// <summary>The functions of one tool, for the check and the first parse. All throw an exception for a wrong text.</summary>
public sealed record Contestant (string Name, Func<string, double> Calc, Func<string, object?> Json, Func<string, int>? Tokens)
{
    public static readonly IReadOnlyList<Contestant> All =
    [
        new Contestant ("Handwritten", Handwritten.Calc, Handwritten.Json, Handwritten.Tokens),
        new Contestant ("CookCC", CookCCCompressed.CalcGrammar.Parse, CookCCCompressed.JsonGrammar.Parse, CookCCCompressed.JsonTokens.Count),
        new Contestant ("CookCCEcs", CookCCEcs.CalcGrammar.Parse, CookCCEcs.JsonGrammar.Parse, CookCCEcs.JsonTokens.Count),
        new Contestant ("GplexGppg", Gplex.Calc, Gplex.Json, Gplex.Tokens),
        new Contestant ("Antlr", Antlr.Calc, Antlr.Json, Antlr.Tokens),
        new Contestant ("Parlot", ParlotFluent.Calc, ParlotFluent.Json, null),
        new Contestant ("Csly", Csly.Calc, Csly.Json, Csly.Tokens),
    ];
}
