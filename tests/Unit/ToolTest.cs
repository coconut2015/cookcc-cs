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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>The built tool as a program of its own, with the runtime and the Roslyn of the SDK that runs the tests.</summary>
public class ToolTest
{
    /// <summary>
    /// CI says which .NET it is there to test; a newer runtime on the machine would be used without a word. That the
    /// tool runs on the same one is in <see cref="ReadsAProjectWithTheRoslynOfTheSdk"/>.
    /// </summary>
    [Fact]
    public void RunsOnTheExpectedRuntime ()
    {
        string? expected = Environment.GetEnvironmentVariable ("COOKCC_EXPECTED_RUNTIME");

        Assert.Equal (expected ?? Environment.Version.ToString (2), Environment.Version.ToString (2));
    }

    [Fact]
    public void ReadsAProjectWithTheRoslynOfTheSdk ()
    {
        using TempDirectory temp = new TempDirectory ();
        // SDK 10 and newer know C# 14, which Roslyn 4.8 cannot read
        bool modern = int.Parse (Path.GetFileName (TestEnvironment.SdkDirectory).Split ('.')[0]) >= 10;
        string language = modern ? "14.0" : "12.0";
        string source = temp.Write ("Calculator.cs", "namespace App;\n[CookCC.CookCCOption] partial class Calculator { }\n"
            + (modern ? "static class E { extension (string s) { public int Twice => s.Length * 2; } }\n" : ""));
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            ["roslyn=" + TestEnvironment.RoslynDirectory, "langversion=" + language, "source=" + source,
            .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));

        (int exitCode, string output, string error) = TestEnvironment.RunTool ("--dump-model", response);

        Assert.Equal ("", error);
        Assert.Equal (0, exitCode);
        string roslyn = Path.Combine (TestEnvironment.RoslynDirectory, "Microsoft.CodeAnalysis.dll");
        Assert.Equal (
        [
            "runtime " + Environment.Version,
            "roslyn " + AssemblyName.GetAssemblyName (roslyn).Version,
            "language " + language,
            "syntax errors 0",
            "grammar App.Calculator:",
            "  Model:",
        ], output.ReplaceLineEndings ("\n").Split ('\n').Take (6));
    }

    [Theory]
    [InlineData ("", "has no roslyn= line")]
    [InlineData ("roslyn=no such folder", "cannot load the Roslyn of the .NET SDK")]
    public void NoRoslyn (string line, string message)
    {
        using TempDirectory temp = new TempDirectory ();

        (int exitCode, _, string error) = TestEnvironment.RunTool ("--dump-model", temp.Write ("cookcc.rsp", line));

        Assert.Equal (CommandLine.Failure, exitCode);
        Assert.StartsWith ("cookcc-cs : error " + ToolException.NoRoslyn, error);
        Assert.Contains (message, error);
    }

    [Fact]
    public void Check ()
    {
        (int exitCode, string output, string error) = TestEnvironment.RunTool ("--check", "--jar", TestEnvironment.Jar);

        Assert.Equal ("", error);
        Assert.Equal (0, exitCode);
        Assert.Contains ("CookCC version ", output);
    }

    [Fact]
    public void UnknownOption ()
    {
        (int exitCode, _, string error) = TestEnvironment.RunTool ("--nothing");

        Assert.Equal (CommandLine.Usage, exitCode);
        Assert.Contains ("unknown option --nothing", error);
    }
}
