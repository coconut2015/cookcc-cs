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
namespace CookCC.Tool;

/// <summary>What CookCC writes with <c>-lang xtx</c>; CookCC's documentation describes each part.</summary>
/// <param name="Messages">the errors and warnings. With an error, there is no lexer and no parser.</param>
/// <param name="Tokens">the number of each named token.</param>
/// <param name="Lexer">the lexer; null if there is none.</param>
/// <param name="Parser">the parser; null if there is none.</param>
internal sealed record XtxFile (
    IReadOnlyList<XtxMessage> Messages, IReadOnlyDictionary<string, int> Tokens, XtxLexer? Lexer, XtxParser? Parser);

/// <summary>An error or a warning about the grammar.</summary>
/// <param name="IsError">whether it is an error.</param>
/// <param name="Section">the part of CookCC that it is from.</param>
/// <param name="Type">the kind of message.</param>
/// <param name="Id">the id of the element in the .xcc, or null.</param>
/// <param name="Offset">where in the pattern, or null.</param>
/// <param name="Line">the line in the .xcc, or null.</param>
/// <param name="Text">the text, which can have several lines.</param>
internal sealed record XtxMessage (
    bool IsError, string Section, string Type, string? Id, int? Offset, int? Line, string Text);

/// <summary>A table. One with two dimensions has its rows one after the other.</summary>
internal sealed record XtxArray (int Min, int Max, int Rows, int Columns, int[] Values);

internal sealed record XtxLexer (
    string Table,
    bool Unicode,
    bool Eob,
    bool Backup,
    bool Bol,
    bool BolStates,
    bool LineMode,
    bool Position,
    IReadOnlyDictionary<string, int> Stats,
    IReadOnlyDictionary<string, int> States,
    IReadOnlyList<XtxCase> Cases,
    IReadOnlyDictionary<string, XtxArray> Arrays);

/// <summary>What to do for a pattern.</summary>
/// <param name="Value">its number in the tables.</param>
/// <param name="Id">the id of the pattern, or null for a case that CookCC adds.</param>
/// <param name="Internal">default, surrogate or eof for a case that CookCC adds, or null.</param>
/// <param name="Newline">whether the pattern can match a line end.</param>
/// <param name="Trail">trailing context of a fixed length, or null.</param>
/// <param name="TrailSplit">trailing context of another kind, or null.</param>
/// <param name="Groups">the named groups.</param>
internal sealed record XtxCase (
    int Value, string? Id, string? Internal, bool Newline, XtxTrail? Trail, XtxTrailSplit? TrailSplit,
    IReadOnlyList<XtxGroup> Groups);

internal sealed record XtxTrail (bool FromEnd, int Length, bool WholeChars);

internal sealed record XtxTrailSplit (int[] Head, int[] Tail);

internal sealed record XtxGroup (string Name, XtxPlace Start, XtxPlace End);

/// <summary>Where a named group starts or ends.</summary>
internal sealed record XtxPlace (int Offset, bool FromEnd, bool WholeChars, IReadOnlyList<XtxScan> Scans);

internal sealed record XtxScan (int[] Chars, int Skip, bool WholeChars);

internal sealed record XtxParser (
    string Table,
    bool Recovery,
    bool ParseError,
    bool Ignore,
    bool Capture,
    int? BaseAdd,
    IReadOnlyDictionary<string, int> Stats,
    IReadOnlyDictionary<int, string> Symbols,
    IReadOnlyList<XtxRule> Rules,
    IReadOnlyDictionary<string, XtxArray> Arrays);

/// <summary>A production.</summary>
/// <param name="Value">its number in the tables.</param>
/// <param name="Id">the id of the rule, or null for a production that CookCC adds.</param>
/// <param name="Internal">?, *, +, | or group for a production that CookCC adds, or null.</param>
/// <param name="Lhs">the symbol that it defines.</param>
/// <param name="Symbol">the number of that symbol.</param>
/// <param name="Symbols">the numbers of the symbols on its right side.</param>
/// <param name="Terms">the right side of one that CookCC adds, or null.</param>
internal sealed record XtxRule (
    int Value, string? Id, string? Internal, string Lhs, int Symbol, int[] Symbols, string? Terms);
