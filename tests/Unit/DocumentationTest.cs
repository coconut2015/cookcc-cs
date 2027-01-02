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
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CookCC.Grammar;
using CookCC.Tool;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CookCC.Tests.Unit;

/// <summary>
/// The documentation in docs_src. Its tables of attributes, methods and messages are made from the source: run these tests
/// with COOKCC_UPDATE_DOCS=1 to write them again.
/// </summary>
public partial class DocumentationTest
{
    private static readonly string _repository = Path.GetFullPath (Path.Combine (TestEnvironment.Parsers, "../../.."));
    private static readonly string _docs = Path.Combine (_repository, "docs_src");

    private static string Pages => string.Join ("\n", Directory.GetFiles (_docs, "*.rst", SearchOption.AllDirectories)
        .Where (f => !f.Contains ("_build")).Order (StringComparer.Ordinal).Select (Read));

    private static string Read (string path) => File.ReadAllText (path).ReplaceLineEndings ("\n");

    // ---- the examples ----

    public static TheoryData<string> Examples =>
        new TheoryData<string> (Directory.GetFiles (Path.Combine (_docs, "examples"), "*.cs").Select (f => Path.GetFileNameWithoutExtension (f)!));

    [Theory]
    [MemberData (nameof (Examples))]
    public void Example (string name)
    {
        string path = Path.Combine (_docs, "examples", name);
        GeneratedLexer example = new GeneratedLexer (Regex.Replace (Read (path + ".cs"), $@"\b{name}\b", "Lexer"));

        Assert.Empty (example.Messages);
        Assert.Equal (Read (path + ".out.txt"), example.Run (new StringReader (Read (path + ".in.txt"))));
        Assert.Contains ($"/examples/{name}.cs", Pages);
    }

    /// <summary>C# code that is not in a file of its own would not be tested.</summary>
    [Fact]
    public void NoCodeOutsideOfTheExamples ()
    {
        Assert.DoesNotMatch (@"(code-block|highlight|code|sourcecode)::\s*(csharp|c#)", Pages);
    }

    // ---- the tables ----

    [Fact]
    public void AttributeTables ()
    {
        StringBuilder output = new StringBuilder ();
        BaseTypeDeclarationSyntax[] types = [.. SharedTypes ().Where (t => t.Identifier.Text is not ("EmbeddedAttribute" or "ASTNode" or "ASTListNode"))];
        foreach (BaseTypeDeclarationSyntax type in types)
        {
            string name = Regex.Replace (type.Identifier.Text, "Attribute$", "");
            output.Append ($".. _attribute-{name.ToLowerInvariant ()}:\n\n{name}\n{new string ('-', name.Length)}\n\n");
            output.Append (Summary (type)).Append ("\n\n");
            if (type is EnumDeclarationSyntax values)
            {
                Table (output, ["Value", "Meaning"], [20, 80], values.Members.Select (m => new[] { Code (m.Identifier.Text), Summary (m) }));
                continue;
            }
            ClassDeclarationSyntax attribute = (ClassDeclarationSyntax)type;
            string usage = attribute.AttributeLists.Select (l => l.ToString ()).Single (l => l.Contains ("AttributeUsage"));
            string[] targets = Regex.Matches (usage, @"AttributeTargets\.(\w+)").Select (m => _targets[m.Groups[1].Value]).ToArray ();
            string several = usage.Contains ("AllowMultiple = true") ? ", more than once if needed" : "";
            output.Append ($"Goes on {string.Join (" or ", targets)}{several}.\n\n");

            ConstructorDeclarationSyntax? constructor = attribute.Members.OfType<ConstructorDeclarationSyntax> ().SingleOrDefault ();
            if (constructor != null)
            {
                string parameters = Type (constructor.ParameterList.ToString ())[1..^1];
                output.Append ($"Written as {Code ($"[{name} ({parameters})]")}.\n\n");
            }
            PropertyDeclarationSyntax[] properties = attribute.Members.OfType<PropertyDeclarationSyntax> ().ToArray ();
            if (properties.Length > 0)
            {
                Table (output, ["Property", "Type", "Default", "Meaning"], [18, 14, 18, 50], properties.Select (p => new[]
                {
                    Code (p.Identifier.Text), Code (Type (p.Type.ToString ())),
                    Code (p.Initializer?.Value.ToString () ?? (p.Type.ToString () == "bool" ? "false" : "null")), Summary (p),
                }));
            }
        }
        Check ("attributes.inc", output);

        // the short tables of the README
        string readme = Read (Path.Combine (_repository, "README.md"));
        Assert.All (types.OfType<ClassDeclarationSyntax> (), t => Assert.Contains ("`" + Regex.Replace (t.Identifier.Text, "Attribute$", ""), readme));
        Assert.All (types.SelectMany (t => t.DescendantNodes ()).OfType<PropertyDeclarationSyntax> (),
            p => Assert.Contains ($"`{p.Identifier.Text}`", readme));
    }

    private static readonly Dictionary<string, string> _targets = new Dictionary<string, string>
    {
        ["Class"] = "a class",
        ["Method"] = "a method",
        ["Enum"] = "an enum",
        ["Field"] = "a constant of the token enum",
    };

    [Fact]
    public void ApiTables ()
    {
        const string Lex = "[Lex (\"a\")] void L () { } ";
        const string Rule = "[Rule (\"a\", \"\")] void R () { } ";
        StringBuilder output = new StringBuilder ();
        Dictionary<string, MemberDeclarationSyntax> lexer = Api ("", Lex);
        Dictionary<string, MemberDeclarationSyntax> both = Api ("", Lex + Rule);

        Section ("The lexer", "Every class with a pattern has these members.", lexer.Where (m => both.ContainsKey (m.Key)));
        Section ("A lexer without a parser", "Only a class without rules has this one.", lexer.Where (m => !both.ContainsKey (m.Key)));
        Section ("The parser", "Every class with a rule has these members.", both.Where (m => !lexer.ContainsKey (m.Key)));
        Section ("Option Position", "``[CookCCOption (Position = true)]`` adds these, and the names of inputs to ``YYSetInput`` and ``YYPushInput``. "
            + "Those with ``YYGet`` need a parser too.", Api ("Position = true", Lex + Rule).Where (m => !both.ContainsKey (m.Key)));
        Section ("Option LineMode", "``[CookCCOption (LineMode = true)]`` adds this.", Api ("LineMode = true", Lex).Where (m => !lexer.ContainsKey (m.Key)));
        Section ("Option Bol", "``[CookCCOption (Bol = true)]`` adds these.", Api ("Bol = true", Lex).Where (m => !lexer.ContainsKey (m.Key)));
        Section ("A parser without a lexer", "A class with rules and no patterns has these, and has to replace the first one.",
            Api ("", Rule).Where (m => !both.ContainsKey (m.Key) || Summary (m.Value) != Summary (both[m.Key])));
        Dictionary<string, BaseTypeDeclarationSyntax> shared = SharedTypes ().ToDictionary (t => t.Identifier.Text);
        Section ("ASTNode and ASTListNode", $"``ASTNode``: {Summary (shared["ASTNode"])}\n\n``ASTListNode``, its subclass: {Summary (shared["ASTListNode"])}\n\n"
            + "Both are an ``IReadOnlyList<object?>`` in the namespace ``CookCC``, and ``internal`` as the attributes are. "
            + "All grammars of a project share them.",
            ((ClassDeclarationSyntax)shared["ASTNode"]).Members.Where (m => m.Modifiers.Any (SyntaxKind.PublicKeyword))
                .Where (m => m.GetLeadingTrivia ().ToFullString ().Contains ("<summary>")).ToDictionary (Declaration));
        Check ("api.inc", output);

        void Section (string title, string text, IEnumerable<KeyValuePair<string, MemberDeclarationSyntax>> members)
        {
            output.Append ($"{title}\n{new string ('-', title.Length)}\n\n{text}\n\n");
            Table (output, ["Member", "Meaning"], [40, 60], members
                .Select (m => new[] { Code (m.Key), Summary (m.Value) }));
        }
    }

    // The attributes, and what else the grammars of a project share.
    private static IEnumerable<BaseTypeDeclarationSyntax> SharedTypes ()
    {
        return CSharpSyntaxTree.ParseText (AttributeSource.Text).GetRoot ().DescendantNodes ().OfType<BaseTypeDeclarationSyntax> ();
    }

    // The members of a generated API that a user can call, by declaration.
    private static Dictionary<string, MemberDeclarationSyntax> Api (string options, string members)
    {
        string code = new GeneratorRun (("G.cs", $"using CookCC; [CookCCOption ({options})] partial class G {{ {members} }}")).Files.Values.Single ();
        ClassDeclarationSyntax type = CSharpSyntaxTree.ParseText (code).GetRoot ().DescendantNodes ()
            .OfType<ClassDeclarationSyntax> ().Single (t => t.Identifier.Text == "G");
        return type.Members.Where (m => m.Modifiers.Any (SyntaxKind.PublicKeyword) || m.Modifiers.Any (SyntaxKind.ProtectedKeyword))
            // the constants of the lexer states
            .Where (m => m is not FieldDeclarationSyntax)
            // a method of the build step is declared, and has a body until the first build
            .GroupBy (Declaration).ToDictionary (g => g.Key, g => g.First (m => m.GetLeadingTrivia ().ToFullString ().Contains ("///")));
    }

    private static string Declaration (MemberDeclarationSyntax member) => member switch
    {
        MethodDeclarationSyntax m => Type ($"{m.ReturnType} {m.Identifier}{m.TypeParameterList} {m.ParameterList}"),
        PropertyDeclarationSyntax p => Type ($"{p.Type} {p.Identifier}"),
        IndexerDeclarationSyntax i => Type ($"{i.Type} this{i.ParameterList}"),
        ClassDeclarationSyntax c => $"class {c.Identifier}",
        _ => throw new InvalidOperationException (member.ToString ()),
    };

    [Fact]
    public void MessageTables ()
    {
        StringBuilder output = new StringBuilder ();
        Table (output, ["Id", "Kind", "Text"], [16, 12, 72], Messages.All.Select (m => new[]
        {
            m.Id, m.DefaultSeverity.ToString (), Escape (Placeholder ().Replace (m.MessageFormat.ToString (), "...")),
        }));
        Check ("messages.inc", output);

        // those of the tool and CookCC have no text of their own in the source, so the page describes them
        string source = Read (Path.Combine (_repository, "src/CookCC.Tool/MessageMapper.cs"));
        string[] ids = Regex.Matches (source, "\"(COOKCC[0-9]+)\"").Select (m => m.Groups[1].Value)
            .Concat (typeof (ToolException).GetFields ().Select (f => (string)f.GetValue (null)!)).Order (StringComparer.Ordinal).ToArray ();
        string page = Read (Path.Combine (_docs, "reference/messages.rst"));
        Assert.Equal (ids, Regex.Matches (page, @"^   \* - (COOKCC[0-9]+)$", RegexOptions.Multiline).Select (m => m.Groups[1].Value));

        // and every message that a page names exists
        Assert.Empty (Regex.Matches (Pages, "COOKCC[0-9]+").Select (m => m.Value).Except (ids).Except (Messages.All.Select (m => m.Id)));
    }

    [Fact]
    public void Properties ()
    {
        string targets = Read (Path.Combine (_repository, "src/CookCC.Package/build/CookCC.targets"));
        IEnumerable<string> properties = Regex.Matches (targets, @"\$\((CookCC\w+)\)").Select (m => m.Groups[1].Value).Distinct ().Order (StringComparer.Ordinal);
        string page = Read (Path.Combine (_docs, "reference/build.rst"));

        Assert.Equal (properties, Regex.Matches (page, @"^   \* - ``(CookCC\w+)``$", RegexOptions.Multiline).Select (m => m.Groups[1].Value));
    }

    private static void Check (string name, StringBuilder text)
    {
        string path = Path.Combine (_docs, "generated", name);
        string expected = ".. Made from the source by DocumentationTest. Do not edit.\n\n" + text.ToString ().TrimEnd () + "\n";
        if (Environment.GetEnvironmentVariable ("COOKCC_UPDATE_DOCS") == "1")
        {
            File.WriteAllText (path, expected);
        }
        Assert.True (File.Exists (path) && Read (path) == expected,
            $"docs_src/generated/{name} is out of date. Run the tests with COOKCC_UPDATE_DOCS=1 to write it again.");
    }

    private static void Table (StringBuilder output, string[] header, int[] widths, IEnumerable<string[]> rows)
    {
        output.Append ($".. list-table::\n   :header-rows: 1\n   :widths: {string.Join (" ", widths)}\n\n");
        foreach (string[] row in rows.Prepend (header))
        {
            output.Append ("   * - ").Append (string.Join ("\n     - ", row)).Append ('\n');
        }
        output.Append ('\n');
    }

    // The documentation comment as text: the summary, then what the parameters, the result and the exceptions are.
    private static string Summary (MemberDeclarationSyntax member)
    {
        string comment = string.Join ("\n", member.GetLeadingTrivia ().ToFullString ().Split ('\n')
            .Select (l => l.Trim ()).Where (l => l.StartsWith ("///")).Select (l => l[3..]));
        XElement root = XElement.Parse ($"<doc>{comment}</doc>");
        string text = Text (root.Element ("summary") ?? throw new InvalidOperationException ("no summary: " + member));
        string[] parts =
        [
            .. root.Elements ("typeparam").Concat (root.Elements ("param")).Select (p => $"{Code ((string)p.Attribute ("name")!)}: {Text (p)}"),
            .. root.Elements ("returns").Select (r => "Returns " + Text (r)),
            .. root.Elements ("exception").Select (e => $"Throws {Code (((string)e.Attribute ("cref")!).Split ('.', ':')[^1])} {Text (e)}"),
        ];
        return string.Join (" ", [text, .. parts.Select (p => p.TrimEnd ('.') + ".")]);
    }

    private static string Text (XElement element)
    {
        string text = string.Concat (element.Nodes ().Select (n => n switch
        {
            XText t => Escape (t.Value),
            XElement { Name.LocalName: "see" } see => Code (((string)see.Attribute ("cref")!).Split ('.')[^1]),
            XElement { Name.LocalName: "c" } c => Code (c.Value),
            _ => throw new InvalidOperationException (n.ToString ()),
        }));
        return Regex.Replace (text, @"\s+", " ").Trim ();
    }

    private static string Type (string type) => Regex.Replace (type, @"global::(\w+\.)*", "");

    private static string Code (string text) => $"``{text}``";

    private static string Escape (string text) => Regex.Replace (text, @"[\\*`|_]", @"\$0");

    [GeneratedRegex (@"\{[0-9]\}")]
    private static partial Regex Placeholder ();
}
