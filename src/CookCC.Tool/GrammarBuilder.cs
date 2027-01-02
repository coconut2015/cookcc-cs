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
/// <param name="findRunner">finds what starts CookCC; only called if there is something to do for it.</param>
/// <param name="output">the folder for the files: for each grammar class, a folder of its own with the files for and from
/// CookCC, and its C# code.</param>
/// <param name="codeFolder">another folder for the C# code, or null.</param>
internal sealed class GrammarBuilder (Func<CookCCRunner> findRunner, string output, string? codeFolder = null)
{
    /// <summary>The name of the file with the names of all files with C# code, which the targets of the package read.</summary>
    public const string ListName = "cookcc.files";

    // Java 8 on Windows loses letters of an argument that are not in the code page of the system, and a class can have
    // any letter in its name. So the name of the class is that of the folder.
    private const string XccName = "grammar.xcc";
    private const string XtxName = "grammar.xtx";

    private const string Extension = ".cookcc.cs";

    // the tables until everything is checked, so that a grammar.xtx is always a good one
    private const string NewName = "grammar.xtx.tmp";

    // which versions of cookcc-cs and CookCC made the tables
    private const string ToolsName = "grammar.tools";

    // whether two names are one file
    private static readonly StringComparer _fileNames =
        OperatingSystem.IsWindows () || OperatingSystem.IsMacOS () ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly Lazy<CookCCRunner> _runner = new Lazy<CookCCRunner> (findRunner);
    private readonly string _code = Path.GetFullPath (codeFolder ?? output);

    /// <summary>Whether the run had a warning. Such a run is not kept, or the next build would be silent about it, also
    /// when the warning is an error for that build.</summary>
    public bool HasWarnings { get; private set; }

    /// <summary>Forgets the last good run, so that the targets start the next one in any case.</summary>
    public void Forget ()
    {
        OnFiles (output, () =>
        {
            foreach (string file in Directory.GetFiles (output, "cookcc.*.done"))
            {
                File.Delete (file);
            }
        });
    }

    /// <summary>Writes the file that the targets take for the result of a good run. Its name depends on the options, so a
    /// build with others that uses the same folder knows that the files are not its own.</summary>
    /// <param name="name">the name of the file that says so, such as <c>cookcc.1234.done</c>.</param>
    public void Remember (string name)
    {
        OnFiles (output, () => File.WriteAllText (Path.Combine (output, Path.GetFileName (name)), ""));
    }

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
        if (GrammarReader.ReadHeader (input) is string header)
        {
            grammars = grammars.Select (g => g with { Model = g.Model == null ? null : g.Model with { FileHeader = header } }).ToList ();
        }
        List<string> keys = grammars.Where (g => g.Model != null).Select (g => GrammarFiles.Key (g.Model!)).ToList ();
        string[] files = grammars.Where (g => g.Model != null && !IsEmpty (g.Model))
            .Select (g => CodeFile (GrammarFiles.Name (GrammarFiles.Key (g.Model!), keys))).ToArray ();
        string[] before = [.. ReadList (), .. FindWritten ()];
        // if the run is stopped, the next one knows both
        WriteList (before.Union (files));
        bool good = true;
        foreach (GrammarResult grammar in grammars)
        {
            string name = grammar.Model == null ? "" : GrammarFiles.Name (GrammarFiles.Key (grammar.Model), keys);
            bool built = false;
            IReadOnlyList<ToolMessage> found;
            try
            {
                built = Build (compilation, grammar, name, out found) != null;
            }
            finally
            {
                // The code of an older grammar must not stay. In a folder of the user it may be under version control,
                // and there the source generator warns about it.
                if (!built && name != "" && _code == Path.GetFullPath (output))
                {
                    OnFiles (_code, () => File.Delete (CodeFile (name)));
                }
            }
            good &= built;
            HasWarnings |= found.Any (m => !m.IsError);
            foreach (ToolMessage message in found)
            {
                messages.WriteLine (message);
            }
        }
        if (good)
        {
            foreach (string file in before.Except (files, _fileNames))
            {
                // the grammar is still there if only the folder for the code changed
                string name = Path.GetFileName (file);
                Remove (file, !files.Select (Path.GetFileName).Contains (name, _fileNames));
            }
            WriteList (files);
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
        if (IsEmpty (model))
        {
            // a class that was just started; there is nothing to do for CookCC
            messages = [];
            return new XtxFile ([], new Dictionary<string, int> (), null, null);
        }

        string folder = Path.Combine (output, name);
        (string text, IReadOnlyDictionary<int, string> lines) = XccWriter.Write (model);
        XtxFile? old = ReadOld (folder, text);
        XtxFile tables = old ?? Run (folder, text);
        MessageMapper mapper = new MessageMapper (compilation, grammar, lines);
        // the check of the rules finds the same symbols as "unfinished-rule", and for us they are an error (COOKCC073)
        messages = tables.Messages.Where (m => m.Type != "unfinished-rule").Select (mapper.Map).ToList ();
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
        if (found.Any (m => m.IsError))
        {
            return null;
        }
        string code = CodeWriter.Write (model, tables, symbols);
        OnFiles (_code, () => WriteIfChanged (CodeFile (name), code));
        if (old == null)
        {
            OnFiles (folder, () => File.Move (Path.Combine (folder, NewName), Path.Combine (folder, XtxName), true));
        }
        return tables;
    }

    // a class that was just started
    private static bool IsEmpty (GrammarModel model) => model.Lexes.Count == 0 && model.Rules.Count == 0;

    private string CodeFile (string name) => Path.Combine (_code, name + Extension);

    // The same text keeps its time, so that nothing that depends on it is built again. A build at the same time that
    // reads the file gets the old text or the new one, but never a part.
    private static void WriteIfChanged (string file, string text)
    {
        if (!File.Exists (file) || File.ReadAllText (file) != text)
        {
            string part = $"{file}.{Environment.ProcessId}.tmp";
            Directory.CreateDirectory (Path.GetDirectoryName (file)!);
            File.WriteAllText (part, text, new UTF8Encoding (false));
            File.Move (part, file, true);
        }
    }

    // ---- files of grammars that are gone ----

    private string[] ReadList ()
    {
        string file = Path.Combine (output, ListName);
        string[] files = [];
        OnFiles (output, () => files = File.Exists (file) ? File.ReadAllLines (file) : []);
        return files;
    }

    // The list is in obj, and a folder of the user for the code stays when that is deleted, or comes from version control
    // without it. The compiler gets all files with this name there, also those that the list does not know.
    private string[] FindWritten ()
    {
        string[] files = [];
        OnFiles (_code, () => files = !Directory.Exists (_code) ? [] : Directory.GetFiles (_code, "*" + Extension)
            .Where (f => ApiWriter.IsPart (File.ReadLines (f))).ToArray ());
        return files;
    }

    private void WriteList (IEnumerable<string> files)
    {
        string text = string.Concat (files.Distinct (_fileNames).Select (f => f + "\n"));
        OnFiles (output, () => WriteIfChanged (Path.Combine (output, ListName), text));
    }

    private void Remove (string file, bool isGone)
    {
        if (!file.EndsWith (Extension, StringComparison.Ordinal))
        {
            // not a list of ours
            return;
        }
        string folder = Path.Combine (output, Path.GetFileName (file)[..^Extension.Length]);
        OnFiles (file, () =>
        {
            if (File.Exists (file))
            {
                File.Delete (file);
            }
            if (!isGone || !Directory.Exists (folder))
            {
                return;
            }
            foreach (string name in new[] { XccName, XtxName, NewName, ToolsName })
            {
                File.Delete (Path.Combine (folder, name));
            }
            if (!Directory.EnumerateFileSystemEntries (folder).Any ())
            {
                Directory.Delete (folder);
            }
        });
    }

    // ---- CookCC ----

    // Gets the tables of the last run if CookCC would make the same ones again. They are only there if it was a good run.
    private XtxFile? ReadOld (string folder, string text)
    {
        string tables = Path.Combine (folder, XtxName);
        try
        {
            return File.Exists (tables) && File.ReadAllText (Path.Combine (folder, XccName)) == text
                && File.ReadAllText (Path.Combine (folder, ToolsName)) == Tools () ? XtxReader.Read (tables) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || (ex is ToolException { Id: ToolException.CookCCFailed }))
        {
            return null;
        }
    }

    private string Tools ()
    {
        FileInfo jar = new FileInfo (_runner.Value.Jar);
        return string.Create (CultureInfo.InvariantCulture,
            $"cookcc-cs {CommandLine.Version}\n{jar.FullName}\n{jar.Length} {jar.LastWriteTimeUtc.Ticks}\n");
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
            File.WriteAllText (Path.Combine (folder, ToolsName), Tools (), new UTF8Encoding (false));
        });

        (int exitCode, string standard, string error) = _runner.Value.Run (folder, "-lang", "xtx", "-eob", "off", "-o", NewName, XccName);
        if (!File.Exists (result))
        {
            // a jar that is something else or too old has a better message
            _runner.Value.CheckVersion ();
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

    private static void OnFiles (string place, Action action)
    {
        try
        {
            // a build at the same time, or a virus scanner, has a file open for a moment
            for (int i = 0; i < 10; ++i)
            {
                try
                {
                    action ();
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep (50);
                }
            }
            action ();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.CannotWrite, $"cannot write to {place}: {ex.Message}");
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
