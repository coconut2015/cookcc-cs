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

namespace CookCC.Tests.Package;

/// <summary>
/// A project outside the repository, which has nothing of cookcc-cs but the package. Its folder has spaces and letters
/// outside ASCII in its name.
/// </summary>
internal sealed class TestProject : IDisposable
{
    /// <summary>A grammar whose parse prints the numbers of the input.</summary>
    public const string Grammar = """
        using CookCC;

        [CookCCOption]
        public partial class Numbers
        {
            [CookCCToken]
            private enum Token { NUMBER }

            [Lex ("[0-9]+", Token = Token.NUMBER)]
            private long Number () => long.Parse (YyText ());

            [Lex (".|\n")]
            [Lex ("<<EOF>>", Token = "$")]
            private void Skip () { }

            [Rule ("list", "")]
            private void Empty () { }

            [Rule ("list", "list NUMBER", Args = new[] { 2 })]
            private void Add (long number) => System.Console.Write (number + " ");
        }
        """;

    private const string Main = """
        Numbers numbers = new Numbers ();
        numbers.SetInput ("1, 22");
        System.Console.WriteLine ("= " + numbers.YyParse ());
        """;

    private readonly string _root;

    private static readonly Lazy<string> _shared = new Lazy<string> (Pack);

    /// <summary>Makes the project, with the files Grammar.cs and Program.cs.</summary>
    /// <param name="properties">more properties, as XML.</param>
    /// <param name="frameworks">the target frameworks, or null for the one of the SDK.</param>
    /// <param name="folder">the name of a folder for it in the usual one.</param>
    public TestProject (string properties = "", string? frameworks = null, string folder = ".")
    {
        string root = Directory.CreateTempSubdirectory ("cookcc app \u00e9\u4e2d ").FullName;
        // on macOS the folder for temporary files is behind a symbolic link, and a build prints the real name
        _root = OperatingSystem.IsMacOS () && root.StartsWith ("/var/") ? "/private" + root : root;
        Folder = Path.GetFullPath (Path.Combine (_root, folder));
        // the packages are in one folder for all tests, and not in that of the user, where an older one could be
        Write ("nuget.config", $"""
            <configuration>
              <config><add key="globalPackagesFolder" value="{_shared.Value}/cache" /></config>
              <packageSources>
                <clear />
                <add key="local" value="{_shared.Value}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
            </configuration>
            """);
        string target = frameworks == null ? $"<TargetFramework>{Framework}</TargetFramework>" : $"<TargetFrameworks>{frameworks}</TargetFrameworks>";
        Write ("App.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                {target}
                <Nullable>enable</Nullable>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                {properties}
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="CookCC" Version="{Version}" PrivateAssets="all" />
              </ItemGroup>
            </Project>
            """);
        Write ("Grammar.cs", Grammar);
        Write ("Program.cs", Main);
    }

    /// <summary>The version of the package.</summary>
    public static string Version => typeof (TestProject).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute> ()!.InformationalVersion;

    /// <summary>The target framework of the SDK that runs the tests.</summary>
    public static string Framework => $"net{Metadata ("SdkVersion").Split ('.')[0]}.0";

    /// <summary>The folder of the repository.</summary>
    public static string Repository => Path.GetFullPath (Metadata ("Repository"));

    /// <summary>The jar for the tests. A missing one is a failure: a skipped test would hide it.</summary>
    public static string Jar => Environment.GetEnvironmentVariable ("COOKCC_JAR") is { Length: > 0 } jar
        ? jar : Path.Combine (Repository, "local", "cookcc.jar");

    public string Folder { get; }

    /// <summary>The packed package.</summary>
    public static string PackageFile => Directory.GetFiles (_shared.Value, "CookCC.*.nupkg").Single ();

    /// <summary>What the last build in Debug told the tool.</summary>
    public string Response => File.ReadAllText (this[$"obj/Debug/{Framework}/cookcc.rsp"]).ReplaceLineEndings ("\n");

    public string this[string name] => Path.Combine (Folder, name);

    /// <summary>Writes a file of the project.</summary>
    /// <param name="name">its name.</param>
    /// <param name="text">its text.</param>
    public void Write (string name, string text)
    {
        Directory.CreateDirectory (Path.GetDirectoryName (this[name])!);
        File.WriteAllText (this[name], text);
    }

    /// <summary>Changes a text in a file of the project.</summary>
    /// <param name="name">the file.</param>
    /// <param name="old">the text, which has to be there.</param>
    /// <param name="text">the new one.</param>
    public void Edit (string name, string old, string text)
    {
        string before = File.ReadAllText (this[name]);
        Assert.Contains (old, before);
        File.WriteAllText (this[name], before.Replace (old, text));
    }

    /// <summary>The generated files and the stamp, with their times: equal if the tool did not change any.</summary>
    /// <param name="pattern">the files.</param>
    /// <param name="folder">the folder.</param>
    /// <returns>a line for each file.</returns>
    public string Times (string pattern = "*", string folder = "obj/Debug/cookcc")
    {
        return !Directory.Exists (this[folder]) ? "" : string.Join ("\n",
            Directory.GetFiles (this[folder], pattern, SearchOption.AllDirectories).Order (StringComparer.Ordinal)
                .Select (f => Path.GetRelativePath (Folder, f).Replace ('\\', '/') + " " + File.GetLastWriteTimeUtc (f).Ticks));
    }

    /// <summary>Runs dotnet in the project. Fails if that fails, or has a warning.</summary>
    /// <param name="arguments">the arguments.</param>
    /// <returns>what it printed.</returns>
    public string Run (params string[] arguments)
    {
        (int exitCode, string output) = Start (Jar, arguments);
        Assert.True (exitCode == 0 && Problems (output).Length == 0, output);
        return output.ReplaceLineEndings ("\n").Trim ();
    }

    /// <summary>Runs a build that has to fail.</summary>
    /// <param name="jar">the jar, or null for none.</param>
    /// <param name="arguments">more arguments for dotnet build.</param>
    /// <returns>its errors and warnings without the folder.</returns>
    public string[] Fail (string? jar, params string[] arguments)
    {
        (int exitCode, string output) = Start (jar, ["build", .. arguments]);
        Assert.True (exitCode != 0, output);
        return Problems (output);
    }

    /// <summary>Runs dotnet in the project.</summary>
    /// <param name="jar">the jar, or null for none.</param>
    /// <param name="arguments">the arguments.</param>
    /// <returns>the exit code and all that it printed.</returns>
    public (int ExitCode, string Output) Start (string? jar, params string[] arguments)
    {
        // no servers, which would keep files of the folder open after the test
        string[] options = arguments[0] is "build" or "publish" or "pack" ? ["-nodeReuse:false", "-p:UseSharedCompilation=false", "--nologo"] : [];
        return Dotnet (Folder, jar, [.. arguments, .. options]);
    }

    /// <summary>Gets the errors and warnings of a build.</summary>
    /// <param name="output">what it printed.</param>
    /// <returns>each one once, without the folder and the project.</returns>
    public string[] Problems (string output)
    {
        // a build prints them at once and again at its end
        return output.ReplaceLineEndings ("\n").Split ("\n\n")[0].Split ('\n').Concat (output.ReplaceLineEndings ("\n").Split ('\n'))
            .Where (l => l.Contains (": error ") || l.Contains (": warning "))
            .Select (l => l.Trim ().Replace (Folder + Path.DirectorySeparatorChar, "")).Distinct ()
            .Select (l => l.LastIndexOf (" [") is int end and > 0 ? l[..end] : l).ToArray ();
    }

    public void Dispose ()
    {
        Directory.Delete (_root, true);
    }

    private static (int ExitCode, string Output) Dotnet (string folder, string? jar, params string[] arguments)
    {
        ProcessStartInfo info = new ProcessStartInfo (Metadata ("DotnetPath"), arguments)
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        // what "dotnet test" sets for itself
        foreach (string name in info.Environment.Keys.Where (k => k.StartsWith ("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToArray ())
        {
            info.Environment.Remove (name);
        }
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        info.Environment["DOTNET_NOLOGO"] = "true";
        // a build that cannot reach this server says so in its output, and a server would stay after the tests
        info.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "false";
        info.Environment["COOKCC_JAR"] = jar ?? "";
        using Process process = Process.Start (info)!;
        Task<string> error = process.StandardError.ReadToEndAsync ();
        string output = process.StandardOutput.ReadToEnd ();
        process.WaitForExit ();
        return (process.ExitCode, output + error.GetAwaiter ().GetResult ());
    }

    /// <summary>Packs cookcc-cs.</summary>
    /// <param name="folder">the folder for the package.</param>
    /// <param name="jar">the jar to put into it, or null for the usual one.</param>
    /// <returns>the exit code and all that it printed.</returns>
    public static (int ExitCode, string Output) Pack (string folder, string? jar)
    {
        return Dotnet (Repository, jar, "pack", "src/CookCC.Package", "--no-build", "-c", Metadata ("Configuration"), "-o", folder);
    }

    // Packs cookcc-cs into a folder that stays until the tests end.
    private static string Pack ()
    {
        string folder = Directory.CreateTempSubdirectory ("cookcc packages 5% ").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete (folder, true);
        // as it is, so that the tests also show whether the jar in local/ is found
        (int exitCode, string output) = Pack (folder, Environment.GetEnvironmentVariable ("COOKCC_JAR"));
        Assert.True (exitCode == 0, output);
        return folder;
    }

    private static string Metadata (string key) => typeof (TestProject).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute> ().Single (a => a.Key == key).Value!;
}
