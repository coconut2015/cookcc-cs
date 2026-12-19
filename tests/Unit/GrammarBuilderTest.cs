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
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tests.Unit;

/// <summary>
/// Grammars through the real CookCC. In a source here, <c>«</c> and <c>»</c> are around the place that a message has to
/// mark. The tests are in several classes, since those run at the same time.
/// </summary>
public abstract class GrammarBuilderTest
{
    private static CookCCRunner Runner => CookCCRunner.Find (TestEnvironment.Jar, Environment.GetEnvironmentVariable);

    private protected static (XtxFile? Tables, string[] Messages) Build (TempDirectory temp, string text)
    {
        string source = temp.Write ("Grammar.cs", "using CookCC;\n" + text);
        string response = temp.Write ("cookcc.rsp", string.Join ("\n",
            ["langversion=preview", "source=" + source, .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)]));
        CSharpCompilation compilation = GrammarReader.Compile (ProjectInput.Read (response));
        XtxFile? tables = new GrammarBuilder (() => Runner, temp.Path).Build (compilation,
            ClassReader.Read (GrammarReader.FindGrammars (compilation).Single (), default), "out", out IReadOnlyList<ToolMessage> messages);
        return (tables, messages.Select (m => m.ToString ().Replace (source, "Grammar.cs")).ToArray ());
    }

    private protected static XtxFile Tables (string text)
    {
        using TempDirectory temp = new TempDirectory ();
        (XtxFile? tables, string[] messages) = Build (temp, text);
        Assert.True (tables != null, string.Join ("\n", messages));
        return tables;
    }

    private protected static string Lexer (params string[] patterns)
    {
        return "[CookCCOption (Position = true)] partial class G { " + string.Concat (patterns.Select ((p, i) => $"[Lex ({p})] void L{i} () {{ }} ")) + "}";
    }

    // Takes the marks out of a source, and gives the place that they mark as a message has it.
    private protected static (string Source, string Place) Unmark (string source)
    {
        int start = source.IndexOf ('«');
        int end = source.IndexOf ('»') - 1;
        source = source.Replace ("«", "").Replace ("»", "");
        return (source, $"Grammar.cs({Position (start)},{Position (end)})");

        string Position (int index)
        {
            string before = source[..index];
            // the line with "using" comes before
            return $"{before.Count (c => c == '\n') + 2},{index - before.LastIndexOf ('\n')}";
        }
    }
}
