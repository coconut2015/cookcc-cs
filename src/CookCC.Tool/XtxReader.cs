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
using System.Xml;
using System.Xml.Linq;

namespace CookCC.Tool;

/// <summary>Reads an XTX file. It is strict: wrong tables would only show when a lexer or parser runs.</summary>
internal sealed class XtxReader
{
    private const int Version = 1;

    private readonly string _file;

    private XtxReader (string file)
    {
        _file = file;
    }

    /// <summary>Reads a file.</summary>
    /// <param name="file">the file.</param>
    /// <returns>its content.</returns>
    /// <exception cref="ToolException">if it cannot be read, or is not a whole XTX file of the version we know.</exception>
    public static XtxFile Read (string file)
    {
        return new XtxReader (file).Read ();
    }

    private XtxFile Read ()
    {
        XElement root;
        try
        {
            using XmlReader reader = XmlReader.Create (_file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            root = XDocument.Load (reader, LoadOptions.SetLineInfo).Root!;
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            throw new ToolException (ToolException.CookCCFailed, $"cannot read the tables in {_file}: {ex.Message}");
        }
        if (root.Name != "xtx")
        {
            throw Wrong (root, "expected <xtx>");
        }
        // first, since another version can differ in everything else
        int version = Number (root, "version");
        if (version != Version)
        {
            throw new ToolException (ToolException.CookCCFailed, $"{_file} has version {version} of CookCC's tables, and "
                + $"this cookcc-cs reads version {Version}: use a newer {(version > Version ? "cookcc-cs" : "CookCC")}");
        }

        List<XtxMessage>? messages = null;
        Dictionary<string, int> tokens = [];
        XtxLexer? lexer = null;
        XtxParser? parser = null;
        foreach (XElement element in root.Elements ())
        {
            switch (element.Name.LocalName)
            {
                case "messages" when messages == null:
                    messages = element.Elements ().Select (Message).ToList ();
                    break;
                case "token":
                    Add (tokens, Text (element, "name"), Number (element, "value"), element);
                    break;
                case "lexer" when lexer == null:
                    lexer = Lexer (element);
                    break;
                case "parser" when parser == null:
                    parser = Parser (element);
                    break;
                default:
                    throw Unexpected (element);
            }
        }
        return new XtxFile (messages ?? throw Wrong (root, "no <messages>"), tokens, lexer, parser);
    }

    private XtxMessage Message (XElement element)
    {
        if (element.Name != "error" && element.Name != "warning")
        {
            throw Unexpected (element);
        }
        return new XtxMessage (element.Name == "error", Text (element, "section"), Text (element, "type"),
            (string?)element.Attribute ("id"), OptionalNumber (element, "offset"), OptionalNumber (element, "line"),
            element.Value);
    }

    private XtxLexer Lexer (XElement element)
    {
        Dictionary<string, int>? stats = null;
        Dictionary<string, int> states = [];
        List<XtxCase> cases = [];
        Dictionary<string, XtxArray> arrays = [];
        foreach (XElement child in element.Elements ())
        {
            switch (child.Name.LocalName)
            {
                case "stats" when stats == null:
                    stats = Stats (child);
                    break;
                case "state":
                    Add (states, Text (child, "name"), Number (child, "begin"), child);
                    break;
                case "case":
                    cases.Add (Case (child));
                    break;
                case "array":
                    Add (arrays, Text (child, "name"), Array (child), child);
                    break;
                default:
                    throw Unexpected (child);
            }
        }
        string table = Text (element, "table");
        CheckArrays (element, arrays, table switch
        {
            "full" => ["accept", "next"],
            "ecs" => ["accept", "ecs", "next"],
            // CookCC can leave out "default", but only lexers for bytes have been seen without it, and the tool always
            // asks for Unicode
            "compressed" => ["accept", "ecs", "base", "next", "check", "default"],
            _ => throw Wrong (element, $"unknown table \"{table}\""),
        });
        bool eob = Flag (element, "eob");
        if (eob)
        {
            CheckArrays (element, arrays, ["nul"]);
        }
        return new XtxLexer (table, Flag (element, "unicode"), eob, Flag (element, "backup"), Flag (element, "bol"),
            Flag (element, "bolstates"), Flag (element, "linemode"), Flag (element, "position"),
            stats ?? throw Wrong (element, "no <stats>"), states, cases, arrays);
    }

    private XtxCase Case (XElement element)
    {
        XtxTrail? trail = null;
        XtxTrailSplit? split = null;
        List<XtxGroup> groups = [];
        foreach (XElement child in element.Elements ())
        {
            switch (child.Name.LocalName)
            {
                case "trail" when trail == null && split == null:
                    trail = new XtxTrail (FromEnd (child), Number (child, "length"), Flag (child, "wholechars"));
                    break;
                case "trailsplit" when trail == null && split == null:
                    split = new XtxTrailSplit (
                        Numbers (child, Child (child, "head").Value), Numbers (child, Child (child, "tail").Value));
                    break;
                case "group":
                    groups.Add (new XtxGroup (
                        Text (child, "name"), Place (Child (child, "start")), Place (Child (child, "end"))));
                    break;
                default:
                    throw Unexpected (child);
            }
        }
        return new XtxCase (Number (element, "value"), (string?)element.Attribute ("id"),
            (string?)element.Attribute ("internal"), Flag (element, "newline"), trail, split, groups);
    }

    private XtxPlace Place (XElement element)
    {
        List<XtxScan> scans = [];
        foreach (XElement child in element.Elements ())
        {
            if (child.Name != "scan")
            {
                throw Unexpected (child);
            }
            int[] chars = Numbers (child, Text (child, "chars"));
            if (chars.Length % 2 != 0)
            {
                throw Wrong (child, "chars needs pairs of numbers");
            }
            scans.Add (new XtxScan (chars, Number (child, "skip"), Flag (child, "wholechars")));
        }
        return new XtxPlace (Number (element, "offset"), FromEnd (element), Flag (element, "wholechars"), scans);
    }

    private XtxParser Parser (XElement element)
    {
        Dictionary<string, int>? stats = null;
        Dictionary<int, string> symbols = [];
        List<XtxRule> rules = [];
        Dictionary<string, XtxArray> arrays = [];
        foreach (XElement child in element.Elements ())
        {
            switch (child.Name.LocalName)
            {
                case "stats" when stats == null:
                    stats = Stats (child);
                    break;
                case "symbol":
                    Add (symbols, Number (child, "value"), Text (child, "name"), child);
                    break;
                case "rule":
                    rules.Add (Rule (child));
                    break;
                case "array":
                    Add (arrays, Text (child, "name"), Array (child), child);
                    break;
                default:
                    throw Unexpected (child);
            }
        }
        string table = Text (element, "table");
        CheckArrays (element, arrays, table switch
        {
            "ecs" => ["ecs", "reverse", "rules", "lhs", "next"],
            "compressed" => ["ecs", "reverse", "rules", "lhs", "base", "next", "check"],
            _ => throw Wrong (element, $"unknown table \"{table}\""),
        });
        if (stats == null)
        {
            throw Wrong (element, "no <stats>");
        }
        // CookCC changed the meaning of these tables without a new version, and the parser would go to wrong states with the
        // old ones. Now there is a state for each non-terminal. Before, there was nothing or a number for each state, which
        // was the index of a row after those of the states.
        if (table == "compressed"
            && (!arrays.TryGetValue ("gotodefault", out XtxArray? defaults)
                || defaults.Values.Length != stats.GetValueOrDefault ("nonterminals", -1)
                || defaults.Values.Any (s => s >= stats.GetValueOrDefault ("states"))))
        {
            throw new ToolException (ToolException.CookCCFailed,
                $"{_file} has the parser tables of an older CookCC: use a newer CookCC");
        }
        return new XtxParser (table, Flag (element, "recovery"), Flag (element, "parseerror"), Flag (element, "ignore"),
            Flag (element, "capture"), OptionalNumber (element, "baseadd"), stats, symbols, rules, arrays);
    }

    private XtxRule Rule (XElement element)
    {
        int[] symbols = Numbers (element, Text (element, "symbols"));
        int length = Number (element, "length");
        if (symbols.Length != length)
        {
            throw Wrong (element, $"length is {length}, but there are {symbols.Length} symbols");
        }
        return new XtxRule (Number (element, "value"), (string?)element.Attribute ("id"),
            (string?)element.Attribute ("internal"), Text (element, "lhs"), Number (element, "symbol"), symbols,
            (string?)element.Attribute ("terms"));
    }

    private void CheckArrays (XElement element, Dictionary<string, XtxArray> arrays, string[] needed)
    {
        if (needed.FirstOrDefault (n => !arrays.ContainsKey (n)) is string missing)
        {
            throw Wrong (element, $"no array \"{missing}\"");
        }
    }

    private XtxArray Array (XElement element)
    {
        XtxArray array = new XtxArray (Number (element, "min"), Number (element, "max"),
            OptionalNumber (element, "rows") ?? 0, OptionalNumber (element, "columns") ?? 0, Numbers (element, element.Value));
        int size = Number (element, "size");
        if (array.Values.Length != size)
        {
            throw Wrong (element, $"size is {size}, but there are {array.Values.Length} numbers");
        }
        bool table = element.Attribute ("rows") != null || element.Attribute ("columns") != null;
        if (table && (long)array.Rows * array.Columns != size)
        {
            throw Wrong (element, $"{array.Rows} rows of {array.Columns} are not {size} numbers");
        }
        foreach (int value in array.Values)
        {
            if (value < array.Min || value > array.Max)
            {
                throw Wrong (element, $"{value} is not between {array.Min} and {array.Max}");
            }
        }
        return array;
    }

    private Dictionary<string, int> Stats (XElement element)
    {
        return element.Attributes ().ToDictionary (a => a.Name.LocalName, a => Number (element, a.Name.LocalName));
    }

    private void Add<TKey, TValue> (Dictionary<TKey, TValue> list, TKey key, TValue value, XElement element)
        where TKey : notnull
    {
        if (!list.TryAdd (key, value))
        {
            throw Wrong (element, $"\"{key}\" is there twice");
        }
    }

    private XElement Child (XElement element, string name)
    {
        return element.Element (name) ?? throw Wrong (element, $"no <{name}>");
    }

    private string Text (XElement element, string name)
    {
        return (string?)element.Attribute (name) ?? throw Wrong (element, $"no attribute \"{name}\"");
    }

    private bool Flag (XElement element, string name) => OneOf (element, name, "true", "false");

    private bool FromEnd (XElement element) => OneOf (element, "from", "end", "start");

    private bool OneOf (XElement element, string name, string yes, string no)
    {
        string value = Text (element, name);
        if (value != yes && value != no)
        {
            throw Wrong (element, $"{name} is \"{value}\", not \"{yes}\" or \"{no}\"");
        }
        return value == yes;
    }

    private int? OptionalNumber (XElement element, string name)
    {
        return element.Attribute (name) == null ? null : Number (element, name);
    }

    private int Number (XElement element, string name) => ParseNumber (element, Text (element, name));

    private int[] Numbers (XElement element, string text)
    {
        return text.Split ([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select (n => ParseNumber (element, n)).ToArray ();
    }

    private int ParseNumber (XElement element, string text)
    {
        return int.TryParse (text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
            ? number : throw Wrong (element, $"\"{text}\" is not a number");
    }

    private ToolException Unexpected (XElement element) => Wrong (element, "not expected here");

    private ToolException Wrong (XElement element, string message)
    {
        return new ToolException (ToolException.CookCCFailed,
            $"cannot use CookCC's tables, which is not a mistake in the grammar: {_file}, line {((IXmlLineInfo)element).LineNumber}: "
                + $"<{element.Name.LocalName}>: {message}");
    }
}
