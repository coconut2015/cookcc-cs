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

// The classes run at the same time, and their builds use several processors themselves. Two at once are what a small
// machine of the CI can take.
[assembly: CollectionBehavior (MaxParallelThreads = 2)]

namespace CookCC.Tests.Package;

/// <summary>Builds a project with the package, one step after the other as a user does.</summary>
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
}
