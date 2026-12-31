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
namespace Benchmarks.Contestants;

/// <summary>GPLEX and GPPG: the grammars and the generated code are in the folder Gplex.</summary>
public static class Gplex
{
    public static double Calc (string text)
    {
        GplexCalc.Scanner scanner = new GplexCalc.Scanner ();
        scanner.SetSource (text, 0);
        GplexCalc.Parser parser = new GplexCalc.Parser (scanner);
        parser.Parse ();
        return parser.Sum;
    }

    public static object? Json (string text)
    {
        GplexJson.Scanner scanner = new GplexJson.Scanner ();
        scanner.SetSource (text, 0);
        GplexJson.Parser parser = new GplexJson.Parser (scanner);
        parser.Parse ();
        return parser.Result;
    }

    public static int Tokens (string text)
    {
        GplexJsonTokens.Scanner scanner = new GplexJsonTokens.Scanner ();
        scanner.SetSource (text, 0);
        int count = 0;
        while (scanner.yylex () != (int)GplexJsonTokens.Tokens.EOF)
        {
            ++count;
        }
        return count;
    }
}
