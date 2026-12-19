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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

public class CookCCRunnerTest
{
    private static (string, string?)[] RealJava =>
        [("JAVA_HOME", Environment.GetEnvironmentVariable ("JAVA_HOME")), ("PATH", Environment.GetEnvironmentVariable ("PATH"))];

    private static string JavaName => OperatingSystem.IsWindows () ? "java.exe" : "java";

    private static CookCCRunner Find (string? option, params (string Name, string? Value)[] environment)
    {
        return CookCCRunner.Find (option, name => environment.FirstOrDefault (e => e.Name == name).Value);
    }

    [Fact]
    public void RunsTheJar ()
    {
        using TempDirectory temp = new TempDirectory ();
        string jar = Path.Combine (temp.Path, "cookcc.jar");
        File.Copy (TestEnvironment.Jar, jar);

        Assert.StartsWith ("CookCC version ", Find (jar, RealJava).CheckVersion ());
    }

    [Fact]
    public void ReportsAFailedRun ()
    {
        using TempDirectory temp = new TempDirectory ();

        (int exitCode, string output, string error) = Find (TestEnvironment.Jar, RealJava)
            .Run (temp.Path, "-lang", "xtx", "missing.xcc");

        Assert.NotEqual (0, exitCode);
        Assert.Contains ("missing.xcc", output + error);
    }

    [Fact]
    public void RunsInAFolderBehindASymbolicLink ()
    {
        if (OperatingSystem.IsWindows ())
        {
            return;     // links need a special right there, and ".." is resolved before them
        }
        using TempDirectory temp = new TempDirectory ();
        string jar = Path.Combine (temp.Path, "jars", "cookcc.jar");
        Directory.CreateDirectory (Path.GetDirectoryName (jar)!);
        File.Copy (TestEnvironment.Jar, jar);
        Directory.CreateDirectory (Path.Combine (temp.Path, "real", "deep", "er", "proj"));
        Directory.CreateSymbolicLink (Path.Combine (temp.Path, "short"), Path.Combine (temp.Path, "real", "deep", "er"));

        (int exitCode, string output, string error) = Find (jar, RealJava).Run (Path.Combine (temp.Path, "short", "proj"), "-help");

        Assert.Equal (0, exitCode);
        Assert.StartsWith ("CookCC version ", output + error);
    }

    [Fact]
    public void JavaHomeComesBeforeThePath ()
    {
        using TempDirectory temp = new TempDirectory ();
        string home = temp.Write (Path.Combine ("home", "bin", JavaName), "");
        string path = temp.Write (Path.Combine ("path", JavaName), "");
        string jar = temp.Write ("cookcc.jar", "");
        string entries = Path.PathSeparator + temp.Path + Path.PathSeparator + Path.GetDirectoryName (path);

        Assert.Equal (home, Find (jar, ("JAVA_HOME", Path.Combine (temp.Path, "home")), ("PATH", entries)).Java);
        Assert.Equal (path, Find (jar, ("JAVA_HOME", ""), ("PATH", entries)).Java);
    }

    [Fact]
    public void TheOptionComesBeforeTheVariable ()
    {
        using TempDirectory temp = new TempDirectory ();
        temp.Write (Path.Combine ("bin", JavaName), "");
        string option = temp.Write ("option.jar", "");
        string variable = temp.Write ("variable.jar", "");
        (string, string?)[] environment = [("JAVA_HOME", temp.Path), ("COOKCC_JAR", variable)];

        Assert.Equal (option, Find (option, environment).Jar);
        Assert.Equal (variable, Find (null, environment).Jar);
    }

    [Fact]
    public void NoJava ()
    {
        using TempDirectory temp = new TempDirectory ();

        ToolException none = Assert.Throws<ToolException> (() => Find ("some.jar", ("PATH", temp.Path)));
        ToolException wrongHome = Assert.Throws<ToolException> (
            () => Find ("some.jar", ("JAVA_HOME", temp.Path), ("PATH", Environment.GetEnvironmentVariable ("PATH"))));

        Assert.Equal (ToolException.NoJava, none.Id);
        Assert.Contains ("Install a JDK", none.Message);
        Assert.Equal (ToolException.NoJava, wrongHome.Id);
        Assert.Contains ("JAVA_HOME is " + temp.Path, wrongHome.Message);
    }

    [Fact]
    public void JavaThatDoesNotStart ()
    {
        using TempDirectory temp = new TempDirectory ();
        temp.Write (Path.Combine ("bin", JavaName), "not a program");
        CookCCRunner runner = Find (temp.Write ("cookcc.jar", ""), ("JAVA_HOME", temp.Path));

        Assert.Equal (ToolException.NoJava, Assert.Throws<ToolException> (() => runner.Run (temp.Path)).Id);
    }

    [Fact]
    public void NoJar ()
    {
        ToolException none = Assert.Throws<ToolException> (() => Find (null, RealJava));
        ToolException option = Assert.Throws<ToolException> (() => Find ("missing.jar", RealJava));
        ToolException variable = Assert.Throws<ToolException> (
            () => Find (null, [.. RealJava, ("COOKCC_JAR", "missing.jar")]));

        Assert.All ([none, option, variable], ex => Assert.Equal (ToolException.NoJar, ex.Id));
        Assert.Contains ("no CookCC jar at missing.jar", option.Message);
        Assert.Contains ("missing.jar (from COOKCC_JAR)", variable.Message);
    }

    [Fact]
    public void JarThatIsNotCookCC ()
    {
        using TempDirectory temp = new TempDirectory ();
        string broken = temp.Write ("broken.jar", "not a jar");
        string empty = Path.Combine (temp.Path, "empty.jar");
        using (ZipArchive zip = ZipFile.Open (empty, ZipArchiveMode.Create))
        {
            zip.CreateEntry ("nothing.txt");
        }

        Assert.All ([broken, empty], jar =>
        {
            ToolException ex = Assert.Throws<ToolException> (() => Find (jar, RealJava).CheckVersion ());
            Assert.Equal (ToolException.CookCCFailed, ex.Id);
            Assert.Contains ("is not a CookCC jar", ex.Message);
        });
    }
}
