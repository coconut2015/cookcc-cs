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
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CookCC.Tool;

/// <summary>Finds Java and the CookCC jar, and runs them.</summary>
internal sealed class CookCCRunner
{
    private CookCCRunner (string java, string jar)
    {
        Java = java;
        Jar = jar;
    }

    /// <summary>The java program.</summary>
    public string Java { get; }

    /// <summary>The CookCC jar.</summary>
    public string Jar { get; }

    /// <summary>Finds Java (JAVA_HOME, then PATH) and the jar (the option, then COOKCC_JAR).</summary>
    /// <param name="jarOption">the jar from the command line, or null.</param>
    /// <param name="environment">looks up an environment variable.</param>
    /// <returns>a runner for them.</returns>
    /// <exception cref="ToolException">if one of them is missing.</exception>
    public static CookCCRunner Find (string? jarOption, Func<string, string?> environment)
    {
        return new CookCCRunner (FindJava (environment), FindJar (jarOption, environment));
    }

    /// <summary>Runs CookCC.</summary>
    /// <param name="directory">the folder to run it in; give files as names relative to it.</param>
    /// <param name="arguments">the arguments after the jar.</param>
    /// <returns>the exit code, and what it wrote to the standard output and the standard error.</returns>
    /// <exception cref="ToolException">if Java does not start.</exception>
    public (int ExitCode, string Output, string Error) Run (string directory, params string[] arguments)
    {
        // ArgumentList and no shell, so that nothing in a path needs to be quoted
        ProcessStartInfo info = new ProcessStartInfo (Java)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add ("-jar");
        // On Windows, Java 8 loses the letters of an argument that are not in the code page of the system, so a jar
        // below a folder such as C:\Users\<name> could not be opened by its full name. Elsewhere only the full name is
        // right: ".." goes to the parent of the folder that a symbolic link points to, not of the link. And Java puts the
        // folder before a relative name, which together can be too long for Windows.
        info.ArgumentList.Add (OperatingSystem.IsWindows () && !Ascii.IsValid (Jar) ? Path.GetRelativePath (directory, Jar) : Jar);
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add (argument);
        }

        using Process process = new Process { StartInfo = info };
        try
        {
            process.Start ();
        }
        catch (Win32Exception ex)
        {
            throw new ToolException (ToolException.NoJava, $"cannot start {Java}: {ex.Message}");
        }
        // read both at the same time: a full pipe that nobody reads would block Java
        Task<string> error = process.StandardError.ReadToEndAsync ();
        string output = process.StandardOutput.ReadToEnd ();
        process.WaitForExit ();
        return (process.ExitCode, output, error.GetAwaiter ().GetResult ());
    }

    /// <summary>Checks that the jar is a CookCC that can write XTX.</summary>
    /// <returns>the line with its version.</returns>
    /// <exception cref="ToolException">if it is not.</exception>
    public string CheckVersion ()
    {
        (int exitCode, string output, string error) = Run (Path.GetDirectoryName (Jar)!, "-help");
        string help = output + error;
        string version = help.Split ('\n')[0].Trim ();
        if (!version.StartsWith ("CookCC version ", StringComparison.Ordinal))
        {
            throw new ToolException (ToolException.CookCCFailed,
                $"{Jar} is not a CookCC jar, or Java cannot run it (exit code {exitCode}): {version}");
        }
        // the list of output languages, such as [java, plain, xcc, xtx, yacc]
        if (!help.Split ('[', ',', ']').Any (s => s.Trim () == "xtx"))
        {
            throw new ToolException (ToolException.CookCCFailed,
                $"{Jar} ({version}) is too old: it has no -lang xtx. CookCC 1.0 or newer is needed.");
        }
        return version;
    }

    private static string FindJava (Func<string, string?> environment)
    {
        string program = OperatingSystem.IsWindows () ? "java.exe" : "java";
        string? home = environment ("JAVA_HOME");
        if (!string.IsNullOrEmpty (home))
        {
            string java = Path.Combine (home, "bin", program);
            // no fallback to the PATH: a wrong JAVA_HOME should show, not pick some other Java
            return File.Exists (java)
                ? java
                : throw new ToolException (ToolException.NoJava, $"JAVA_HOME is {home}, but there is no {java}");
        }
        foreach (string directory in (environment ("PATH") ?? "").Split (Path.PathSeparator))
        {
            // Windows allows quotes around an entry
            string java = Path.Combine (directory.Trim ('"'), program);
            if (directory != "" && File.Exists (java))
            {
                return java;
            }
        }
        throw new ToolException (ToolException.NoJava,
            "Java was not found. Install a JDK (8 or newer) and set JAVA_HOME, or put java on the PATH.");
    }

    private static string FindJar (string? option, Func<string, string?> environment)
    {
        string? jar = option ?? environment ("COOKCC_JAR");
        if (string.IsNullOrEmpty (jar))
        {
            throw new ToolException (ToolException.NoJar,
                "the CookCC jar was not given. Set the CookCCJar property of the project, the COOKCC_JAR environment variable, or use --jar.");
        }
        return File.Exists (jar)
            ? Path.GetFullPath (jar)
            : throw new ToolException (ToolException.NoJar,
                $"there is no CookCC jar at {jar}{(option == null ? " (from COOKCC_JAR)" : "")}");
    }
}
