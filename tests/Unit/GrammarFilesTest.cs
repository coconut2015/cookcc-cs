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
using CookCC.Grammar;
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>What is left on the disk, and the built tool.</summary>
public class GrammarFilesTest : GrammarBuilderTest
{
    [Fact]
    public void ClassWithoutAnythingNeedsNoCookCC ()
    {
        XtxFile tables = Tables ("[CookCCOption] partial class G { }");

        Assert.Null (tables.Lexer);
        Assert.Null (tables.Parser);
    }

    /// <summary>The tables of the last good run would fit the code of none.</summary>
    [Theory]
    [InlineData ("\"a(\"")]
    [InlineData ("1")]
    public void FailedRunLeavesNoTables (string pattern)
    {
        using TempDirectory temp = new TempDirectory ();
        string tables = Path.Combine (temp.Path, "out", "grammar.xtx");
        Build (temp, Lexer ("\"a\""));
        Assert.True (File.Exists (tables));

        if (pattern == "1")
        {
            File.WriteAllText (Path.Combine (temp.Path, "broken.jar"), "no jar");
            string response = Path.Combine (temp.Path, "cookcc.rsp");
            GrammarBuilder builder = new GrammarBuilder (
                () => CookCCRunner.Find (Path.Combine (temp.Path, "broken.jar"), Environment.GetEnvironmentVariable), temp.Path);
            Directory.Move (Path.Combine (temp.Path, "out"), Path.Combine (temp.Path, "G"));
            tables = Path.Combine (temp.Path, "G", "grammar.xtx");

            ToolException ex = Assert.Throws<ToolException> (() => builder.Build (ProjectInput.Read (response), TextWriter.Null));

            Assert.Equal (ToolException.CookCCFailed, ex.Id);
            Assert.Contains ("is not a CookCC jar", ex.Message);
        }
        else
        {
            Assert.Null (Build (temp, Lexer (pattern)).Tables);
        }
        Assert.False (File.Exists (tables));
    }

    [Fact]
    public void FolderThatCannotBeWritten ()
    {
        using TempDirectory temp = new TempDirectory ();
        temp.Write ("out", "a file");

        Assert.Equal (ToolException.CannotWrite, Assert.Throws<ToolException> (() => Build (temp, Lexer ("\"a\""))).Id);
    }

    /// <summary>
    /// Java puts the name of the folder before a relative name of the jar, and Windows has a limit for both together. A
    /// device such as NUL cannot be a folder there.
    /// </summary>
    [Fact]
    public void LongAndReservedNames ()
    {
        using TempDirectory temp = new TempDirectory ();
        string name = new string ('n', 244 - temp.Path.Length);
        string source = temp.Write ("G.cs", $"[CookCC.CookCCOption] partial class {name} {{ [CookCC.Lex (\"a\")] void L () {{ }} }}\n"
            + "[CookCC.CookCCOption] partial class Nul { [CookCC.Lex (\"a\")] void L () { } }");
        string response = temp.Write ("r", string.Join ("\n",
            ["source=" + source, .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        StringWriter messages = new StringWriter ();

        Assert.True (new GrammarBuilder (() => CookCCRunner.Find (TestEnvironment.Jar, Environment.GetEnvironmentVariable), temp.Path)
            .Build (ProjectInput.Read (response), messages), messages.ToString ());

        Assert.True (File.Exists (Path.Combine (temp.Path, "_Nul.cookcc.cs")));
        Assert.True (File.Exists (Path.Combine (temp.Path, name + ".cookcc.cs")));
    }

    /// <summary>A file that keeps its time does not make the build do anything again.</summary>
    [Fact]
    public void SameCodeIsNotWrittenAgain ()
    {
        using TempDirectory temp = new TempDirectory ();
        string code = Path.Combine (temp.Path, "out.cookcc.cs");
        Build (temp, Lexer ("\"a\""));
        DateTime time = new DateTime (2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc (code, time);

        Build (temp, Lexer ("\"a\""));
        Assert.Equal (time, File.GetLastWriteTimeUtc (code));

        Build (temp, Lexer ("\"b\""));
        Assert.NotEqual (time, File.GetLastWriteTimeUtc (code));
    }

    /// <summary>The whole tool, with two grammars: the good one is built although the other one has an error.</summary>
    [Fact]
    public void Tool ()
    {
        using TempDirectory temp = new TempDirectory ();
        string source = temp.Write ("Größe 中.cs", "namespace App.中;\n[CookCC.CookCCOption] partial class Bad { [CookCC.Lex (\"é中(\")] void L () { } }\n"
            + "[CookCC.CookCCOption] partial class Größe<T> { [CookCC.Lex (\"é\")] void L () { } }\n"
            + "[CookCC.CookCCOption] class NotPartial { }");
        string response = temp.Write ("cookcc.rsp", string.Join ("\n", ["roslyn=" + TestEnvironment.RoslynDirectory, "source=" + source,
            .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        string folder = Path.Combine (temp.Path, "obj", "中");

        (int exitCode, string output, string error) = TestEnvironment.RunTool (
            "--generate", response, "--output", folder, "--jar", TestEnvironment.Jar);

        Assert.Equal ("", output);
        Assert.Equal (CommandLine.Failure, exitCode);
        Assert.Equal (
        [
            $"{source}(2,60,2,60): error COOKCC120: pattern: é中(, parse error.",
            $"{source}(3,37,3,42): warning COOKCC101: The following states do not have patterns that cover all character sets: [INITIAL]",
            $"{source}(3,37,3,42): warning COOKCC107: The following states have no <<EOF>> rule: [INITIAL]",
            $"{source}(4,29,4,39): error COOKCC001: The grammar class 'NotPartial' must be partial, since CookCC writes the rest of it",
        ], error.ReplaceLineEndings ("\n").TrimEnd ().Split ('\n'));
        Assert.True (File.Exists (Path.Combine (folder, "App.中.Größe{T}", "grammar.xtx")));
        Assert.False (File.Exists (Path.Combine (folder, "App.中.Bad", "grammar.xtx")));
        Assert.StartsWith ("// <auto-generated/>\n", File.ReadAllText (Path.Combine (folder, "App.中.Größe{T}.cookcc.cs")));
        Assert.False (File.Exists (Path.Combine (folder, "App.中.Bad.cookcc.cs")));
    }
}
