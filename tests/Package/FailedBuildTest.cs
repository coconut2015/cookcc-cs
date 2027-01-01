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

namespace CookCC.Tests.Package;

/// <summary>Builds that fail or have a warning.</summary>
public class FailedBuildTest
{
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
}
