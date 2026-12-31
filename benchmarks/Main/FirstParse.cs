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
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace Benchmarks;

/// <summary>Measures the first parse of a small text in a new process: the compiler of .NET, the tables, and for some tools
/// the making of the parser.</summary>
internal static class FirstParse
{
    private const int Rounds = 21;

    /// <summary>Prints the median for each tool, in milliseconds. The tools take turns, so that a slow moment of the
    /// machine does not hit only one.</summary>
    public static void RunAll ()
    {
        string[] languages = ["calc", "json"];
        double[,][] times = new double[Contestant.All.Count, languages.Length][];
        for (int round = 0; round < Rounds; ++round)
        {
            for (int tool = 0; tool < Contestant.All.Count; ++tool)
            {
                for (int language = 0; language < languages.Length; ++language)
                {
                    times[tool, language] ??= new double[Rounds];
                    times[tool, language][round] = Start (Contestant.All[tool].Name, languages[language]);
                }
            }
        }
        Console.WriteLine ("| First parse, ms | Calc | JSON |\n|---|---:|---:|");
        for (int tool = 0; tool < Contestant.All.Count; ++tool)
        {
            string[] medians = Enumerable.Range (0, languages.Length)
                .Select (language => times[tool, language].Order ().ElementAt (Rounds / 2).ToString ("F1", CultureInfo.InvariantCulture)).ToArray ();
            Console.WriteLine ($"| {Contestant.All[tool].Name} | {string.Join (" | ", medians)} |");
        }
    }

    private static double Start (string tool, string language)
    {
        ProcessStartInfo info = new ProcessStartInfo ("dotnet", [typeof (FirstParse).Assembly.Location, "first", tool, language])
        {
            RedirectStandardOutput = true,
        };
        using Process process = Process.Start (info)!;
        string output = process.StandardOutput.ReadToEnd ();
        process.WaitForExit ();
        return process.ExitCode == 0
            ? double.Parse (output, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException ($"{tool} {language} failed.");
    }

    /// <summary>Measures one tool in this process.</summary>
    public static void RunOne (string name, string language)
    {
        Contestant tool = Contestant.All.Single (tool => tool.Name == name);
        long start = Stopwatch.GetTimestamp ();
        if (language == "calc")
        {
            tool.Calc (Inputs.SmallCalc);
        }
        else
        {
            tool.Json (Inputs.SmallJson);
        }
        Console.WriteLine (Stopwatch.GetElapsedTime (start).TotalMilliseconds.ToString (CultureInfo.InvariantCulture));
    }
}
