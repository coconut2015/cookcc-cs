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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>Several runs of the tool on one project: what is done again, and what stays on the disk.</summary>
public class BuildFilesTest
{
    private const string A = "[CookCC.CookCCOption] partial class A { [CookCC.Lex (\"a|.|\\n\")] [CookCC.Lex (\"<<EOF>>\", Token = \"$\")] void L () { } }";
    private const string B = "[CookCC.CookCCOption] partial class B { [CookCC.Lex (\"b|.|\\n\")] [CookCC.Lex (\"<<EOF>>\", Token = \"$\")] void L () { } }";

    // Runs the tool and returns its messages. The jar is asked for only if CookCC may have to run.
    private static string Run (TempDirectory temp, string source, string? jar = null, params string[] lines)
    {
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            [.. lines, "source=" + temp.Write ("Grammar.cs", source), .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        ProjectInput input = ProjectInput.Read (response);
        StringWriter messages = new StringWriter { NewLine = "\n" };
        try
        {
            bool good = new GrammarBuilder (() => CookCCRunner.Find (jar, Environment.GetEnvironmentVariable),
                Path.Combine (temp.Path, "out"), input.Code).Build (input, messages);
            return (good ? "" : "failed: ") + messages;
        }
        catch (ToolException ex)
        {
            return ex.Id;
        }
    }

    private static string[] Files (TempDirectory temp, string folder = "out")
    {
        string path = Path.Combine (temp.Path, folder);
        return Directory.GetFiles (path, "*", SearchOption.AllDirectories)
            .Select (f => Path.GetRelativePath (path, f).Replace ('\\', '/')).Order (StringComparer.Ordinal).ToArray ();
    }

    private static string[] Expected (params string[] names)
    {
        return names.SelectMany (n => new[] { $"{n}.cookcc.cs", $"{n}/grammar.tools", $"{n}/grammar.xcc", $"{n}/grammar.xtx" })
            .Append ("cookcc.files").Order (StringComparer.Ordinal).ToArray ();
    }

    /// <summary>A jar that is no program shows whether Java was started.</summary>
    [Fact]
    public void JavaRunsOnlyForANewGrammarOrJar ()
    {
        using TempDirectory temp = new TempDirectory ();
        string jar = Path.Combine (temp.Path, "cookcc.jar");
        File.Copy (TestEnvironment.Jar, jar);
        DateTime time = File.GetLastWriteTimeUtc (jar);
        Assert.Equal ("", Run (temp, A, jar));
        // the same size and time, but broken
        File.WriteAllBytes (jar, new byte[new FileInfo (jar).Length]);
        File.SetLastWriteTimeUtc (jar, time);

        Assert.Equal ("", Run (temp, A.Replace ("{ }", "{ int x = 1; }") + " class Other { }", jar));
        Assert.Equal (Expected ("A"), Files (temp));
        Assert.Equal (ToolException.CookCCFailed, Run (temp, A.Replace ("a|.", "b|."), jar));
        Assert.Equal (ToolException.CookCCFailed, Run (temp, A, jar));

        File.Copy (TestEnvironment.Jar, jar, true);
        File.SetLastWriteTimeUtc (jar, time);
        Assert.Equal ("", Run (temp, A, jar));
        File.SetLastWriteTimeUtc (jar, time.AddSeconds (1));
        File.WriteAllBytes (jar, [1]);
        Assert.Equal (ToolException.CookCCFailed, Run (temp, A, jar));
    }

    /// <summary>Warnings are shown as long as the grammar has them, although CookCC does not run again.</summary>
    [Fact]
    public void WarningsStay ()
    {
        using TempDirectory temp = new TempDirectory ();
        string source = A.Replace ("a|.|\\n", "a");

        string first = Run (temp, source, TestEnvironment.Jar);

        Assert.Contains ("warning COOKCC101", first);
        Assert.Equal (first, Run (temp, source, TestEnvironment.Jar));
    }

    [Fact]
    public void DamagedTablesAreMadeAgain ()
    {
        using TempDirectory temp = new TempDirectory ();
        Run (temp, A, TestEnvironment.Jar);
        string tables = Path.Combine (temp.Path, "out", "A", "grammar.xtx");
        string good = File.ReadAllText (tables);
        File.WriteAllText (tables, "<xtx");

        Assert.Equal ("", Run (temp, A, TestEnvironment.Jar));
        Assert.Equal (good, File.ReadAllText (tables));
    }

    [Fact]
    public void FilesOfAGrammarThatIsGone ()
    {
        using TempDirectory temp = new TempDirectory ();
        Assert.Equal ("", Run (temp, A + B, TestEnvironment.Jar));
        Assert.Equal (Expected ("A", "B"), Files (temp));
        string own = temp.Write ("out/B/mine.txt", "");

        Assert.Equal ("", Run (temp, A, TestEnvironment.Jar));
        Assert.Equal (Expected ("A").Append ("B/mine.txt").Order (StringComparer.Ordinal), Files (temp));
        File.Delete (own);

        // a new name
        Assert.Equal ("", Run (temp, B.Replace ("class B", "class C"), TestEnvironment.Jar));
        Assert.Equal (Expected ("C"), Files (temp));

        // a class without patterns, and then no grammar at all, need no jar
        Assert.Equal ("", Run (temp, "[CookCC.CookCCOption] partial class C { }"));
        Assert.Equal (["cookcc.files"], Files (temp));
        Assert.Equal ("", Run (temp, "class C { }"));
        Assert.Equal (ToolException.NoJar, Run (temp, A, Path.Combine (temp.Path, "none.jar")));
    }

    /// <summary>The code of the old grammar would be wrong, and that of a good one stays.</summary>
    [Theory]
    [InlineData ("a|.", "a(|.")]
    [InlineData ("partial class A", "class A")]
    [InlineData ("void L ()", "void L (int x)")]
    public void FailedRunLeavesNoCode (string old, string wrong)
    {
        using TempDirectory temp = new TempDirectory ();
        Run (temp, A + B, TestEnvironment.Jar);

        Assert.StartsWith ("failed: ", Run (temp, A.Replace (old, wrong) + B, TestEnvironment.Jar));

        string[] code = Files (temp).Where (f => f.EndsWith (".cs")).ToArray ();
        // of a class that is not partial nothing is known; it is not deleted, and the compiler has an error for it
        Assert.Equal (wrong == "class A" ? ["A.cookcc.cs", "B.cookcc.cs"] : ["B.cookcc.cs"], code);
        Assert.StartsWith ("failed: ", Run (temp, A.Replace (old, wrong) + B, TestEnvironment.Jar));
        Assert.Equal ("", Run (temp, A, TestEnvironment.Jar));
        Assert.Equal (Expected ("A"), Files (temp));
    }

    /// <summary>A folder of the user, where the code can be under version control and other files can be.</summary>
    [Fact]
    public void FolderForTheCode ()
    {
        using TempDirectory temp = new TempDirectory ();
        string line = "code=" + Path.Combine (temp.Path, "src");
        temp.Write ("src/Other.cookcc.cs", "// of another project");
        Assert.Equal ("", Run (temp, A + B, TestEnvironment.Jar, line));
        Assert.Equal (["A.cookcc.cs", "B.cookcc.cs", "Other.cookcc.cs"], Files (temp, "src"));
        Assert.DoesNotContain (Files (temp), f => f.EndsWith (".cs"));

        Assert.StartsWith ("failed: ", Run (temp, A.Replace ("a|.", "a(|."), TestEnvironment.Jar, line));
        Assert.Equal (["A.cookcc.cs", "B.cookcc.cs", "Other.cookcc.cs"], Files (temp, "src"));

        Assert.Equal ("", Run (temp, A, TestEnvironment.Jar, line));
        Assert.Equal (["A.cookcc.cs", "Other.cookcc.cs"], Files (temp, "src"));
        // back to the usual folder
        Assert.Equal ("", Run (temp, A, TestEnvironment.Jar));
        Assert.Equal (["Other.cookcc.cs"], Files (temp, "src"));
        Assert.Equal (Expected ("A"), Files (temp));
    }

    [Theory]
    [InlineData ("// Mine\r\n/* and\r\nmore */", "// Mine\n/* and\nmore */\n// <auto-generated/>\n")]
    [InlineData ("", "// <auto-generated/>\n")]
    public void Header (string header, string start)
    {
        using TempDirectory temp = new TempDirectory ();
        string line = "header=" + temp.Write ("Header.txt", header);

        Assert.Equal ("", Run (temp, "// Not this\n" + A, TestEnvironment.Jar, line));

        string code = File.ReadAllText (Path.Combine (temp.Path, "out", "A.cookcc.cs"));
        Assert.StartsWith (start, code);
        GeneratorRun run = new GeneratorRun (("Grammar.cs", "// Not this\n" + A), ("A.cookcc.cs", code));
        Assert.Contains ("COOKCC080", Assert.Single (run.Messages));
        run.SetHeader (header);
        run.AssertNoProblems ();
        Assert.StartsWith (start, run.Files.Values.Single ());
    }

    [Theory]
    [InlineData ("class X { }")]
    [InlineData ("// a\nCopyright")]
    [InlineData ("/* open")]
    [InlineData ("// a\n#nullable disable\n")]
    [InlineData ("// a\n#if X\n#endif")]
    public void WrongHeader (string header)
    {
        using TempDirectory temp = new TempDirectory ();

        Assert.Equal (ToolException.BadInput, Run (temp, A, TestEnvironment.Jar, "header=" + temp.Write ("Header.txt", header)));
        Assert.Equal (ToolException.BadInput, Run (temp, A, TestEnvironment.Jar, "header=" + Path.Combine (temp.Path, "none.txt")));
    }

    /// <summary>The source generator compares the grammar with the one that the code was made from.</summary>
    [Fact]
    public void CodeThatIsOutOfDate ()
    {
        using TempDirectory temp = new TempDirectory ();
        string source = A.Replace ("partial", "\n partial");
        Run (temp, source, TestEnvironment.Jar);
        string code = File.ReadAllText (Path.Combine (temp.Path, "out", "A.cookcc.cs"));
        GeneratorRun run = new GeneratorRun (("Grammar.cs", source), ("A.cookcc.cs", code));
        run.AssertNoProblems ();

        run.Edit ("Grammar.cs", "\r\n" + source.Replace ("{ }", "{ int x = 1; _ = x; }"));
        run.AssertNoProblems ();
        run.Edit ("Grammar.cs", source.Replace ("a|.", "b|."));
        Assert.StartsWith ("Grammar.cs(2,16): warning COOKCC080: The generated parser or lexer of 'A' is not from this grammar.", Assert.Single (run.Messages));
        Assert.Empty (run.Problems);
        // only the error of a grammar that is wrong
        run.Edit ("Grammar.cs", source.Replace ("a|.", "").Replace ("\"|\\n", "\""));
        Assert.Contains ("error COOKCC", Assert.Single (run.Messages));
        run.Edit ("Grammar.cs", source);
        run.AssertNoProblems ();
    }
}
