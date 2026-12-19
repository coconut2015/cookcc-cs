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

namespace CookCC.Tool;

/// <summary>A table of numbers for the template Table.scriban.</summary>
/// <param name="name">the name of the property.</param>
/// <param name="values">the numbers, at least one.</param>
/// <param name="type">the type of the numbers, or null for the smallest one.</param>
internal sealed class Table (string name, IReadOnlyList<int> values, string? type = null)
{
    /// <summary>The name of the property.</summary>
    public string Name => name;

    /// <summary>The type of the numbers.</summary>
    public string Type { get; } = type ?? (values.Min (), values.Max ()) switch
    {
        ( >= 0, <= byte.MaxValue) => "byte",
        ( >= 0, <= ushort.MaxValue) => "ushort",
        ( >= short.MinValue, <= short.MaxValue) => "short",
        _ => "int",
    };

    /// <summary>The numbers, some on each line.</summary>
    public IEnumerable<string> Rows => values.Chunk (32)
        .Select (r => string.Join (",", r.Select (v => v.ToString (CultureInfo.InvariantCulture))));
}
