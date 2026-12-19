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
using CookCC.Tool;
using Scriban.Syntax;

namespace CookCC.Tests.Unit;

/// <summary>The class that runs the templates. What the templates write is tested with the lexers and parsers.</summary>
public class TemplatesTest
{
    [Theory]
    [InlineData (new[] { 0, 255 }, null, "byte", "0,255")]
    [InlineData (new[] { 256, 65535 }, null, "ushort", "256,65535")]
    [InlineData (new[] { -1, 32767 }, null, "short", "-1,32767")]
    [InlineData (new[] { -1, 32768 }, null, "int", "-1,32768")]
    [InlineData (new[] { 1 }, "int", "int", "1")]
    public void TypesOfTables (int[] values, string? type, string expected, string row)
    {
        Table table = new Table ("Name", values, type);

        Assert.Equal (expected, table.Type);
        Assert.Equal ([row], table.Rows);
    }

    /// <summary>Scriban has limits for texts and loops, and a table of all characters is longer.</summary>
    [Fact]
    public void LongTable ()
    {
        Table table = new Table ("Name", Enumerable.Repeat (12345678, 300000).ToArray ());

        string[] lines = Templates.Write ("Table", new { Table = table });

        Assert.Equal (9375 + 3, lines.Length);
        Assert.Equal ("public static global::System.ReadOnlySpan<int> Name => new int[]", lines[0]);
        Assert.Equal ("};", lines[^1]);
        Assert.All (lines[2..^1], l => Assert.Equal (4 + 32 * 9, l.Length));
    }

    /// <summary>A wrong name in a template must not just leave a gap in the code.</summary>
    [Fact]
    public void MissingValue ()
    {
        ScriptRuntimeException ex = Assert.Throws<ScriptRuntimeException> (() => Templates.Write ("Lexer", new { Compressed = true }));

        Assert.Contains ("Lexer(", ex.Message);
        Assert.Contains ("table_states", ex.Message);
        Assert.Throws<InvalidOperationException> (() => Templates.Write ("None", new { }));
    }
}
