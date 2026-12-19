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
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Bench;

// bench: all measurements; bench start spans|arrays: the first use of the tables in a new process

if (args.Length == 2)
{
    long bytes = GC.GetAllocatedBytesForCurrentThread ();
    long start = Stopwatch.GetTimestamp ();
    int x = args[1] == "spans" ? First.Spans () : First.Arrays ();
    Console.WriteLine ($"{Stopwatch.GetElapsedTime (start).TotalMicroseconds:F0} {GC.GetAllocatedBytesForCurrentThread () - bytes} {x}");
    return;
}

Console.WriteLine ($".NET {Environment.Version}");
char[] text = Input.Text (1_000_000);
Measure.Run ("lexer, ns per char", text.Length,
    ("spans, byte ecs", () => Lexers.Span (text)), ("spans, ushort ecs", () => Lexers.SpanWide (text)),
    ("static arrays, byte ecs", () => Lexers.Array (text)), ("static arrays, ushort ecs", () => Lexers.ArrayWide (text)),
    ("no bounds checks", () => Lexers.Unchecked (text)));
int[] ops = Input.Operations (300_000);
Measure.Run ("int values, ns per reduction", ops.Length,
    ("object", () => Values.Boxed (ops)), ("struct object+int", () => Values.Small (ops)),
    ("struct object+int+long+double", () => Values.Wide (ops)));
Measure.Run ("reference values, ns per reduction", ops.Length,
    ("object", () => Values.BoxedRef (ops)), ("struct object+int", () => Values.SmallRef (ops)),
    ("struct object+int+long+double", () => Values.WideRef (ops)));

static class First
{
    [MethodImpl (MethodImplOptions.NoInlining)]
    public static int Spans () => Bench.Spans.Next[100] + Bench.Spans.Ecs[100];
    [MethodImpl (MethodImplOptions.NoInlining)]
    public static int Arrays () => Bench.Arrays.Next[100] + Bench.Arrays.Ecs[100];
}

static class Measure
{
    /// <summary>Rounds of every variant in turn, so that a slow moment of the machine hits all of them.</summary>
    public static void Run (string title, int count, params (string Name, Func<long> Body)[] variants)
    {
        const int Rounds = 25;
        double[][] times = variants.Select (_ => new double[Rounds]).ToArray ();
        long[] bytes = new long[variants.Length];
        long expected = variants[0].Body ();
        for (int round = -30; round < Rounds; ++round)  // negative: warm up, until the JIT is done
        {
            for (int i = 0; i < variants.Length; ++i)
            {
                long allocated = GC.GetAllocatedBytesForCurrentThread ();
                long start = Stopwatch.GetTimestamp ();
                long result = variants[i].Body ();
                double ns = Stopwatch.GetElapsedTime (start).TotalNanoseconds / count;
                bytes[i] = GC.GetAllocatedBytesForCurrentThread () - allocated;
                if (result != expected)
                {
                    throw new InvalidOperationException (variants[i].Name + " differs");
                }
                if (round >= 0)
                {
                    times[i][round] = ns;
                }
            }
        }
        Console.WriteLine (title);
        for (int i = 0; i < variants.Length; ++i)
        {
            Array.Sort (times[i]);
            Console.WriteLine ($"  {variants[i].Name,-30} median {times[i][Rounds / 2]:F2}  range {times[i][0]:F2}-{times[i][^1]:F2}  bytes {(double)bytes[i] / count:F1}");
        }
    }
}

static class Input
{
    public static char[] Text (int size)
    {
        string[] words = { "public", "static", "int", "index", "value", "return", "if", "for", "count", "buffer", "x", "\u00e9t\u00e9", "123", "4.5",
            "\"text \\\" more\"", "// comment\n", "/* block */", "+", "=", "(", ")", ";", "{", "}", "class", "interface", "someLongerName" };
        Random random = new Random (1);
        System.Text.StringBuilder sb = new System.Text.StringBuilder ();
        while (sb.Length < size)
        {
            sb.Append (words[random.Next (words.Length)]).Append (random.Next (8) == 0 ? "\n    " : " ");
        }
        return sb.ToString ().ToCharArray ();
    }

    /// <summary>A number pushes itself; -1 and -2 pop two values and push one, as a rule with two values does.</summary>
    public static int[] Operations (int size)
    {
        Random random = new Random (1);
        int[] ops = new int[size];
        for (int i = 0, depth = 0; i < size; ++i)
        {
            bool push = depth < 2 || (depth < 50 && random.Next (2) == 0);
            ops[i] = push ? random.Next (1, 1_000_000) : -random.Next (1, 3);
            depth += push ? 1 : -1;
        }
        return ops;
    }
}

static class Lexers
{
    public static long Span (char[] text)
    {
        ReadOnlySpan<ushort> next = Spans.Next;
        ReadOnlySpan<byte> ecs = Spans.Ecs;
        long sum = 0;
        for (int pos = 0; pos < text.Length;)
        {
            int state = Spans.Start, token = 0, end = pos + 1;
            for (int at = pos; at < text.Length;)
            {
                state = next[state + ecs[text[at++]]];
                if (state == 0)
                {
                    break;
                }
                int accept = next[state];
                if (accept != 0)
                {
                    token = accept;
                    end = at;
                }
            }
            sum = sum * 31 + token + end;
            pos = end;
        }
        return sum;
    }

    public static long SpanWide (char[] text)
    {
        ReadOnlySpan<ushort> next = Spans.Next;
        ReadOnlySpan<ushort> ecs = Spans.EcsWide;
        long sum = 0;
        for (int pos = 0; pos < text.Length;)
        {
            int state = Spans.Start, token = 0, end = pos + 1;
            for (int at = pos; at < text.Length;)
            {
                state = next[state + ecs[text[at++]]];
                if (state == 0)
                {
                    break;
                }
                int accept = next[state];
                if (accept != 0)
                {
                    token = accept;
                    end = at;
                }
            }
            sum = sum * 31 + token + end;
            pos = end;
        }
        return sum;
    }

    public static long Array (char[] text)
    {
        ushort[] next = Arrays.Next;
        byte[] ecs = Arrays.Ecs;
        long sum = 0;
        for (int pos = 0; pos < text.Length;)
        {
            int state = Spans.Start, token = 0, end = pos + 1;
            for (int at = pos; at < text.Length;)
            {
                state = next[state + ecs[text[at++]]];
                if (state == 0)
                {
                    break;
                }
                int accept = next[state];
                if (accept != 0)
                {
                    token = accept;
                    end = at;
                }
            }
            sum = sum * 31 + token + end;
            pos = end;
        }
        return sum;
    }

    public static long ArrayWide (char[] text)
    {
        ushort[] next = Arrays.Next;
        ushort[] ecs = Arrays.EcsWide;
        long sum = 0;
        for (int pos = 0; pos < text.Length;)
        {
            int state = Spans.Start, token = 0, end = pos + 1;
            for (int at = pos; at < text.Length;)
            {
                state = next[state + ecs[text[at++]]];
                if (state == 0)
                {
                    break;
                }
                int accept = next[state];
                if (accept != 0)
                {
                    token = accept;
                    end = at;
                }
            }
            sum = sum * 31 + token + end;
            pos = end;
        }
        return sum;
    }

    /// <summary>What the bounds checks on the tables cost; the generated code would not do this.</summary>
    public static long Unchecked (char[] text)
    {
        ref ushort next = ref MemoryMarshal.GetReference (Spans.Next);
        ref byte ecs = ref MemoryMarshal.GetReference (Spans.Ecs);
        long sum = 0;
        for (int pos = 0; pos < text.Length;)
        {
            int state = Spans.Start, token = 0, end = pos + 1;
            for (int at = pos; at < text.Length;)
            {
                state = Unsafe.Add (ref next, state + Unsafe.Add (ref ecs, (nint)text[at++]));
                if (state == 0)
                {
                    break;
                }
                int accept = Unsafe.Add (ref next, state);
                if (accept != 0)
                {
                    token = accept;
                    end = at;
                }
            }
            sum = sum * 31 + token + end;
            pos = end;
        }
        return sum;
    }
}

struct SmallValue
{
    public object? O;
    public int I;
}

struct WideValue
{
    public object? O;
    public int I;
    public long L;
    public double D;
}

static class Values
{
    private static readonly string[] s_names = Enumerable.Range (0, 64).Select (i => "n" + i).ToArray ();

    // the user's actions are methods; calls to them stay calls
    [MethodImpl (MethodImplOptions.NoInlining)] private static int Number (int op) => op;
    [MethodImpl (MethodImplOptions.NoInlining)] private static int Add (int a, int b) => a + b;
    [MethodImpl (MethodImplOptions.NoInlining)] private static int Xor (int a, int b) => a ^ b;
    [MethodImpl (MethodImplOptions.NoInlining)] private static string Name (int op) => s_names[op & 63];
    [MethodImpl (MethodImplOptions.NoInlining)] private static string Left (string a, string b) => a;
    [MethodImpl (MethodImplOptions.NoInlining)] private static string Right (string a, string b) => b;

    public static long Boxed (int[] ops)
    {
        object?[] stack = new object?[64];
        int top = 0;
        foreach (int op in ops)
        {
            switch (op)
            {
                case -1: --top; stack[top - 1] = Add ((int)stack[top - 1]!, (int)stack[top]!); break;
                case -2: --top; stack[top - 1] = Xor ((int)stack[top - 1]!, (int)stack[top]!); break;
                default: stack[top++] = Number (op); break;
            }
        }
        return (int)stack[0]!;
    }

    public static long Small (int[] ops)
    {
        SmallValue[] stack = new SmallValue[64];
        int top = 0;
        foreach (int op in ops)
        {
            SmallValue value = default;
            switch (op)
            {
                case -1: --top; value.I = Add (stack[top - 1].I, stack[top].I); --top; break;
                case -2: --top; value.I = Xor (stack[top - 1].I, stack[top].I); --top; break;
                default: value.I = Number (op); break;
            }
            stack[top++] = value;
        }
        return stack[0].I;
    }

    public static long Wide (int[] ops)
    {
        WideValue[] stack = new WideValue[64];
        int top = 0;
        foreach (int op in ops)
        {
            WideValue value = default;
            switch (op)
            {
                case -1: --top; value.I = Add (stack[top - 1].I, stack[top].I); --top; break;
                case -2: --top; value.I = Xor (stack[top - 1].I, stack[top].I); --top; break;
                default: value.I = Number (op); break;
            }
            stack[top++] = value;
        }
        return stack[0].I;
    }

    public static long BoxedRef (int[] ops)
    {
        object?[] stack = new object?[64];
        int top = 0;
        foreach (int op in ops)
        {
            switch (op)
            {
                case -1: --top; stack[top - 1] = Left ((string)stack[top - 1]!, (string)stack[top]!); break;
                case -2: --top; stack[top - 1] = Right ((string)stack[top - 1]!, (string)stack[top]!); break;
                default: stack[top++] = Name (op); break;
            }
        }
        return ((string)stack[0]!).Length;
    }

    public static long SmallRef (int[] ops)
    {
        SmallValue[] stack = new SmallValue[64];
        int top = 0;
        foreach (int op in ops)
        {
            SmallValue value = default;
            switch (op)
            {
                case -1: --top; value.O = Left ((string)stack[top - 1].O!, (string)stack[top].O!); --top; break;
                case -2: --top; value.O = Right ((string)stack[top - 1].O!, (string)stack[top].O!); --top; break;
                default: value.O = Name (op); break;
            }
            stack[top++] = value;
        }
        return ((string)stack[0].O!).Length;
    }

    public static long WideRef (int[] ops)
    {
        WideValue[] stack = new WideValue[64];
        int top = 0;
        foreach (int op in ops)
        {
            WideValue value = default;
            switch (op)
            {
                case -1: --top; value.O = Left ((string)stack[top - 1].O!, (string)stack[top].O!); --top; break;
                case -2: --top; value.O = Right ((string)stack[top - 1].O!, (string)stack[top].O!); --top; break;
                default: value.O = Name (op); break;
            }
            stack[top++] = value;
        }
        return ((string)stack[0].O!).Length;
    }
}
