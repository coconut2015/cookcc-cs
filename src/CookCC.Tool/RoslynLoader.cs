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

namespace CookCC.Tool;

/// <summary>
/// Loads the Roslyn of the SDK that builds the project, since an older one cannot read newer C#. The tool is only
/// compiled against Roslyn and has no copy of its own.
/// </summary>
internal static class RoslynLoader
{
    private static readonly string[] _assemblies = ["Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp"];

    /// <summary>Loads Roslyn. No method that names a Roslyn type may run before this.</summary>
    /// <param name="directory">the folder Roslyn/bincore of an SDK.</param>
    /// <exception cref="ToolException">if there is no usable Roslyn.</exception>
    public static void Load (string directory)
    {
        if (directory == "")
        {
            throw new ToolException (ToolException.NoRoslyn, "the response file has no roslyn= line");
        }
        foreach (string name in _assemblies)
        {
            string file = Path.Combine (Path.GetFullPath (directory), name + ".dll");
            Version found;
            try
            {
                found = AssemblyLoadContext.Default.LoadFromAssemblyPath (file).GetName ().Version!;
            }
            catch (Exception ex) when (ex is IOException or BadImageFormatException)
            {
                throw new ToolException (ToolException.NoRoslyn, $"cannot load the Roslyn of the .NET SDK: {ex.Message}");
            }
            Version wanted = typeof (RoslynLoader).Assembly.GetReferencedAssemblies ().Single (a => a.Name == name).Version!;
            if (found < wanted)
            {
                throw new ToolException (ToolException.NoRoslyn,
                    $"{file} is version {found}, but {wanted} is needed: use .NET SDK 8.0.100 or newer");
            }
        }
    }
}
