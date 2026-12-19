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
using CookCC.Tool;

namespace CookCC.Tests.Unit;

public class CommandLineTest
{
    /// <summary>Runs the command line with no environment variables at all.</summary>
    private static (int ExitCode, string Output, string Error) Run (params string[] args)
    {
        StringWriter output = new StringWriter ();
        StringWriter error = new StringWriter ();
        int exitCode = new CommandLine (output, error, _ => null).Run (args);
        return (exitCode, output.ToString (), error.ToString ());
    }

    [Fact]
    public void Version ()
    {
        (int exitCode, string output, string error) = Run ("--version");

        Assert.Equal (CommandLine.Success, exitCode);
        Assert.Matches (@"^cookcc-cs \d+\.\d+\.\d+(-\w+)?\r?\n$", output);
        Assert.Equal ("", error);
    }

    [Fact]
    public void Help ()
    {
        (int exitCode, string output, string error) = Run ("--help");

        Assert.Equal (CommandLine.Success, exitCode);
        Assert.StartsWith ("Usage: cookcc-cs", output);
        Assert.Equal ("", error);
    }

    [Theory]
    [InlineData ("unknown option --nothing", "--nothing")]
    [InlineData ("unknown option --Version", "--Version")]
    [InlineData ("unexpected argument file.cs", "file.cs")]
    [InlineData ("unexpected argument ", "")]
    [InlineData ("nothing to do")]
    [InlineData ("nothing to do", "--jar", "some.jar")]
    [InlineData ("--jar needs a file", "--check", "--jar")]
    [InlineData ("--jar needs a file", "--jar", "--check")]
    [InlineData ("--dump-model needs a file", "--dump-model")]
    [InlineData ("--generate needs a file", "--generate")]
    [InlineData ("--output needs a folder", "--generate", "a.rsp", "--output")]
    [InlineData ("--dump-model cannot be used together with --check", "--check", "--dump-model", "a.rsp")]
    public void WrongCommandLine (string message, params string[] args)
    {
        (int exitCode, string output, string error) = Run (args);

        Assert.Equal (CommandLine.Usage, exitCode);
        Assert.Equal ("", output);
        Assert.StartsWith ("cookcc-cs: " + message + Environment.NewLine, error);
    }

    /// <summary>The response file can have the folder too.</summary>
    [Fact]
    public void GenerateWithoutAFolder ()
    {
        using TempDirectory temp = new TempDirectory ();

        (int exitCode, _, string error) = Run ("--generate", temp.Write ("a.rsp", "output=\n"));

        Assert.Equal (CommandLine.Usage, exitCode);
        Assert.StartsWith ("cookcc-cs: --generate needs --output" + Environment.NewLine, error);
    }

    [Theory]
    [InlineData ("COOKCC901", "--check")]
    [InlineData ("COOKCC905", "--dump-model", "no such file.rsp")]
    public void ErrorsHaveTheFormOfMSBuild (string id, params string[] args)
    {
        (int exitCode, string output, string error) = Run (args);

        Assert.Equal (CommandLine.Failure, exitCode);
        Assert.Equal ("", output);
        Assert.StartsWith ($"cookcc-cs : error {id}: ", error);
    }
}
