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

namespace CookCC.Tests.Unit;

public class CountSymbolsTest
{
    [Theory]
    [InlineData ("", 0)]
    [InlineData (" \t\r\n", 0)]
    [InlineData ("a", 1)]
    [InlineData ("a 'b' C_1", 3)]
    [InlineData ("'\\'' '\\\\' ''' ' '", 4)]
    [InlineData ("'\\x41' a", 2)]
    [InlineData ("a? b* c+", 3)]
    [InlineData ("(a b)* c", 2)]
    [InlineData ("((a b) 'c' | (d))? e", 2)]
    [InlineData ("(a b) c", 3)]
    [InlineData ("a (b c) d", 4)]
    [InlineData ("a (b c)", 3)]
    [InlineData ("(a b)", 2)]
    [InlineData ("((a b) (c)) d", 4)]
    [InlineData ("a (b (c d)? e) f", 5)]
    [InlineData ("(a (b c)) +\t d", 2)]
    [InlineData ("a ((b c)) \n* (d)", 3)]
    [InlineData ("((a b)?) c", 2)]
    [InlineData ("a (b | c d)", 2)]
    [InlineData ("((a | b c) d) e", 3)]
    [InlineData ("(a (b | c) d | e) f", 2)]
    [InlineData ("(a b) c | d (e f) g", 1)]
    [InlineData ("(a | (b c)) d", 2)]
    [InlineData ("(a | b (c d)) e", 2)]
    [InlineData ("'(' a ')'", 3)]
    [InlineData ("('|' a b) c", 4)]
    [InlineData ("(a b) '?'", 3)]
    [InlineData ("()", -1)]
    [InlineData ("a () b", -1)]
    [InlineData ("(( ))?", -1)]
    [InlineData ("(a | ) b", -1)]
    [InlineData ("(| a) b", -1)]
    [InlineData ("(a | | b) c", -1)]
    [InlineData ("a | b c d | e f", 1)]
    [InlineData ("a b c | d", 1)]
    [InlineData ("a? | (b | c d)+", 1)]
    [InlineData ("(a b) | 'c'", 1)]
    [InlineData ("(a b | c)", 1)]
    [InlineData ("a b |", -1)]
    [InlineData ("| a", -1)]
    [InlineData ("a | | b", -1)]
    [InlineData ("|", -1)]
    [InlineData ("(a", -1)]
    [InlineData ("a)", -1)]
    [InlineData ("'a", -1)]
    [InlineData ("'", -1)]
    [InlineData ("'\\'", -1)]
    [InlineData ("a . b", -1)]
    [InlineData ("1", -1)]
    public void Counts (string rhs, int expected)
    {
        Assert.Equal (expected, ClassReader.CountSymbols (rhs, out _));
    }

    [Theory]
    [InlineData ("a b | c", true)]
    [InlineData ("(a | b) c | d", true)]
    [InlineData ("a", false)]
    [InlineData ("(a | b) c", false)]
    [InlineData ("a '|' b", false)]
    [InlineData ("a |", false)]
    public void IsChoice (string rhs, bool expected)
    {
        ClassReader.CountSymbols (rhs, out bool isChoice);

        Assert.Equal (expected, isChoice);
    }
}
