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
using System.Collections.Generic;
using Parlot.Fluent;
using static Parlot.Fluent.Parsers;

namespace Benchmarks.Contestants;

/// <summary>Parlot with its fluent API, as its own samples do it. It has no lexer. The parsers are made once.
/// Its numbers and strings are not those of JSON in all cases: it takes <c>1.</c> and <c>"\x41"</c>, but not <c>"\/"</c>.</summary>
public static class ParlotFluent
{
    public static double Calc (string text) =>
        CalcParser.Program.TryParse (text, out double sum) ? sum : throw new FormatException ("Parlot cannot parse this.");

    public static object? Json (string text) =>
        JsonParser.Document.TryParse (text, out object? value) ? value : throw new FormatException ("Parlot cannot parse this.");

    // classes of their own, so that the first use of one does not make both
    private static class CalcParser
    {
        public static readonly Parser<double> Program = Make ();

        private static Parser<double> Make ()
        {
            Deferred<double> expr = Deferred<double> ();
            Parser<double> number = Terms.Number<double> (NumberOptions.AllowDecimalSeparator);
            Parser<double> primary = number.Or (Between (Terms.Char ('('), expr, Terms.Char (')')));
            expr.Parser = primary.Operators ()
                .Unary ((Terms.Char ('-'), static a => -a))
                .LeftAssociative ((Terms.Char ('*'), static (a, b) => a * b), (Terms.Char ('/'), static (a, b) => a / b))
                .LeftAssociative ((Terms.Char ('+'), static (a, b) => a + b), (Terms.Char ('-'), static (a, b) => a - b));
            return ZeroOrMany (expr.AndSkip (Terms.Char (';'))).Then (static values =>
            {
                double sum = 0;
                for (int i = 0; i < values.Count; ++i)
                {
                    sum += values[i];
                }
                return sum;
            }).AndSkip (Literals.WhiteSpace (includeNewLines: true).Optional ()).Eof ();
        }
    }

    private static class JsonParser
    {
        public static readonly Parser<object?> Document = Make ();

        private static Parser<object?> Make ()
        {
            Deferred<object?> value = Deferred<object?> ();
            Parser<Parlot.TextSpan> text = Terms.String (StringLiteralQuotes.Double);
            Parser<char> comma = Terms.Char (',');
            Parser<object?> array = Between (Terms.Char ('['), Separated (comma, value).Optional (), Terms.Char (']'))
                .Then<object?> (static items => items.HasValue ? items.Value : new List<object?> ());
            Parser<KeyValuePair<string, object?>> member = text.AndSkip (Terms.Char (':')).And (value)
                .Then (static pair => new KeyValuePair<string, object?> (pair.Item1.ToString (), pair.Item2));
            Parser<object?> map = Between (Terms.Char ('{'), Separated (comma, member).Optional (), Terms.Char ('}'))
                .Then<object?> (static members =>
                {
                    Dictionary<string, object?> result = new Dictionary<string, object?> ();
                    if (members.HasValue)
                    {
                        foreach (KeyValuePair<string, object?> member in members.Value!)
                        {
                            result[member.Key] = member.Value;
                        }
                    }
                    return result;
                });
            value.Parser = OneOf (
                text.Then<object?> (static s => s.ToString ()),
                Terms.Number<double> (NumberOptions.Float).Then<object?> (static n => n),
                map,
                array,
                Terms.Text ("true").Then<object?> (static _ => true),
                Terms.Text ("false").Then<object?> (static _ => false),
                Terms.Text ("null").Then<object?> (static _ => null));
            return value.AndSkip (Literals.WhiteSpace (includeNewLines: true).Optional ()).Eof ();
        }
    }
}
