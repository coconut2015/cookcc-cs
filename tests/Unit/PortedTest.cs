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
using System.Text;

namespace CookCC.Tests.Unit;

/// <summary>
/// CookCC's own tests, whose output is that of the Java code; Lexers/README.md and Parsers/README.md say where they are
/// from. Each is run with both table formats. They are in several classes, since those run at the same time.
/// </summary>
public abstract class PortedTest
{
    private const int Parts = 4;

    // These print or drop what is in the buffer, so a buffer of another size gives something else.
    private static readonly string[] _ownBuffer = ["api/api", "longmatch/longmatch", "position/reset"];

    /// <summary>Gets the names of some of the tests, with a table format.</summary>
    /// <param name="parser">whether they are parsers.</param>
    /// <param name="part">which part of them.</param>
    /// <returns>the arguments.</returns>
    public static TheoryData<string, string> Names (bool parser, int part)
    {
        string folder = parser ? TestEnvironment.Parsers : TestEnvironment.Lexers;
        IEnumerable<(string, string)> tests = Directory.GetFiles (folder, "*.cs.txt", SearchOption.AllDirectories)
            .Select (f => Path.GetRelativePath (folder, f).Replace ('\\', '/').Replace (".cs.txt", ""))
            .Order (StringComparer.Ordinal).SelectMany (n => new[] { (n, "compressed"), (n, "ecs") });
        TheoryData<string, string> names = [];
        foreach ((string name, string table) in tests.Where ((_, i) => i % Parts == part))
        {
            names.Add (name, table);
        }
        return names;
    }

    private protected static void Run (bool parser, string name, string table)
    {
        string path = Path.Combine (parser ? TestEnvironment.Parsers : TestEnvironment.Lexers, name);
        string source = File.ReadAllText (path + ".cs.txt");
        string options = source.Contains ("[CookCCOption]") ? "[CookCCOption]" : "[CookCCOption (";
        source = source.Replace (options, $"[CookCCOption (LexerTable = \"{table}\", ParserTable = \"{table}\""
            + (options.EndsWith (']') ? ")]" : ", "));
        string folder = Path.GetDirectoryName (path)!;
        string input = File.Exists (path + ".input") ? path + ".input" : Path.Combine (folder, "test.input");
        // bytes of other lexers, one character each
        Encoding encoding = name.StartsWith ("escape/") ? Encoding.Latin1 : Encoding.UTF8;
        string text = File.ReadAllText (input, encoding);
        string expected = File.ReadAllText (path + ".output", encoding);

        GeneratedLexer lexer = new GeneratedLexer (source);
        lexer.Set ("Folder", folder);

        Assert.Equal (expected, lexer.Run (new StringReader (text)));
        Assert.Equal (expected, lexer.Run (new StreamReader (input, encoding)));
        foreach (int size in !parser && _ownBuffer.Contains (name) ? [] : new[] { 1, 2, 3, 7 })
        {
            Assert.Equal (expected, lexer.Run (new StringReader (text), size));
            Assert.Equal (expected, lexer.Run (new GeneratedLexer.SlowReader (text), size));
        }
    }
}

public class PortedLexer0Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), false, 0)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (false, name, table);
}

public class PortedLexer1Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), false, 1)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (false, name, table);
}

public class PortedLexer2Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), false, 2)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (false, name, table);
}

public class PortedLexer3Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), false, 3)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (false, name, table);
}

public class PortedParser0Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), true, 0)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (true, name, table);
}

public class PortedParser1Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), true, 1)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (true, name, table);
}

public class PortedParser2Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), true, 2)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (true, name, table);
}

public class PortedParser3Test : PortedTest
{
    [Theory]
    [MemberData (nameof (Names), true, 3)]
    public void PrintsWhatJavaPrints (string name, string table) => Run (true, name, table);
}
