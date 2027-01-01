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
using System.Runtime.InteropServices;

namespace CookCC.Tests.Package;

/// <summary>Builds of one project that differ in something, such as the runtime or the configuration.</summary>
public class SharedFolderTest
{
    /// <summary>They share the folder of the generated files, as any two builds with the same configuration do.</summary>
    [Fact]
    public async Task SeveralRuntimesAtOnce ()
    {
        using TestProject project = new TestProject ("<UseAppHost>false</UseAppHost><SelfContained>false</SelfContained>"
            + "<RuntimeIdentifiers>win-x64;linux-x64;linux-arm64</RuntimeIdentifiers>");
        project.Run ("restore");
        for (int round = 0; round < 3; ++round)
        {
            project.Edit ("Grammar.cs", "class Numbers\n{", "class Numbers\n{\n    // " + round);
            project.Edit ("Grammar.cs", "[0-9]", "[0-9]?[0-9]");
            (int ExitCode, string Output)[] builds = await Task.WhenAll (new[] { "win-x64", "linux-x64", "linux-arm64" }
                .Select (r => Task.Run (() => project.Start (TestProject.Jar, "build", "--no-restore", "-r", r))));

            Assert.All (builds, b => Assert.True (b.ExitCode == 0 && project.Problems (b.Output).Length == 0, b.Output));
        }
        // the system does not matter for a program without native code, but the processor does
        string runtime = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
        Assert.Equal ("1 22 = 0", project.Run ("exec", $"bin/Debug/{TestProject.Framework}/{runtime}/App.dll"));
    }

    /// <summary>One build after the other uses the folder for a grammar that is not the same.</summary>
    [Fact]
    public void OtherSymbolsWithTheSameConfiguration ()
    {
        using TestProject project = new TestProject ("<DefineConstants>$(DefineConstants);$(Extra)</DefineConstants>");
        project.Edit ("Grammar.cs", "[Lex (\"[0-9]+\", Token = Token.NUMBER)]", "#if ONE\n    [Lex (\"[0-9]\", Token = Token.NUMBER)]\n#else\n    [Lex (\"[0-9]+\", Token = Token.NUMBER)]\n#endif");
        string program = $"bin/Debug/{TestProject.Framework}/App.dll";
        string[][] builds = [["build"], ["build", "-p:Extra=ONE", "-p:IntermediateOutputPath=obj/one/", "-p:OutDir=bin/one/"]];

        for (int i = 0; i < 2; ++i)
        {
            project.Run (builds[0]);
            project.Run (builds[1]);
            Assert.Equal ("1 22 = 0", project.Run ("exec", program));
            Assert.Equal ("1 2 2 = 0", project.Run ("exec", "bin/one/App.dll"));
        }
    }

    /// <summary>Both use the files of one run, and other configurations have their own.</summary>
    [Fact]
    public async Task SeveralFrameworksAndConfigurationsAtOnce ()
    {
        using TestProject project = new TestProject ("<EnableWindowsTargeting>true</EnableWindowsTargeting><DefineConstants>$(DefineConstants);$(Configuration)_</DefineConstants>",
            $"\n  {TestProject.Framework};{TestProject.Framework}-windows ");
        project.Edit ("Grammar.cs", "public partial", "\n#if Release_\n[Shortcut (\"unused\", \"a\")]\n#endif\npublic partial");
        project.Run ("restore");

        (int ExitCode, string Output)[] builds = await Task.WhenAll (new[] { "Debug", "Release" }
            .Select (c => Task.Run (() => project.Start (TestProject.Jar, "build", "--no-restore", "-m", "-c", c))));

        Assert.All (builds, b => Assert.True (b.ExitCode == 0 && project.Problems (b.Output).Length == 0, b.Output));
        foreach (string configuration in new[] { "Debug", "Release" })
        {
            string file = project[$"obj/{configuration}/cookcc/Numbers/grammar.xcc"];
            Assert.Equal (configuration == "Release", File.ReadAllText (file).Contains ("unused"));
            foreach (string framework in new[] { TestProject.Framework, TestProject.Framework + "-windows" })
            {
                Assert.Equal ("1 22 = 0", project.Run ("exec", $"bin/{configuration}/{framework}/App.dll"));
            }
        }
        // only the second framework, whose symbols are others
        project.Run ("clean");
        project.Run ("build", "-f", TestProject.Framework + "-windows");
        Assert.NotEqual ("", project.Times ("*.cs"));
    }

    /// <summary>
    /// The target frameworks share the folder with the generated files, so only one of them deletes it. Many files make it
    /// likely that two would do it at the same time.
    /// </summary>
    [Fact]
    public void CleanOfSeveralFrameworks ()
    {
        using TestProject project = new TestProject ("<EnableWindowsTargeting>true</EnableWindowsTargeting>",
            $"{TestProject.Framework};{TestProject.Framework}-windows");
        project.Run ("restore");
        for (int run = 0; run < 3; ++run)
        {
            for (int i = 0; i < 300; ++i)
            {
                project.Write ($"obj/Debug/cookcc/G{i}/grammar.xcc", "");
            }

            project.Run ("clean", "-m");

            Assert.False (Directory.Exists (project["obj/Debug/cookcc"]));
        }
    }

    /// <summary>The first target framework that has the package does the work for all.</summary>
    [Fact]
    public void PackageForOneOfSeveralFrameworks ()
    {
        string framework = TestProject.Framework + "-windows";
        using TestProject project = new TestProject ("<EnableWindowsTargeting>true</EnableWindowsTargeting>",
            $"{TestProject.Framework};{framework}");
        string condition = $"Condition=\"'$(TargetFramework)' == '{framework}'\"";
        project.Edit ("App.csproj", "PrivateAssets=\"all\"", "PrivateAssets=\"all\" " + condition);
        project.Edit ("App.csproj", "</ItemGroup>", $"</ItemGroup><ItemGroup {condition.Replace ("==", "!=")}>"
            + "<Compile Remove=\"*.cs\" /><Compile Include=\"Other.txt\" /></ItemGroup>");
        project.Write ("Other.txt", "System.Console.WriteLine (\"other\");");

        project.Run ("build");

        Assert.Equal ("1 22 = 0", project.Run ("exec", $"bin/Debug/{framework}/App.dll"));
        Assert.True (Directory.Exists (project["obj/Debug/cookcc"]));
        project.Run ("clean");
        Assert.False (Directory.Exists (project["obj/Debug/cookcc"]));
    }
}
