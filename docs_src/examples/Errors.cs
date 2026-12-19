using System;
using System.Collections.Generic;
using CookCC;

[CookCCOption (Position = true)]
public partial class Errors
{
    [CookCCToken]
    private enum Token
    {
        [TokenName ("a number")]
        NUMBER,
    }

    private readonly List<string> _errors = [];

    [Lex ("[0-9]+", Token = Token.NUMBER)]
    private long Number () => long.Parse (YyText ());

    [Lex (@"\+", Token = '+')]
    [Lex (";", Token = ';')]
    private void Symbol () { }

    [Lex (@"\s+")]
    [Lex ("<<EOF>>", Token = "$")]
    private void Skip () { }

    [Lex (".", Token = "error")]
    private void Unknown () { }

    [Rule ("file", "statement*")]
    private void File () => Console.WriteLine ($"{_errors.Count} errors");

    [Rule ("statement", "sum ';'")]
    private void Statement (long value) => Console.WriteLine (value);

    // begin errors
    [Rule ("statement", "error ';'")]
    private void Wrong () => Console.WriteLine ($"skipped from column {YyGetColumn (1)} to {YyGetEndColumn (1)}");

    private bool YyParseError (int token)
    {
        string message = YyGetErrorMessage (token);
        _errors.Add (message);
        Console.WriteLine (message);
        return false;
    }
    // end errors

    [Rule ("sum", "NUMBER")]
    private long First (long value) => value;

    [Rule ("sum", "sum '+' NUMBER", Args = new[] { 1, 3 })]
    private long Add (long a, long b) => a + b;
}
