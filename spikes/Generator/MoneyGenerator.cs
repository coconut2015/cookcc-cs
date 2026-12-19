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

namespace CookCC.Spikes
{
    /// <summary>Some other generator in the user's project, whose type a grammar action returns.</summary>
    [Generator (LanguageNames.CSharp)]
    public sealed class MoneyGenerator : IIncrementalGenerator
    {
        public void Initialize (IncrementalGeneratorInitializationContext context)
        {
            context.RegisterSourceOutput (context.CompilationProvider.Select (static (c, _) => c.AssemblyName == "BuildStepApp"),
                static (c, use) =>
                {
                    if (use)
                    {
                        c.AddSource ("Money.g.cs", "namespace Gen { public struct Money { public int Cents; } }");
                    }
                });
        }
    }
}
