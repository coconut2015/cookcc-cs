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

/// <summary>CookCC's own lexer tests, whose output is that of the Java lexer; Lexers/README.md says where they are from.</summary>
public abstract class PortedLexerTest (string table)
{
    // These print or drop what is in the buffer, so a buffer of another size gives something else.
    private static readonly string[] _ownBuffer = ["api/api", "longmatch/longmatch", "position/reset"];

    public static TheoryData<string> Names => new TheoryData<string> (
        Directory.GetFiles (TestEnvironment.Lexers, "*.cs.txt", SearchOption.AllDirectories)
            .Select (f => Path.GetRelativePath (TestEnvironment.Lexers, f).Replace ('\\', '/').Replace (".cs.txt", ""))
            .Order (StringComparer.Ordinal));

    [Theory]
    [MemberData (nameof (Names))]
    public void PrintsWhatJavaPrints (string name)
    {
        string path = Path.Combine (TestEnvironment.Lexers, name);
        string source = File.ReadAllText (path + ".cs.txt");
        string options = source.Contains ("[CookCCOption]") ? "[CookCCOption]" : "[CookCCOption (";
        source = source.Replace (options, $"[CookCCOption (LexerTable = \"{table}\"" + (options.EndsWith (']') ? ")]" : ", "));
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
        foreach (int size in _ownBuffer.Contains (name) ? [] : new[] { 1, 2, 3, 7 })
        {
            Assert.Equal (expected, lexer.Run (new StringReader (text), size));
            Assert.Equal (expected, lexer.Run (new GeneratedLexer.SlowReader (text), size));
        }
    }
}

// The formats are in classes of their own, since those run at the same time.
public class PortedCompressedLexerTest () : PortedLexerTest ("compressed");

public class PortedEcsLexerTest () : PortedLexerTest ("ecs");
