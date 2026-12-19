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
using System.Reflection;
using System.Runtime.Loader;

// tool <response file>. Lines are key=value: roslyn, define, langversion, output, ref, source.

Dictionary<string, List<string>> input = File.ReadAllLines (args[0]).Where (l => l.Contains ('='))
    .GroupBy (l => l[..l.IndexOf ('=')]).ToDictionary (g => g.Key, g => g.Select (l => l[(l.IndexOf ('=') + 1)..]).Where (v => v != "").ToList ());

// Use the compiler of the SDK, so that its C# version is the project's
string? roslyn = input.GetValueOrDefault ("roslyn")?.FirstOrDefault ();
if (roslyn != null)
{
    foreach (string name in new[] { "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp" })
    {
        AssemblyLoadContext.Default.LoadFromAssemblyPath (Path.GetFullPath (Path.Combine (roslyn, name + ".dll")));
    }
}
return CookCC.Spikes.Step.Run (input);
