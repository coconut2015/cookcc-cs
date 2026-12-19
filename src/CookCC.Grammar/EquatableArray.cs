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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace CookCC.Grammar;

/// <summary>
/// An array that is equal to another one with equal elements. The compiler keeps the model of the last run and compares
/// it with the new one to see whether anything has to be generated again; an ordinary array is only equal to itself.
/// </summary>
internal readonly struct EquatableArray<T> (IEnumerable<T> items) : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly T[]? _items = items.ToArray ();

    public int Count => Items.Length;

    private T[] Items => _items ?? [];

    public T this[int index] => Items[index];

    public bool Equals (EquatableArray<T> other) => Items.AsSpan ().SequenceEqual (other.Items);

    public override bool Equals (object? obj) => obj is EquatableArray<T> other && Equals (other);

    public override int GetHashCode () => Items.Aggregate (17, (hash, item) => unchecked(hash * 31 + item.GetHashCode ()));

    /// <summary>Writes the elements, so that the text of a record has them.</summary>
    /// <returns>the text.</returns>
    public override string ToString () => "[" + string.Join (", ", Items) + "]";

    public IEnumerator<T> GetEnumerator () => ((IEnumerable<T>)Items).GetEnumerator ();

    IEnumerator IEnumerable.GetEnumerator () => GetEnumerator ();
}
