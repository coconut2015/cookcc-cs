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
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Benchmarks;

/// <summary>Checks that all tools do the same work: a fast parser with a wrong result would be no use.</summary>
internal static class Check
{
    private static readonly string[] _wrongCalc = ["1 + ;", "1 2;", "(1;", "1);", "1 + 2", "1 $ 2;", "* 1;", "1..2;"];
    private static readonly string[] _wrongJson =
        ["", "[1,]", "[1", "[1 2]", "[] []", "{\"a\" 1}", "{\"a\": 1,}", "{1: 2}", "\"abc", "tru", "[}", "]"];

    /// <summary>Runs all checks and prints what is wrong.</summary>
    /// <returns>the number of mistakes</returns>
    public static int Run ()
    {
        int errors = 0;
        string largeCalc = Inputs.LargeCalc (out double sum);
        string largeJson = Inputs.LargeJson ();
        int tokens = Regex.Count (largeJson, @"""(\\.|[^""\\])*""|-?[0-9.]+|true|false|null|[{}\[\],:]");
        Console.WriteLine ($"calc: {largeCalc.Length} chars, json: {largeJson.Length} chars");
        foreach (Contestant tool in Contestant.All)
        {
            Test ("small calc", () => tool.Calc (Inputs.SmallCalc) == 6.8);
            Test ("large calc", () => tool.Calc (largeCalc) == sum);
            Test ("precedence", () => tool.Calc ("2 - 3 - 4; 24 / 4 / 2; 1 + 2 * 3; -2 * 3 - 1; -(1 + 2);") == -5 + 3 + 7 - 7 - 3);
            Test ("no statement", () => tool.Calc ("") == 0);
            foreach (string text in new[] { Inputs.SmallJson, largeJson, "{}", " [ ] ", "0", "{\"a\": 1, \"a\": 2}", "\"\\u00e9\\n\\\\\"" })
            {
                Test ("json " + text[..Math.Min (text.Length, 20)].ReplaceLineEndings (" "), () => Same (tool.Json (text), Reference (text)));
            }
            if (tool.Tokens != null)
            {
                // csly has the sign as a token
                int signs = tool.Name == "Csly" ? largeJson.Count (c => c == '-') : 0;
                Test ("tokens", () => tool.Tokens ("{\"a\": [1, true]}") == 9);
                Test ("large tokens", () => tool.Tokens (largeJson) == tokens + signs);
            }
            foreach (string text in _wrongCalc)
            {
                Test ("accepts " + text, () => Fails (() => tool.Calc (text)));
            }
            foreach (string text in _wrongJson)
            {
                Test ("accepts " + text, () => Fails (() => tool.Json (text)));
            }

            void Test (string name, Func<bool> test)
            {
                string? problem = null;
                try
                {
                    problem = test () ? null : "wrong";
                }
                catch (Exception e)
                {
                    problem = e.GetType ().Name + ": " + e.Message;
                }
                if (problem != null)
                {
                    ++errors;
                    Console.WriteLine ($"{tool.Name}: {name}: {problem}");
                }
            }
        }
        Console.WriteLine (errors == 0 ? "All tools give the same results." : $"{errors} mistakes");
        return errors;
    }

    private static bool Fails (Func<object?> parse)
    {
        try
        {
            parse ();
            return false;
        }
        catch (FormatException)
        {
            return true;
        }
    }

    /// <summary>Makes the value of a JSON text with the parser of .NET.</summary>
    private static object? Reference (string text)
    {
        using JsonDocument document = JsonDocument.Parse (text);
        return Convert (document.RootElement);
    }

    private static object? Convert (JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                Dictionary<string, object?> members = new Dictionary<string, object?> ();
                foreach (JsonProperty member in element.EnumerateObject ())
                {
                    members[member.Name] = Convert (member.Value);
                }
                return members;
            case JsonValueKind.Array: return element.EnumerateArray ().Select (Convert).ToList ();
            case JsonValueKind.String: return element.GetString ();
            case JsonValueKind.Number: return element.GetDouble ();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }

    private static bool Same (object? a, object? b) => (a, b) switch
    {
        (Dictionary<string, object?> x, Dictionary<string, object?> y) =>
            x.Count == y.Count && x.All (pair => y.TryGetValue (pair.Key, out object? value) && Same (pair.Value, value)),
        (IReadOnlyList<object?> x, IReadOnlyList<object?> y) => x.Count == y.Count && x.Zip (y).All (pair => Same (pair.First, pair.Second)),
        _ => Equals (a, b),
    };
}
