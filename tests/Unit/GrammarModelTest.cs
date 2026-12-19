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
using System.Reflection;
using CookCC.Generator;
using CookCC.Tool;

namespace CookCC.Tests.Unit;

/// <summary>
/// The model of whole grammars, read by the generator with Roslyn 4.8 and by the built tool with that of the SDK. Set
/// COOKCC_UPDATE to write the expected files again, and then read their changes.
/// </summary>
public class GrammarModelTest
{
    public static TheoryData<string> Grammars => new TheoryData<string> (
        Directory.GetFiles (TestEnvironment.Grammars, "*.cs.txt").Select (f => Path.GetFileName (f)[..^".cs.txt".Length]));

    [Theory]
    [MemberData (nameof (Grammars))]
    public void GeneratorAndToolReadTheSame (string name)
    {
        string source = File.ReadAllText (Path.Combine (TestEnvironment.Grammars, name + ".cs.txt")).ReplaceLineEndings ("\n");
        string expectedFile = Path.Combine (TestEnvironment.Grammars, name + ".model.txt");
        using TempDirectory temp = new TempDirectory ();
        string file = temp.Write (name + ".cs", source);

        GeneratorRun run = new GeneratorRun ((file, source));
        StringWriter generator = new StringWriter { NewLine = "\n" };
        foreach ((object value, _) in run.Step (GrammarGenerator.ReadStep))
        {
            ModelDump.Write ("grammar", value, generator);
        }
        (int exitCode, string tool, string error) = TestEnvironment.RunTool ("--dump-model", temp.Write ("cookcc.rsp",
            string.Join ("\n", ["roslyn=" + TestEnvironment.RoslynDirectory, "nullable=enable", "source=" + file,
                .. TestEnvironment.RuntimeAssemblies.Select (r => "ref=" + r)])));

        Assert.Equal ("", error);
        Assert.Equal (0, exitCode);
        run.AssertNoProblems ();
        string model = generator.ToString ().Replace (file, name + ".cs");
        tool = tool.ReplaceLineEndings ("\n").Replace (file, name + ".cs");
        tool = string.Join ("\n", tool[tool.IndexOf ("grammar ", StringComparison.Ordinal)..].Split ('\n')
            .Select (l => l.StartsWith ("grammar ", StringComparison.Ordinal) ? "grammar:" : l));
        Assert.Equal (model, tool);
        if (Environment.GetEnvironmentVariable ("COOKCC_UPDATE") != null)
        {
            File.WriteAllText (expectedFile, model);
        }
        Assert.Equal (File.ReadAllText (expectedFile).ReplaceLineEndings ("\n"), model);
    }

    /// <summary>
    /// What the generator keeps between two runs must not hold the compilation of the first, which symbols, syntax and
    /// Location objects do.
    /// </summary>
    [Fact]
    public void ModelHasOnlyPlainValues ()
    {
        HashSet<Type> seen = [];
        Check (typeof (GrammarGenerator).Assembly.GetType ("CookCC.Grammar.GrammarResult")!);

        Assert.Contains (seen, t => t.Name == "RuleModel");
        Assert.Contains (seen, t => t.Name == "SourceRange");

        void Check (Type type)
        {
            if (!seen.Add (type) || type.IsEnum || type.IsPrimitive || type == typeof (string)
                || type.FullName is "Microsoft.CodeAnalysis.Text.TextSpan" or "Microsoft.CodeAnalysis.Text.LinePositionSpan")
            {
                return;
            }
            Assert.Equal ("CookCC.Grammar", type.Namespace);
            foreach (FieldInfo field in type.GetFields (BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                Check (field.FieldType.IsArray ? field.FieldType.GetElementType ()! : field.FieldType);
            }
        }
    }
}
