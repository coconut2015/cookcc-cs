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

namespace CookCC.Tests.Package;

/// <summary>What is in a package, and what a project with it gives to others.</summary>
public class PackageTest
{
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
        // first the package for the tests: packing twice at the same time fails, since both write the same files
        _ = TestProject.PackageFile;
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
