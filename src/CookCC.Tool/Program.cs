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
using System.Text;

namespace CookCC.Tool;

internal static class Program
{
    private static int Main (string[] args)
    {
        // A build or a script reads it. The code page that .NET takes otherwise on Windows does not have every letter
        // that a path or a message can have. A console shows its own one right.
        UTF8Encoding utf8 = new UTF8Encoding (false);
        if (Console.IsOutputRedirected)
        {
            Console.SetOut (new StreamWriter (Console.OpenStandardOutput (), utf8) { AutoFlush = true });
        }
        if (Console.IsErrorRedirected)
        {
            Console.SetError (new StreamWriter (Console.OpenStandardError (), utf8) { AutoFlush = true });
        }
        return new CommandLine (Console.Out, Console.Error, Environment.GetEnvironmentVariable).Run (args);
    }
}
