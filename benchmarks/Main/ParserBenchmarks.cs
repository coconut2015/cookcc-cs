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
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Reports;
using Benchmarks.Contestants;
using Perfolizer.Horology;
using Perfolizer.Metrology;

namespace Benchmarks;

public enum Size
{
    /// <summary>A text of a line, 1000 times: mostly the cost of starting a parse. In ms, that is the time of one in us.</summary>
    Small1000,
    /// <summary>A text of 100,000 characters, once.</summary>
    Large,
}

/// <summary>All times in milliseconds. The iterations are shorter than usual: all benchmarks take a few minutes.</summary>
public class Milliseconds : ManualConfig
{
    public Milliseconds ()
    {
        SummaryStyle = SummaryStyle.Default.WithTimeUnit (TimeUnit.Millisecond).WithSizeUnit (SizeUnit.KB);
        AddJob (Job.Default.WithWarmupCount (10).WithIterationCount (15).WithIterationTime (TimeInterval.FromMilliseconds (100)));
        AddDiagnoser (MemoryDiagnoser.Default);
    }
}

[Config (typeof (Milliseconds))]
public class CalcBenchmark
{
    private string _text = "";

    [Params (Size.Small1000, Size.Large)]
    public Size Size { get; set; }

    [GlobalSetup]
    public void Setup () => _text = Size == Size.Small1000 ? Inputs.SmallCalc : Inputs.LargeCalc (out _);

    private double Run (Func<string, double> parse)
    {
        for (int i = Size == Size.Small1000 ? 999 : 0; i > 0; --i)
        {
            parse (_text);
        }
        return parse (_text);
    }

    [Benchmark (Baseline = true)]
    public double Handwritten () => Run (Contestants.Handwritten.Calc);

    [Benchmark]
    public double CookCC () => Run (CookCCCompressed.CalcGrammar.Parse);

    [Benchmark]
    public double CookCCEcs () => Run (Benchmarks.CookCCEcs.CalcGrammar.Parse);

    [Benchmark]
    public double GplexGppg () => Run (Gplex.Calc);

    [Benchmark]
    public double Antlr () => Run (Contestants.Antlr.Calc);

    [Benchmark]
    public double Parlot () => Run (ParlotFluent.Calc);

    [Benchmark]
    public double Csly () => Run (Contestants.Csly.Calc);
}

[Config (typeof (Milliseconds))]
public class JsonBenchmark
{
    private string _text = "";

    [Params (Size.Small1000, Size.Large)]
    public Size Size { get; set; }

    [GlobalSetup]
    public void Setup () => _text = Size == Size.Small1000 ? Inputs.SmallJson : Inputs.LargeJson ();

    private object? Run (Func<string, object?> parse)
    {
        for (int i = Size == Size.Small1000 ? 999 : 0; i > 0; --i)
        {
            parse (_text);
        }
        return parse (_text);
    }

    [Benchmark (Baseline = true)]
    public object? Handwritten () => Run (Contestants.Handwritten.Json);

    [Benchmark]
    public object? CookCC () => Run (CookCCCompressed.JsonGrammar.Parse);

    [Benchmark]
    public object? CookCCEcs () => Run (Benchmarks.CookCCEcs.JsonGrammar.Parse);

    [Benchmark]
    public object? GplexGppg () => Run (Gplex.Json);

    [Benchmark]
    public object? Antlr () => Run (Contestants.Antlr.Json);

    [Benchmark]
    public object? Parlot () => Run (ParlotFluent.Json);

    [Benchmark]
    public object? Csly () => Run (Contestants.Csly.Json);
}

/// <summary>Only finds the tokens of the large JSON text and counts them.</summary>
[Config (typeof (Milliseconds))]
public class LexerBenchmark
{
    private readonly string _text = Inputs.LargeJson ();

    [Benchmark (Baseline = true)]
    public int Handwritten () => Contestants.Handwritten.Tokens (_text);

    [Benchmark]
    public int CookCC () => CookCCCompressed.JsonTokens.Count (_text);

    [Benchmark]
    public int CookCCEcs () => Benchmarks.CookCCEcs.JsonTokens.Count (_text);

    [Benchmark]
    public int Gplex () => Contestants.Gplex.Tokens (_text);

    [Benchmark]
    public int Antlr () => Contestants.Antlr.Tokens (_text);

    [Benchmark]
    public int Csly () => Contestants.Csly.Tokens (_text);
}
