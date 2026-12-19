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
using System.Reflection;
using System.Text;

namespace CookCC.Tests.Unit;

/// <summary>Where the tests find the SDK, the built tool and the CookCC jar.</summary>
internal static class TestEnvironment
{
    public static string SdkDirectory => Metadata ("SdkDirectory");

    public static string RoslynDirectory => Path.Combine (SdkDirectory, "Roslyn", "bincore");

    /// <summary>The folder with the grammars, in the sources, so that a test can update what it expects.</summary>
    public static string Grammars => Path.GetFullPath (Metadata ("Grammars"));

    /// <summary>The folder with CookCC's own lexer tests.</summary>
    public static string Lexers => Path.GetFullPath (Metadata ("Lexers"));

    /// <summary>The folder with CookCC's parser tests.</summary>
    public static string Parsers => Path.GetFullPath (Metadata ("Parsers"));

    /// <summary>The assemblies of the running runtime, as references for a compilation.</summary>
    public static IEnumerable<string> RuntimeAssemblies =>
        ((string)AppContext.GetData ("TRUSTED_PLATFORM_ASSEMBLIES")!).Split (Path.PathSeparator)
            .Where (p => Path.GetFileName (p).StartsWith ("System.", StringComparison.Ordinal));

    /// <summary>COOKCC_JAR, else local/cookcc.jar. A missing jar is a failure: a skipped test would hide it.</summary>
    public static string Jar
    {
        get
        {
            string? jar = Environment.GetEnvironmentVariable ("COOKCC_JAR");
            jar = string.IsNullOrEmpty (jar) ? Path.GetFullPath (Metadata ("LocalJar")) : jar;
            Assert.True (File.Exists (jar), $"no CookCC jar at {jar}: set COOKCC_JAR or copy one to local/cookcc.jar");
            return jar;
        }
    }

    /// <summary>Runs the built tool as a program of its own, as the build step will.</summary>
    public static (int ExitCode, string Output, string Error) RunTool (params string[] arguments)
    {
        ProcessStartInfo info = new ProcessStartInfo (Metadata ("DotnetPath"))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add (Path.GetFullPath (Metadata ("ToolPath")));
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add (argument);
        }
        using Process process = Process.Start (info)!;
        Task<string> error = process.StandardError.ReadToEndAsync ();
        string output = process.StandardOutput.ReadToEnd ();
        process.WaitForExit ();
        return (process.ExitCode, output, error.GetAwaiter ().GetResult ());
    }

    private static string Metadata (string key)
    {
        return typeof (TestEnvironment).Assembly.GetCustomAttributes<AssemblyMetadataAttribute> ()
            .Single (a => a.Key == key).Value!;
    }
}
