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
using System.Globalization;
using System.Text;
using CookCC.Grammar;
using Microsoft.CodeAnalysis.CSharp;

namespace CookCC.Tool;

/// <summary>Runs CookCC for the grammar classes of a project.</summary>
/// <param name="runner">starts CookCC.</param>
/// <param name="output">the folder for the files: for each grammar class, its C# code and a folder of its own with the
/// files for and from CookCC.</param>
internal sealed class GrammarBuilder (CookCCRunner runner, string output)
{
    // Java 8 on Windows loses letters of an argument that are not in the code page of the system, and a class can have
    // any letter in its name. So the name of the class is that of the folder.
    private const string XccName = "grammar.xcc";
    private const string XtxName = "grammar.xtx";

    // the tables until everything is checked, so that a grammar.xtx is always a good one
    private const string NewName = "grammar.xtx.tmp";

    /// <summary>Builds all grammar classes of a project, and prints the messages about them.</summary>
    /// <param name="input">the project.</param>
    /// <param name="messages">where the messages go.</param>
    /// <returns>whether there was no error.</returns>
    /// <exception cref="ToolException">if CookCC cannot be run or a file cannot be read or written.</exception>
    public bool Build (ProjectInput input, TextWriter messages)
    {
        CSharpCompilation compilation = GrammarReader.Compile (input);
        List<GrammarResult> grammars = GrammarReader.FindGrammars (compilation)
            .Select (g => ClassReader.Read (g, default)).ToList ();
        List<string> keys = grammars.Where (g => g.Model != null).Select (g => GrammarFiles.Key (g.Model!)).ToList ();
        bool good = true;
        foreach (GrammarResult grammar in grammars)
        {
            string name = grammar.Model == null ? "" : GrammarFiles.Name (GrammarFiles.Key (grammar.Model), keys);
            good &= Build (compilation, grammar, name, out IReadOnlyList<ToolMessage> found) != null;
            foreach (ToolMessage message in found)
            {
                messages.WriteLine (message);
            }
        }
        return good;
    }

    /// <summary>Builds one grammar class.</summary>
    /// <param name="compilation">the project.</param>
    /// <param name="grammar">the class.</param>
    /// <param name="name">the name of its folder.</param>
    /// <param name="messages">the errors and warnings.</param>
    /// <returns>the tables, or null if there is an error.</returns>
    /// <exception cref="ToolException">if CookCC cannot be run or a file cannot be read or written.</exception>
    public XtxFile? Build (
        CSharpCompilation compilation, GrammarResult grammar, string name, out IReadOnlyList<ToolMessage> messages)
    {
        List<GrammarMessage> wrong = [.. grammar.Messages];
        if (wrong.Count == 0 && ClassReader.CheckTokenValues (grammar.Model!, grammar.Positions, true) is GrammarMessage values)
        {
            wrong.Add (values);
        }
        if (wrong.Count > 0)
        {
            // the source generator reports most of these too, but the build stops before it gets to the compiler
            messages = wrong.Select (m => new ToolMessage (
                true, m.Id, m.Range, m.ToDiagnostic ().GetMessage (CultureInfo.InvariantCulture))).ToList ();
            return null;
        }
        GrammarModel model = grammar.Model!;
        if (model.Lexes.Count == 0 && model.Rules.Count == 0)
        {
            // a class that was just started; there is nothing to do for CookCC
            messages = [];
            return new XtxFile ([], new Dictionary<string, int> (), null, null);
        }

        string folder = Path.Combine (output, name);
        (string text, IReadOnlyDictionary<int, string> lines) = XccWriter.Write (model);
        XtxFile tables = Run (folder, text);
        MessageMapper mapper = new MessageMapper (compilation, grammar, lines);
        messages = tables.Messages.Select (mapper.Map).ToList ();
        if (tables.Messages.Any (m => m.IsError))
        {
            return null;
        }
        if (FindMismatch (model, tables) is string mismatch)
        {
            throw new ToolException (ToolException.CookCCFailed, $"the tables in {folder} do not fit the grammar: {mismatch}");
        }
        SymbolValues symbols = new SymbolValues (model, tables, new TypeConversions (compilation, model));
        IReadOnlyList<ToolMessage> found = symbols.Check (grammar.Positions);
        messages = [.. messages, .. found];
        if (found.Count > 0)
        {
            return null;
        }
        string code = CodeWriter.Write (model, tables, symbols);
        string file = folder + ".cookcc.cs";
        OnFiles (folder, () =>
        {
            File.Move (Path.Combine (folder, NewName), Path.Combine (folder, XtxName), true);
            // the same text keeps its time, so that nothing that depends on it is built again
            if (!File.Exists (file) || File.ReadAllText (file) != code)
            {
                File.WriteAllText (file, code, new UTF8Encoding (false));
            }
        });
        return tables;
    }

    private XtxFile Run (string folder, string text)
    {
        string result = Path.Combine (folder, NewName);
        OnFiles (folder, () =>
        {
            Directory.CreateDirectory (folder);
            File.Delete (result);
            File.Delete (Path.Combine (folder, XtxName));
            File.WriteAllText (Path.Combine (folder, XccName), text, new UTF8Encoding (false));
        });

        (int exitCode, string standard, string error) = runner.Run (folder, "-lang", "xtx", "-eob", "off", "-o", NewName, XccName);
        if (!File.Exists (result))
        {
            // a jar that is something else or too old has a better message
            runner.CheckVersion ();
            string said = string.Join (" ", (standard + " " + error).Split ((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            throw new ToolException (ToolException.CookCCFailed, $"CookCC wrote no tables (exit code {exitCode}): {said}");
        }
        XtxFile tables = XtxReader.Read (result);
        if (exitCode != 0 && !tables.Messages.Any (m => m.IsError))
        {
            throw new ToolException (ToolException.CookCCFailed, $"CookCC failed with exit code {exitCode} and no message");
        }
        return tables;
    }

    private static void OnFiles (string folder, Action action)
    {
        try
        {
            action ();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.CannotWrite, $"cannot write to {folder}: {ex.Message}");
        }
    }

    /// <summary>Finds a part of the grammar that the tables do not have, or the other way around.</summary>
    /// <param name="model">the grammar.</param>
    /// <param name="tables">the tables.</param>
    /// <returns>what is wrong, or null.</returns>
    internal static string? FindMismatch (GrammarModel model, XtxFile tables)
    {
        IEnumerable<string> tokens = model.Tokens?.Groups.SelectMany (g => g.Tokens).Select (t => t.Name) ?? [];
        if (tokens.FirstOrDefault (t => !tables.Tokens.ContainsKey (t)) is string token)
        {
            return $"no token {token}";
        }
        if ((tables.Lexer != null) != (model.Lexes.Count > 0) || (tables.Parser != null) != (model.Rules.Count > 0))
        {
            return "there is a lexer or a parser in only one of them";
        }
        if (tables.Lexer != null && model.States.FirstOrDefault (s => !tables.Lexer.States.ContainsKey (s)) is string state)
        {
            return $"no lexer state {state}";
        }
        return Compare (tables.Lexer?.Cases.Where (c => c.Internal == null).Select (c => c.Id), "l", model.Lexes.Count)
            ?? Compare (tables.Parser?.Rules.Where (r => r.Internal == null).Select (r => r.Id), "r", model.Rules.Count);
    }

    private static string? Compare (IEnumerable<string?>? ids, string prefix, int count)
    {
        HashSet<string> expected = [.. Enumerable.Range (0, count).Select (i => prefix + i)];
        HashSet<string> found = [.. (ids ?? []).Select (i => i ?? "(none)")];
        return expected.Except (found).FirstOrDefault () is string missing ? $"nothing for the id {missing}"
            : found.Except (expected).FirstOrDefault () is string unknown ? $"an unknown id {unknown}" : null;
    }
}
