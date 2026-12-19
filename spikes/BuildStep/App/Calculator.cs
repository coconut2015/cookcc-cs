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
using CookCC;
using Gen;

do
{
    Console.WriteLine ("YyLex () = " + new App.Calculator ().YyLex ());
    Thread.Sleep (args.Length > 0 ? 1000 : 0);
}
while (args.Length > 0);        // any argument: keep running, for hot reload

namespace App
{
    record Literal (int Value);

    // C# 14, which Roslyn 4.8 cannot parse
    static class Extensions
    {
        extension (string s)
        {
            public int Twice => s.Length * 2;
        }
    }

    [CookCCOption]
    partial class Calculator
    {
        [Lex ("a")]
        int Integer () => 1;

        [Lex ("b")]
        List<string> ImplicitUsing () => [];

        [Lex ("c")]
        Literal UserType () => new Literal (1);

        [Lex ("d")]
        Money OtherGenerator () => default;

#if NET11_0_OR_GREATER
        [Lex ("e")]
        int OnlyOnNet11 () => 1;
#endif
    }
}
