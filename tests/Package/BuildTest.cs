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
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace CookCC.Tests.Package;

/// <summary>Builds projects with the package, one step after the other as a user does.</summary>
public class BuildTest
{
    private const string Folder = "obj/Debug/cookcc";

    [Fact]
    public void EachBuildDoesOnlyWhatIsNeeded ()
    {
        using TestProject project = new TestProject ();
        Assert.Equal ("1 22 = 0", project.Run ("run"));
        string all = project.Times ();
        Assert.Equal (7, all.Split ('\n').Length);

        project.Run ("build");
        Assert.Equal (all, project.Times ());

        // the tool runs, but neither Java nor the compiler has something new
        string java = project.Times ("grammar.*");
        string code = project.Times ("*.cs");
        string stamp = project.Times ("*.done");
        project.Edit ("Grammar.cs", "number + \" \"", "\"<\" + number + \"> \"");
        Assert.Equal ("<1> <22> = 0", project.Run ("run"));
        Assert.Equal (java, project.Times ("grammar.*"));
        Assert.Equal (code, project.Times ("*.cs"));
        Assert.NotEqual (stamp, project.Times ("*.done"));

        stamp = project.Times ("*.done");
        project.Write ("Other.cs", "class Other { }");
        project.Run ("build");
        Assert.NotEqual (stamp, project.Times ("*.done"));

        project.Edit ("Grammar.cs", "[0-9]+", "[0-9]");
        Assert.Equal ("<1> <2> <2> = 0", project.Run ("run"));
        Assert.NotEqual (java, project.Times ("grammar.*"));

        File.Delete (project[Folder + "/Numbers.cookcc.cs"]);
        Assert.Equal ("<1> <2> <2> = 0", project.Run ("run"));

        // a jar with an older time than the last run
        stamp = project.Times ("*.done");
        File.Copy (TestProject.Jar, project["old.jar"]);
        project.Edit ("App.csproj", "<Nullable>", "<CookCCJar>old.jar</CookCCJar><Nullable>");
        project.Run ("build");
        string first = project.Times ("*.done");
        Assert.NotEqual (stamp, first);
        File.SetLastWriteTimeUtc (project["old.jar"], new DateTime (2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        project.Run ("build");
        Assert.NotEqual (first, project.Times ("*.done"));

        // another name, and then no grammar any more
        project.Edit ("Grammar.cs", "class Numbers", "class Digits");
        project.Edit ("Program.cs", "Numbers", "Digits");
        Assert.Equal ("<1> <2> <2> = 0", project.Run ("run"));
        Assert.Equal (["Digits.cookcc.cs"], Directory.GetFiles (project[Folder], "*.cs", SearchOption.AllDirectories).Select (Path.GetFileName));

        project.Run ("clean");
        Assert.False (Directory.Exists (project[Folder]));
        File.Delete (project["Grammar.cs"]);
        project.Write ("Program.cs", "System.Console.WriteLine (1);");
        project.Edit ("App.csproj", "<CookCCJar>old.jar</CookCCJar>", "");
        (int exitCode, string output) = project.Start (null, "build");
        Assert.True (exitCode == 0, output);
    }

    [Fact]
    public void Errors ()
    {
        using TestProject project = new TestProject ();
        project.Run ("build");
        project.Edit ("Grammar.cs", "[0-9]+", "[0-9+");
        string[] expected =
        [
            "Grammar.cs(9,12,9,13): error COOKCC120: pattern: [0-9+, Unexpected end of input.",
            "The lexer or parser was not generated: see the messages of CookCC.",
        ];

        // once more without a change
        for (int i = 0; i < 2; ++i)
        {
            string[] errors = project.Fail (TestProject.Jar);
            Assert.Equal (2, errors.Length);
            Assert.Equal (expected[0], errors[0]);
            Assert.EndsWith (expected[1], errors[1]);
            Assert.Equal ("", project.Times ("*.cs"));
        }

        project.Edit ("Grammar.cs", "[0-9+", "[0-9]+");
        Assert.Equal ("1 22 = 0", project.Run ("run"));

        // one that the source generator has too
        project.Edit ("Grammar.cs", "Args = new[] { 2 }", "Args = new[] { 3 }");
        Assert.Equal (["COOKCC052"], project.Fail (TestProject.Jar).Where (e => e.Contains ("COOKCC")).Select (e => e.Split (": error ")[1][..9]).Where (e => e[^1] != ' '));
    }

    /// <summary>The second build must not look like a good one: the first one failed because of the warning.</summary>
    [Fact]
    public void WarningsStay ()
    {
        using TestProject project = new TestProject ();
        project.Run ("build");
        project.Edit ("App.csproj", "<TreatWarningsAsErrors>true</TreatWarningsAsErrors>", "");
        project.Edit ("Grammar.cs", "[Lex (\".|\\n\")]", "[Lex (\".\")]");
        (int exitCode, string output) = project.Start (TestProject.Jar, "build");
        Assert.True (exitCode == 0, output);
        string java = project.Times ("grammar.*");

        for (int i = 0; i < 2; ++i)
        {
            Assert.StartsWith ("Grammar.cs(4,22,4,29): error COOKCC101: ", Assert.Single (project.Fail (TestProject.Jar, "-warnaserror")));
        }
        (exitCode, output) = project.Start (TestProject.Jar, "build");
        Assert.True (exitCode == 0, output);
        Assert.Contains (": warning COOKCC101: ", Assert.Single (project.Problems (output)));
        Assert.Equal (java, project.Times ("grammar.*"));
    }

    /// <summary>The shell and MSBuild would both change a name with a %.</summary>
    [Theory]
    [InlineData ("p 100%")]
    [InlineData ("q %PATH% $HOME z")]
    [InlineData ("r a&b (c)' 5% ~")]
    public void NamesOfFolders (string name)
    {
        using TestProject project = new TestProject (folder: name);
        Assert.Equal ("1 22 = 0", project.Run ("run"));
        string times = project.Times ();
        project.Run ("build");
        Assert.Equal (times, project.Times ());
    }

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

    /// <summary>The page of a package shows its README, where links to files of the repository do not work.</summary>
    [Fact]
    public void ReadmeOfThePackage ()
    {
        using ZipArchive package = ZipFile.OpenRead (TestProject.PackageFile);
        using StreamReader reader = new StreamReader (package.GetEntry ("README.md")!.Open ());
        string text = reader.ReadToEnd ();

        Assert.Contains ("](https://", text);
        Assert.DoesNotMatch (@"\]\((?!https://)", text);
    }

    [Fact]
    public void OtherJar ()
    {
        using TestProject project = new TestProject ();

        // a wrong name is an error, and does not mean the jar in the package
        Assert.StartsWith ("cookcc-cs : error COOKCC902: there is no CookCC jar at ", project.Fail (TestProject.Jar, "-p:CookCCJar=none.jar")[0]);

        // the property wins over the variable, and is relative to the project
        File.Copy (TestProject.Jar, project["my jar.jar"]);
        (int exitCode, string output) = project.Start ("none.jar", "build", "-p:CookCCJar=my jar.jar");
        Assert.True (exitCode == 0, output);
        Assert.Contains ("jar=" + project["my jar.jar"] + "\n", project.Response);
    }

    /// <summary>Only Java is needed: the package has CookCC, with the licenses of what is in it.</summary>
    [Fact]
    public void JarInThePackage ()
    {
        using (ZipArchive package = ZipFile.OpenRead (TestProject.PackageFile))
        {
            using MemoryStream jar = new MemoryStream ();
            using (Stream entry = package.GetEntry ("tools/cookcc.jar")!.Open ())
            {
                entry.CopyTo (jar);
            }
            Assert.Equal (File.ReadAllBytes (TestProject.Jar), jar.ToArray ());
            Assert.Single (package.Entries, e => e.Name.EndsWith (".jar"));
            using StreamReader reader = new StreamReader (package.GetEntry ("THIRD-PARTY-NOTICES.txt")!.Open ());
            string notices = reader.ReadToEnd ();
            Assert.All (new[] { "Scriban", "CookXml", "FreeMarker", "Xerces", "XML APIs", "Copyright 2015-2018 The Apache Software Foundation", "World Wide Web Consortium" }, n => Assert.Contains (n, notices));
        }

        using TestProject project = new TestProject ();
        (int exitCode, string output) = project.Start (null, "run");
        Assert.True (exitCode == 0, output);
        Assert.Equal ("1 22 = 0", output.Trim ());
        Assert.Matches (@"\njar=.*[/\\]tools[/\\]cookcc\.jar\n", project.Response);

        // nothing to do in a second build, and the same jar given by its name is another option
        string times = project.Times ();
        Assert.Equal (0, project.Start (null, "build").ExitCode);
        Assert.Equal (times, project.Times ());
        project.Run ("build");
        Assert.NotEqual (times, project.Times ());
    }

    /// <summary>A package has the jar that was given last, even if that one is older than the package before.</summary>
    [Fact]
    public void JarToPack ()
    {
        string folder = Directory.CreateTempSubdirectory ("cookcc jars ").FullName;
        try
        {
            string jar = Path.Combine (Directory.CreateDirectory (Path.Combine (folder, "a;b 5% c")).FullName, "some.jar");
            (int exitCode, string output) = TestProject.Pack (Path.Combine (folder, "one"), jar);
            Assert.NotEqual (0, exitCode);
            Assert.Contains ("error : There is no CookCC jar at " + jar, output);
            Assert.False (Directory.Exists (Path.Combine (folder, "one")));

            // the last one is for a folder with an older package, after a package of the same jar in another folder
            foreach ((string text, string packages) in new[] { ("first", "one"), ("second", "one"), ("third", "two"), ("third", "one") })
            {
                File.WriteAllText (jar, text);
                File.SetLastWriteTimeUtc (jar, new DateTime (2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                (exitCode, output) = TestProject.Pack (Path.Combine (folder, packages), jar);
                Assert.True (exitCode == 0, output);
                using ZipArchive package = ZipFile.OpenRead (Directory.GetFiles (Path.Combine (folder, packages)).Single ());
                using StreamReader reader = new StreamReader (package.GetEntry ("tools/cookcc.jar")!.Open ());
                Assert.Equal (text, reader.ReadToEnd ());
            }
        }
        finally
        {
            Directory.Delete (folder, true);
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

    [Fact]
    public void CodeInAFolderOfTheProject ()
    {
        using TestProject project = new TestProject ("<CookCCCodeFolder>Generated</CookCCCodeFolder>");
        Assert.Equal ("1 22 = 0", project.Run ("run"));
        string code = project.Times ("*", "Generated");
        Assert.StartsWith ("Generated/Numbers.cookcc.cs ", code);

        project.Run ("build");
        project.Run ("clean");
        Assert.Equal (code, project.Times ("*", "Generated"));

        // another machine, without Java and the jar
        string[] options = ["-p:CookCCGenerate=false", "-p:TreatWarningsAsErrors=false"];
        (int exitCode, string output) = project.Start (null, ["build", .. options]);
        Assert.True (exitCode == 0 && project.Problems (output).Length == 0, output);
        Assert.Equal ("1 22 = 0", project.Run ("exec", $"bin/Debug/{TestProject.Framework}/App.dll"));

        project.Edit ("Grammar.cs", "[0-9]+", "[0-9]");
        (exitCode, output) = project.Start (null, ["build", .. options]);
        Assert.Equal (0, exitCode);
        Assert.StartsWith ("Grammar.cs(4,22): warning COOKCC080: ", Assert.Single (project.Problems (output)));
    }

    /// <summary>What an IDE does all the time.</summary>
    [Fact]
    public void DesignTimeBuildRunsNothing ()
    {
        using TestProject project = new TestProject ();
        project.Run ("restore");
        string[] design = ["msbuild", "-nologo", "-nodeReuse:false", "-t:Compile", "-p:DesignTimeBuild=true", "-p:SkipCompilerExecution=true", "-p:ProvideCommandLineArgs=true", "-p:NonExistentFile=none.cs", "-getItem:CscCommandLineArgs"];

        (int exitCode, string output) = project.Start (null, design);
        Assert.True (exitCode == 0, output);
        Assert.False (Directory.Exists (project[Folder]));
        Assert.DoesNotContain ("cookcc.cs", output);

        project.Run ("build");
        string times = project.Times ();
        (exitCode, output) = project.Start (null, design);
        Assert.True (exitCode == 0, output);
        Assert.Contains ("Numbers.cookcc.cs", output);
        Assert.Equal (times, project.Times ());
    }

    /// <summary>Settings that change what the source means, or where its files are.</summary>
    [Fact]
    public void SettingsOfTheProject ()
    {
        using TestProject project = new TestProject ("<ImplicitUsings>enable</ImplicitUsings><RootNamespace>Other.Name</RootNamespace>"
            + "<DefineConstants>$(DefineConstants);DIGIT</DefineConstants><CookCCHeaderFile>Header.txt</CookCCHeaderFile>");
        project.Edit ("App.csproj", $" Version=\"{TestProject.Version}\"", "");
        project.Write ("Directory.Packages.props", $"""
            <Project>
              <PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>
              <ItemGroup><PackageVersion Include="CookCC" Version="{TestProject.Version}" /></ItemGroup>
            </Project>
            """);
        project.Write ("Directory.Build.props", "<Project><PropertyGroup><BaseIntermediateOutputPath>$(MSBuildThisFileDirectory)work files/</BaseIntermediateOutputPath></PropertyGroup></Project>");
        project.Write ("Header.txt", "// Mine");
        project.Edit ("Grammar.cs", "[Lex (\"[0-9]+\"", "#if DIGIT\n    [Lex (\"[0-9]\", Token = Token.NUMBER)]\n#endif\n    [Lex (\"[0-9][0-9]+\"");
        project.Edit ("Grammar.cs", "private void Add (long number)", "private void Add (long number, List<int>? implicitUsing = null)");
        project.Edit ("Grammar.cs", "Args = new[] { 2 }", "Args = new[] { 2, 1 }");

        Assert.Equal ("1 22 = 0", project.Run ("run"));

        Assert.StartsWith ("// Mine\n// <auto-generated/>", File.ReadAllText (project["work files/Debug/cookcc/Numbers.cookcc.cs"]));
        project.Write ("Header.txt", "// New");
        project.Run ("build");
        Assert.StartsWith ("// New\n", File.ReadAllText (project["work files/Debug/cookcc/Numbers.cookcc.cs"]));
    }

    [Fact]
    public void ExampleIsPublished ()
    {
        using TestProject project = new TestProject ("<RootNamespace>Examples</RootNamespace>");
        string example = Path.Combine (TestProject.Repository, "examples", "Calculator");
        File.Delete (project["Grammar.cs"]);
        File.Copy (Path.Combine (example, "Calculator.cs"), project["Calculator.cs"]);
        File.Copy (Path.Combine (example, "Program.cs"), project["Program.cs"], true);

        Assert.Equal ("7\n-3.5", project.Run ("run"));
        project.Run ("publish", "-c", "Release", "--ucr", "--self-contained", "false", "-p:UseAppHost=false", "-o", "out");

        Assert.Equal ("7\n-3.5", project.Run ("out/App.dll"));
        Assert.Equal ("15", project.Run ("out/App.dll", "print 5 * (1 + 2);"));
        Assert.DoesNotContain (Directory.GetFiles (project["out"]), f => Path.GetFileName (f).StartsWith ("CookCC"));
    }

    /// <summary>A library does not give its users the package, with the PrivateAssets that "dotnet add package" writes.</summary>
    [Fact]
    public void LibraryHasNoDependency ()
    {
        using TestProject project = new TestProject ("<PackageId>Numbers.Library</PackageId>");
        project.Edit ("App.csproj", "<OutputType>Exe</OutputType>", "");
        File.Delete (project["Program.cs"]);

        project.Run ("pack", "-o", "out");

        using ZipArchive package = ZipFile.OpenRead (Assert.Single (Directory.GetFiles (project["out"], "*.nupkg")));
        using StreamReader reader = new StreamReader (package.GetEntry ("Numbers.Library.nuspec")!.Open ());
        Assert.DoesNotContain ("\"CookCC\"", reader.ReadToEnd ());
    }
}
