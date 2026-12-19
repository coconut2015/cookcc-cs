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
using System.Text.RegularExpressions;

namespace CookCC.Tests.Unit;

/// <summary>
/// The code for the grammars in Grammars/Code, without the numbers in the tables. It shows what a change in a template does. Run the tests with COOKCC_UPDATE to write the expected files again, and then read their changes.
/// </summary>
public partial class GeneratedCodeTest : GrammarBuilderTest
{
    private static readonly string _folder = Path.Combine (TestEnvironment.Grammars, "Code");

    public static TheoryData<string> Grammars => new TheoryData<string> (
        Directory.GetFiles (_folder, "*.cs.txt").Select (f => Path.GetFileName (f)[..^".cs.txt".Length]));

    [Theory]
    [MemberData (nameof (Grammars))]
    public void CodeIsAsExpected (string name)
    {
        using TempDirectory temp = new TempDirectory ();
        string expectedFile = Path.Combine (_folder, name + ".code.txt");

        (_, string[] messages) = Build (temp, File.ReadAllText (Path.Combine (_folder, name + ".cs.txt")));
        string path = Path.Combine (temp.Path, "out.cookcc.cs");
        Assert.True (File.Exists (path), string.Join ("\n", messages));
        string code = File.ReadAllText (path);
        string actual = Hash ().Replace (TableRows ().Replace (code, "$1...\n"), "$1...");

        if (Environment.GetEnvironmentVariable ("COOKCC_UPDATE") != null)
        {
            File.WriteAllText (expectedFile, actual);
        }
        Assert.Equal (File.ReadAllText (expectedFile).ReplaceLineEndings ("\n"), actual);
    }

    [GeneratedRegex (@"^( *)-?[0-9][-0-9,]*,\n(?: *-?[0-9][-0-9,]*,\n)*", RegexOptions.Multiline)]
    private static partial Regex TableRows ();

    [GeneratedRegex ("(const string [A-Za-z]+ = \")[^\"]*")]
    private static partial Regex Hash ();
}
