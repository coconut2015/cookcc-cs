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
using System.Reflection;

namespace CookCC.Tool;

/// <summary>Reads the command line and runs what it asks for.</summary>
/// <param name="output">where results go.</param>
/// <param name="error">where errors go.</param>
/// <param name="environment">looks up an environment variable; null if it is not set.</param>
internal sealed class CommandLine (TextWriter output, TextWriter error, Func<string, string?> environment)
{
    public const int Success = 0;
    public const int Failure = 1;
    public const int Usage = 2;

    // much longer than a run takes, and shorter than the patience of somebody who waits for a build
    private static readonly TimeSpan _waitLimit = TimeSpan.FromMinutes (2);

    private const string HelpText = """
        Usage: cookcc-cs [options] <command>

        Commands:
          --check               check that Java and CookCC can be started, and print what was found
          --dump-model <file>   print the grammar classes of the project described in a response file
          --generate <file>     run CookCC for the grammar classes of the project described in a response file
          --help                print this help message
          --version             print the version

        Options:
          --jar <file>          the CookCC jar; otherwise the COOKCC_JAR environment variable
          --output <folder>     where --generate writes its files; otherwise the output= line of the response file

        Java is taken from JAVA_HOME, otherwise from the PATH.
        """;

    /// <summary>The version from the project file.</summary>
    public static string Version =>
        typeof (CommandLine).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute> ()!.InformationalVersion;

    /// <summary>Runs the tool.</summary>
    /// <param name="args">the arguments.</param>
    /// <returns>the exit code: Success, Failure, or Usage if the command line is wrong.</returns>
    public int Run (IReadOnlyList<string> args)
    {
        string? command = null;
        string? response = null;
        string? jar = null;
        string? folder = null;

        for (int i = 0; i < args.Count; ++i)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--help":
                case "--version":
                    // these win over the options after them
                    output.WriteLine (arg == "--help" ? HelpText : "cookcc-cs " + Version);
                    return Success;
                case "--check":
                case "--dump-model":
                case "--generate":
                    if (command != null)
                    {
                        return UsageError ($"{arg} cannot be used together with {command}");
                    }
                    command = arg;
                    if (arg != "--check" && !TakeValue (args, ref i, out response))
                    {
                        return UsageError (arg + " needs a file");
                    }
                    break;
                case "--jar":
                    if (!TakeValue (args, ref i, out jar))
                    {
                        return UsageError (arg + " needs a file");
                    }
                    break;
                case "--output":
                    if (!TakeValue (args, ref i, out folder))
                    {
                        return UsageError (arg + " needs a folder");
                    }
                    break;
                default:
                    return UsageError ((arg.StartsWith ('-') ? "unknown option " : "unexpected argument ") + arg);
            }
        }

        try
        {
            switch (command)
            {
                case "--check":
                    Check (jar);
                    return Success;
                case "--dump-model":
                    DumpModel (response!);
                    return Success;
                case "--generate":
                    ProjectInput input = ProjectInput.Read (response!);
                    folder ??= input.Output;
                    return folder == null ? UsageError ("--generate needs --output")
                        : Generate (input, jar ?? input.Jar, Path.GetFullPath (folder)) ? Success : Failure;
                default:
                    return UsageError ("nothing to do");
            }
        }
        catch (ToolException ex)
        {
            // the form that MSBuild recognizes as an error
            error.WriteLine ($"cookcc-cs : error {ex.Id}: {ex.Message}");
            return Failure;
        }
    }

    private static bool TakeValue (IReadOnlyList<string> args, ref int i, out string? value)
    {
        // an option in place of the value means that the value was forgotten
        value = i + 1 < args.Count && !args[i + 1].StartsWith ("--", StringComparison.Ordinal) ? args[++i] : null;
        return !string.IsNullOrEmpty (value);
    }

    private int UsageError (string message)
    {
        error.WriteLine ("cookcc-cs: " + message);
        error.WriteLine ("Run cookcc-cs --help for the options.");
        return Usage;
    }

    private void Check (string? jarOption)
    {
        CookCCRunner runner = CookCCRunner.Find (jarOption, environment);
        output.WriteLine ("Java:   " + runner.Java);
        output.WriteLine ("CookCC: " + runner.Jar);
        output.WriteLine (runner.CheckVersion ());
    }

    private bool Generate (ProjectInput input, string? jarOption, string folder)
    {
        using FolderLock held = new FolderLock (folder, _waitLimit);
        RoslynLoader.Load (input.RoslynDirectory);
        // a class of its own, as in DumpModel
        GrammarBuilder builder = new GrammarBuilder (() => CookCCRunner.Find (jarOption, environment), folder, input.Code);
        // a run that fails must not look like a good one later
        builder.Forget ();
        bool good = builder.Build (input, error);
        if (good && !builder.HasWarnings && input.Done != null)
        {
            builder.Remember (input.Done);
        }
        return good;
    }

    private void DumpModel (string response)
    {
        ProjectInput input = ProjectInput.Read (response);
        RoslynLoader.Load (input.RoslynDirectory);
        // a class of its own: its methods name Roslyn types, which must not be looked up before Load
        GrammarReader.Dump (input, output);
    }
}
