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
using System.Globalization;
using System.Text;

namespace Benchmarks;

/// <summary>The texts to parse. They are random, but the same in every run.</summary>
public static class Inputs
{
    public const string SmallCalc = "1 + 2 * (3.5 - 4) / 5 - -6;\n";
    public const string SmallJson = "{\"id\": 17, \"name\": \"a \\\"b\\\"\", \"on\": true, \"at\": [1.5, -2, null]}\n";
    private const int LargeLength = 100_000;

    /// <summary>Makes statements such as <c>1 + 2 * (3 - 4);</c>.</summary>
    /// <param name="sum">the sum of their values, computed here from the numbers and not from the text</param>
    public static string LargeCalc (out double sum)
    {
        Random random = new Random (1);
        StringBuilder text = new StringBuilder ();
        sum = 0;
        while (text.Length < LargeLength)
        {
            sum += Sum (random, text, 3);
            text.Append (";\n");
        }
        return text.ToString ();
    }

    private static double Sum (Random random, StringBuilder text, int depth)
    {
        double value = Product (random, text, depth);
        for (int i = random.Next (4); i > 0; --i)
        {
            bool plus = random.Next (2) == 0;
            text.Append (plus ? " + " : " - ");
            double right = Product (random, text, depth);
            value = plus ? value + right : value - right;
        }
        return value;
    }

    private static double Product (Random random, StringBuilder text, int depth)
    {
        double value = Unary (random, text, depth);
        for (int i = random.Next (3); i > 0; --i)
        {
            // only a number to divide by, which is not 0
            bool times = random.Next (2) == 0;
            text.Append (times ? " * " : " / ");
            double right = Unary (random, text, times ? depth : 0);
            value = times ? value * right : value / right;
        }
        return value;
    }

    private static double Unary (Random random, StringBuilder text, int depth)
    {
        if (random.Next (8) == 0)
        {
            // not two in a row, which csly cannot parse
            text.Append ('-');
            return -Operand (random, text, depth);
        }
        return Operand (random, text, depth);
    }

    private static double Operand (Random random, StringBuilder text, int depth)
    {
        if (depth > 0 && random.Next (4) == 0)
        {
            text.Append ('(');
            double value = Sum (random, text, depth - 1);
            text.Append (')');
            return value;
        }
        double number = random.Next (3) == 0 ? random.Next (1, 100_000) / 100.0 : random.Next (1, 1000);
        text.Append (number.ToString (CultureInfo.InvariantCulture));
        return number;
    }

    /// <summary>Makes an array of records with nested values.</summary>
    public static string LargeJson ()
    {
        Random random = new Random (2);
        StringBuilder text = new StringBuilder ("[\n");
        for (int id = 1; text.Length < LargeLength; ++id)
        {
            text.Append (id == 1 ? "  " : ",\n  ");
            text.Append (CultureInfo.InvariantCulture, $"{{\n    \"id\": {id},\n    \"name\": ");
            Words (random, text, 2);
            text.Append (",\n    \"text\": ");
            Words (random, text, random.Next (3, 15));
            text.Append (CultureInfo.InvariantCulture, $",\n    \"active\": {(random.Next (2) == 0 ? "true" : "false")}");
            text.Append (",\n    \"parent\": ").Append (random.Next (2) == 0 ? "null" : "{ \"id\": 1, \"tags\": [], \"more\": {} }");
            text.Append (",\n    \"values\": [");
            for (int i = random.Next (8); i >= 0; --i)
            {
                text.Append (CultureInfo.InvariantCulture, $"{random.Next (-100_000, 100_000) / 100.0}");
                text.Append (i > 0 ? ", " : "");
            }
            text.Append ("]\n  }");
        }
        return text.Append ("\n]\n").ToString ();
    }

    private static void Words (Random random, StringBuilder text, int count)
    {
        string[] special = ["\\n", "\\\"", "\\\\", "\\u00e9", "\u00fc", "\u4e2d"];
        text.Append ('"');
        for (int i = 0; i < count; ++i)
        {
            text.Append (i > 0 ? " " : "");
            for (int j = random.Next (2, 10); j > 0; --j)
            {
                text.Append ((char)('a' + random.Next (26)));
            }
            text.Append (random.Next (12) == 0 ? special[random.Next (special.Length)] : "");
        }
        text.Append ('"');
    }
}
