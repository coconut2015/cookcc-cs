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
namespace CookCC.Tool;

/// <summary>
/// What the build knows about a project, from a response file with one <c>key=value</c> on each line: <c>roslyn</c>,
/// <c>langversion</c>, <c>nullable</c>, <c>jar</c>, <c>output</c>, <c>code</c>, <c>header</c>, <c>done</c>,
/// <c>tools</c>, and any number of <c>define</c>, <c>ref</c> and <c>source</c>.
/// </summary>
internal sealed class ProjectInput
{
    /// <summary>The folder with the Roslyn of the SDK that builds the project.</summary>
    public string RoslynDirectory { get; private set; } = "";

    /// <summary>The C# version, as in the LangVersion property.</summary>
    public string LanguageVersion { get; private set; } = "default";

    /// <summary>The Nullable property.</summary>
    public string Nullable { get; private set; } = "disable";

    /// <summary>The CookCC jar, or null.</summary>
    public string? Jar { get; private set; }

    /// <summary>The folder for what the tool writes, or null.</summary>
    public string? Output { get; private set; }

    /// <summary>The folder for the C# code, or null if it is the same one.</summary>
    public string? Code { get; private set; }

    /// <summary>A file with the header of the generated files, or null.</summary>
    public string? HeaderFile { get; private set; }

    /// <summary>The name of a file to write into the output folder after a good run, or null.</summary>
    public string? Done { get; private set; }

    /// <summary>The symbols for <c>#if</c>.</summary>
    public List<string> Symbols { get; } = [];

    /// <summary>The referenced assemblies.</summary>
    public List<string> References { get; } = [];

    /// <summary>The C# files.</summary>
    public List<string> Sources { get; } = [];

    /// <summary>Reads a response file.</summary>
    /// <param name="file">the file.</param>
    /// <returns>its content.</returns>
    /// <exception cref="ToolException">if it cannot be read or is wrong.</exception>
    public static ProjectInput Read (string file)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines (file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.BadInput, $"cannot read {file}: {ex.Message}");
        }

        ProjectInput input = new ProjectInput ();
        for (int i = 0; i < lines.Length; ++i)
        {
            if (lines[i] == "")
            {
                continue;
            }
            int equals = lines[i].IndexOf ('=');
            string value = lines[i][(equals + 1)..];
            switch (equals < 0 ? "" : lines[i][..equals])
            {
                case "roslyn":
                    input.RoslynDirectory = value;
                    break;
                case "tools":
                    // only makes the file another one when the tools are others
                    break;
                case "langversion":
                    // the property is empty when neither the project nor the SDK sets it
                    input.LanguageVersion = value == "" ? "default" : value;
                    break;
                case "nullable":
                    input.Nullable = value == "" ? "disable" : value;
                    break;
                case "jar":
                    input.Jar = value == "" ? null : value;
                    break;
                case "output":
                    input.Output = value == "" ? null : value;
                    break;
                case "code":
                    input.Code = value == "" ? null : value;
                    break;
                case "header":
                    input.HeaderFile = value == "" ? null : value;
                    break;
                case "done":
                    input.Done = value == "" ? null : value;
                    break;
                case "define":
                    // DefineConstants as it is in MSBuild
                    input.Symbols.AddRange (value.Split ([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries));
                    break;
                case "ref":
                    input.References.Add (value);
                    break;
                case "source" when value != "" && !value.Contains ('\0'):
                    // The order of the files of a grammar is that of their paths, and the compiler gives the source
                    // generator full ones.
                    input.Sources.Add (Path.GetFullPath (value));
                    break;
                default:
                    throw new ToolException (ToolException.BadInput, $"{file}, line {i + 1}: cannot read \"{lines[i]}\"");
            }
        }
        return input;
    }
}
